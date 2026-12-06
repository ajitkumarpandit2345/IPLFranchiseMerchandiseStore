# Architecture & Design Decisions (`DESIGN.md`)

## ADR-001: Layered Architecture & Pattern Choices

### Context
We need a maintainable, testable .NET 11 Web API for an IPL merchandise store with strict business invariants (stock never negative, 1–10 per cart line, 2-decimal INR prices, atomic multi-item checkout) and an evolving Cosmos DB persistence layer.

### Decision
Adopt a **4-layer Clean / Ports-and-Adapters architecture**:
- `IplStore.Domain`: Pure C# entities (`Product`, `Cart`, `Order`, `AuditLogEntry`, `IdempotencyRecord`), value rules (`PricingRules`), and domain exceptions. Zero external dependencies.
- `IplStore.Application`: Use-case services (`CatalogueService`, `CartService`, `CheckoutService`, `OrderService`), DTOs, and repository/clock ports (`IProductRepository`, `ICartRepository`, `IOrderRepository`, `IAuditRepository`, `IIdempotencyStore`).
- `IplStore.Infrastructure`: Azure Cosmos DB SDK v3 repositories, `CosmosDbInitializer` seeder, `CosmosHealthCheck`, and a thread-safe `InMemory` provider for deterministic CI/integration tests.
- `IplStore.Api`: Thin HTTP controllers (`/api/v1/...`), `CorrelationIdMiddleware`, `GlobalExceptionHandler` (RFC 9457 `ProblemDetails`), ASP.NET Core `RateLimiter`, and health checks (`/health/live`, `/health/ready`).

### Patterns Avoided (and Why)
- **EF Core Cosmos Provider**: Avoided because it abstracts away `ETag` headers, `ContinuationToken` cursors, and `RequestCharge` (RU) diagnostics that are central to this system's concurrency and cost controls.
- **MediatR / Full CQRS**: Avoided to prevent indirection boilerplate for 4 cohesive services. Direct constructor injection into controllers keeps the call graph trivial to trace and debug live.
- **Generic `IRepository<T>`**: Avoided because each aggregate has distinct access patterns (e.g., `IProductRepository.ReplaceWithETagAsync`, `IOrderRepository.ListByUserAsync` with date range + continuation token).

### Consequences
- Domain rules are 100% unit-testable without mocks or databases.
- Swapping `InMemory` vs `Cosmos` in `WebApplicationFactory` tests requires zero code changes in Domain or Application.

---

## ADR-002: Cosmos DB Data Model, Partition Keys, Consistency & RU Cost

### Context
The system serves high-read product browsing/search, frequent single-user cart/order operations, and concurrent stock updates on limited-edition items (e.g., `KKR Signed Photo`).

### Decision
Database: `IplMerchStore`

| Container | Partition Key | Access Pattern & Cost Rationale |
| :--- | :--- | :--- |
| `products` | `/id` | Point reads (`1 RU`) by `id` during cart enrichment and checkout. Partitioning by `/id` distributes load evenly across physical partitions and **prevents hot partitions** on popular franchises (MI, CSK). |
| `carts` | `/userId` | Single-partition point reads/upserts (`id = userId`, `pk = userId`). Zero cross-partition queries. |
| `orders` | `/userId` | Single-partition newest-first paged order history (`ORDER BY c.createdAtUtc DESC`) with date-range filters. |
| `auditLogs` | `/entityId` | Single-partition append-only audit trail per product. |
| `idempotency` | `/userId` | Single-partition lookup by `(userId, scope, key)` with per-item TTL (`24h` for cart, `7d` for checkout) to bound storage cost. |

### Consistency Level
**Session Consistency** (Cosmos DB default):
- Guarantees read-your-own-writes for a shopper's cart and order history without paying the 2× RU and latency penalty of Strong Consistency.
- Stock correctness under concurrent shoppers does **not** rely on Session Consistency—it is enforced by **server-side optimistic concurrency (`ETag` / `IfMatchEtag`)** on the `products` container, which always validates against the latest committed write on the primary replica.

### Pagination & Query Cost
- Product search and order history use Cosmos `ContinuationToken` cursors (`MaxItemCount = pageSize`, capped at 50) instead of `OFFSET/LIMIT`, keeping RU cost `O(pageSize)` regardless of dataset depth.
- Product search filters (`CONTAINS(c.nameLower, @q)`, `c.type`, `c.franchise`) are cross-partition fan-out queries; at 10× scale, we would introduce an Azure AI Search index or materialized franchise-partitioned read projections if search RU consumption exceeds budget.

---

## ADR-003: Concurrency Control, Compensation Saga & Idempotency

### Context
1. A shopper may double-click or retry cart mutations and checkout.
2. Two shoppers (e.g., Asha and Ravi) may concurrently check out for the last limited-edition item.
3. An order may span multiple products across different partition keys (`/id`), meaning Cosmos DB `TransactionalBatch` (single-partition only) cannot span all products in one DB transaction.

### Decision
1. **Idempotency**:
   - Cart mutations require `X-Request-Id`; checkout requires client-generated `orderId`.
   - Before mutating state, `CartService` and `CheckoutService` check `IIdempotencyStore`. Replays return the exact stored status code and payload with `X-Idempotency-Replayed: true`.
2. **Optimistic Concurrency + Compensation Saga**:
   - **Pre-validation**: Read all cart products; if any item is missing, out of stock, or has an unaccepted price change, reject immediately with `409 Conflict` (`failingLines` in `ProblemDetails`) and deduct nothing.
   - **Stock Deduction**: Deduct each line via `ReplaceItemAsync` with `IfMatchEtag`. On `412 Precondition Failed` (contention on the same product), re-read fresh stock and retry up to 5 times.
   - **Partial-Failure Rollback**: If any line fails mid-flight (e.g., stock hit 0 from a competing checkout), all previously deducted lines are **compensated in reverse order** (`RestoreStock` + `order_compensation` audit entry), leaving net stock unchanged and preserving the shopper's cart.
3. **Admin Updates**:
   - `PATCH /api/v1/admin/products/{id}` requires `If-Match` ETag; stale ETags return `412 Precondition Failed`.

### Consequences
- Zero overselling even under parallel load, and zero partial stock leaks on rejected orders.
- Trade-off: During the brief window between deduction and compensation (milliseconds), another shopper might see temporarily reduced stock. At 10× scale, an explicit short-TTL `reservations` lease document would further harden crash recovery.

---

## ADR-004: Evolution Requirement — Multi-Tenancy (Design Only)

### Context
Each IPL franchise will soon run its own isolated store (catalogue, stock, sales reports), with strict tenant data isolation. *Not implemented in this submission.*

### How the System Would Change
1. **Data Model & Partition Keys**:
   - Add `tenantId` (e.g., `"mi"`, `"csk"`) to `products`, `carts`, `orders`, `auditLogs`, and `idempotency`.
   - Change partition keys to **Hierarchical Partition Keys** (`[/tenantId, /id]` for `products`, `[/tenantId, /userId]` for `carts`/`orders`, `[/tenantId, /entityId]` for `auditLogs`) or composite keys (`"{tenantId}:{id}"`). This isolates every query and `TransactionalBatch` to a single tenant while still avoiding single-partition 20 GB / 10,000 RU/s limits.
2. **API & Routing**:
   - Scope routes under `/api/v1/stores/{tenantId}/...` (or resolve `tenantId` from subdomain / JWT `tid` claim).
   - Reject cross-tenant access (`403 Forbidden`) if the caller's token/claim does not match the route `tenantId`.
3. **Authorization**:
   - Move from demo headers (`X-User-Id`, `X-Role`) to OAuth 2.0 / Entra ID JWTs with scoped roles (`FranchiseAdmin:{tenantId}`, `PlatformAdmin`, `Shopper`).
   - Enforce a `TenantContext` filter in `IplStore.Api` so repositories **always** inject `PartitionKey(tenantId, ...)`—never trusting client-supplied IDs without claim verification.
4. **Zero-Downtime Migration of Existing Data**:
   - **Step 1 (First Action)**: Deploy schema-compatible additive `tenantId` field (derived from `franchise` slug) and dual-write / backfill via **Cosmos DB Change Feed** into v2 tenant-partitioned containers.
   - **Step 2**: Run parity verification (document counts, totals, stock sums) between v1 and v2 containers.
   - **Step 3**: Flip read/write feature flag per franchise store to v2 containers, then retire v1 containers.

---

## Assumptions, Beyond the Minimum, Limitations & Next Steps

### Key Assumptions
- **Identity**: Local demo uses `X-User-Id` (defaulting to `asha`) and `X-Role: admin` headers to keep the focus on concurrency, idempotency, and data modeling without requiring an external IdP.
- **Shipping**: Free shipping for orders `>= ₹999.00`; flat `₹99.00` below `₹999.00` (keeping Asha's `₹10,494.00` walkthrough order exact while demonstrating shipping logic).
- **API Versioning**: Additive backwards-compatible field `shippingEstimateInr` added to `ProductDto` (`v1`); existing clients ignoring unknown JSON fields remain unaffected.

### Beyond the Minimum
- **Saga Compensation Rollback**: Full reverse stock restoration + `order_compensation` audit entries on partial checkout failure.
- **RU Telemetry & Correlation IDs**: Every Cosmos read/replace/query logs Request Units (`RU`) scoped with `X-Correlation-Id`.
- **Rate Limiting**: Per-client fixed-window rate limiting on search and checkout returning `429` with `Retry-After` and `ProblemDetails`.
- **Accessibility & Interactive Shopper Switcher**: Frontend passes `vitest-axe` checks and lets reviewers switch between `Asha` and `Ravi` live.

### Known Limitations & Next Steps
- **Process-crash during Saga**: If the API process crashes mid-checkout before compensation finishes, an orphaned deduction could remain. Next step: persist a `CheckoutSaga` state document and run a background recovery worker.
- **Authentication**: Replace demo headers with JWT Bearer authentication (Entra ID / Auth0).
- **Distributed Rate Limiting**: Replace in-memory `RateLimiter` with Redis-backed rate limiting when scaling API replicas horizontally.
