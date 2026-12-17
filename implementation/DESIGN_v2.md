# Version 2 (v2) Implementation Plan: Multi-Franchisee IPL Merchandise Platform

## Vision
Evolve the v1 single-store assessment into a production-ready, multi-tenant **IPL Franchise Merchandise Platform** supporting:
1. **Super User (Platform Admin)** with full system access across all franchises, users, orders, and audit logs.
2. **Franchisee Portal** where each franchisee manages only its own catalogue (`add`, `edit`, `soft-delete`, `view`), stock, and franchise orders.
3. **Shopper Storefront** with **guest browsing & cart** (no login required), **price-ascending search** (`priceInr ASC`), and an **authenticated checkout gate** requiring **Sign-Up / Login** (with automatic guest-cart merge) and a **live or custom delivery address**.
4. **Secured End-to-End Transactions** using JWT authentication, tenant-scoped RBAC, HTTPS, HMAC-verified payment intent/confirmation, `ETag` optimistic concurrency, durable Saga recovery, and PII-safe structured logging.

---

## 1. Roles & Authorization Matrix

| Role | Capabilities | Scope Enforcement |
| :--- | :--- | :--- |
| **Guest (Unauthenticated)** | Browse/search products (sorted by `priceInr ASC`), view details, manage guest cart (`X-Guest-Id`). | Cannot checkout or view order history. |
| **Shopper (`Shopper`)** | All guest capabilities + Sign-up/Login, manage saved/live delivery addresses, checkout, view own order history. | `userId` extracted strictly from verified JWT `sub` claim. |
| **Franchisee Admin (`FranchiseAdmin`)** | Add, edit, soft-delete, and view products; view audit logs and orders for **their own franchise** via the Franchisee Portal. | `tenantId` extracted from verified JWT `tenant_id` claim; cross-tenant access returns `403 Forbidden`. |
| **Super User (`SuperAdmin`)** | Create/suspend franchises, assign/revoke `FranchiseAdmin` accounts, manage any franchise's products, view global orders, audit logs, and system health. | Full platform access; all actions recorded in `auditLogs` with actor & role. |

---

## 2. Data Model & Cosmos DB Evolution (Multi-Tenancy)

Database: `IplMerchStoreV2` (migrated from v1 via Change Feed + dual-write as outlined in `DESIGN.md` ADR-004).

| Container | Partition Key | Key Schema Additions & Rationale |
| :--- | :--- | :--- |
| `franchises` | `/id` | `id` (`"mi"`, `"csk"`, etc.), `name`, `slug`, `isActive`, `commissionRate`, `createdAtUtc`. |
| `users` | `/id` | `id`, `email` (unique check), `passwordHash` (ASP.NET Core Identity / Argon2id or PBKDF2), `role` (`Shopper`, `FranchiseAdmin`, `SuperAdmin`), `tenantId` (nullable), `addresses[]` (`id`, `label`, `line1`, `city`, `state`, `postalCode`, `country`, `latitude`, `longitude`, `isDefault`), `createdAtUtc`. |
| `products` | `[/tenantId, /id]` *(Hierarchical PK)* | Adds `tenantId`, `isDeleted` (soft delete), `createdBy`. Composite index `(priceInr ASC, id ASC)` enables cheap **price-ascending** search with `ContinuationToken`. |
| `carts` | `/ownerKey` | `ownerKey` is `guest:{guestId}` before login and `user:{userId}` after login. |
| `orders` | `/userId` | Adds `shippingAddress` (immutable snapshot at checkout), `paymentSummary` (`paymentIntentId`, `provider`, `status`, `verifiedAtUtc`), and `tenantIds[]` (or per-franchise `orderItems` projection for franchise sales dashboards). |
| `checkoutSagas` | `/userId` | Durable Saga state (`Pending`, `StockReserved`, `PaymentVerified`, `Completed`, `Compensating`, `Failed`) with TTL for crash recovery. |
| `auditLogs` | `[/tenantId, /entityId]` | Tenant-scoped audit trail for product CRUD, price/stock mutations, and admin actions. |
| `idempotency` | `/userId` | Unchanged (`24h` TTL for cart, `7d` for checkout). |

---

## 3. API Changes (`/api/v2` + Backwards-Compatible `/api/v1`)

### A. Authentication & Account (`/api/v2/auth`)
- `POST /api/v2/auth/signup` — Creates `Shopper` account, returns short-lived JWT Access Token + HttpOnly Refresh Token, and **merges `guest:{guestId}` cart** into `user:{userId}` cart.
- `POST /api/v2/auth/login` — Verifies credentials, issues JWT + Refresh Token, and merges any active guest cart.
- `POST /api/v2/auth/refresh` & `POST /api/v2/auth/logout` — Token rotation & revocation.

### B. Shopper Profile & Delivery Addresses (`/api/v2/me/addresses`)
- `GET /api/v2/me/addresses` — List saved addresses.
- `POST /api/v2/me/addresses` — Add a **custom address** or **live address** (coordinates + reverse-geocoded/validated street, city, state, Indian 6-digit PIN code).
- `DELETE /api/v2/me/addresses/{addressId}` — Remove saved address.

### C. Public Catalogue (`/api/v2/products`)
- `GET /api/v2/products?q=&type=&franchise=&tenantId=&pageSize=&continuationToken=`
  - Filters out `isDeleted = true`.
  - **Default Sort Order**: **Price Ascending** (`ORDER BY c.priceInr ASC, c.id ASC`) with Cosmos DB composite index and `ContinuationToken` cursor.

### D. Franchisee Portal (`/api/v2/franchise/products`, `/api/v2/franchise/orders`)
- `[Authorize(Roles = "FranchiseAdmin,SuperAdmin")]`
- `POST /api/v2/franchise/products` — Create new product (scoped to caller's `tenantId`, or specified `tenantId` for `SuperAdmin`).
- `GET /api/v2/franchise/products` — List only the franchisee's own products (including `OutOfStock` / `LowStock`).
- `PUT / PATCH /api/v2/franchise/products/{id}` — Edit name, description, type, price, or stock with `If-Match` ETag (`412` on conflict) + audit log.
- `DELETE /api/v2/franchise/products/{id}` — Soft-delete (`isDeleted = true`) so historical orders remain intact.
- `GET /api/v2/franchise/orders` — View orders containing items from this franchise.

### E. Super Admin Portal (`/api/v2/admin/...`)
- `[Authorize(Roles = "SuperAdmin")]`
- `GET/POST/PATCH /api/v2/admin/franchises` — Onboard/activate/suspend franchises.
- `GET/POST/PATCH /api/v2/admin/users` — Manage `FranchiseAdmin` assignments and user accounts.
- `GET /api/v2/admin/audit` & `GET /api/v2/admin/orders` — Platform-wide visibility.

### F. Secured Checkout (`/api/v2/checkout`)
- `[Authorize]` (rejects unauthenticated guests with `401 Unauthorized` so frontend redirects to Login/Sign-Up).
- Request payload: `{ orderId, addressId }` (or inline validated `customAddress`).
- **Transaction Pipeline**:
  1. Idempotency check (`orderId`).
  2. Validate user's delivery address + live cart prices/stock.
  3. Persist `CheckoutSaga` (`Pending`).
  4. Deduct stock via `IfMatchEtag` (compensate in reverse order on any conflict).
  5. Create/verify **Payment Intent** (HMAC-SHA256 signed server-side token / payment gateway webhook verification; compensate stock if payment fails).
  6. Persist immutable `Order` (with `shippingAddress` and `paymentSummary`), clear cart, mark Saga `Completed`.

---

## 4. Frontend Architecture (React + TypeScript)

### New & Updated Routes/Views
1. **Shopper Storefront**:
   - Guest-friendly Catalogue (default sorted **low-to-high by price**), Product Detail, and Cart (persisting `guestId` in `localStorage`).
   - **Auth Modal / Page (`/login`, `/signup`)**: Triggered automatically when clicking **Proceed to checkout** while logged out, or via header **Login / Sign Up** button; merges guest cart seamlessly.
   - **Checkout Address Step**: Choose a saved address, click **"Use current live location"** (Browser Geolocation API + reverse geocode / editable confirmation form), or enter a **custom address** (with PIN code validation), then place secured order.
2. **Franchisee Dashboard (`/franchise`)**:
   - Visible when logged in as `FranchiseAdmin` (or `SuperAdmin` impersonating/selecting a franchise).
   - CRUD table/forms for the franchisee's products (Add, Edit with ETag conflict handling, Soft Delete, Stock/Price Audit drawer) + Franchise Order Summary.
3. **Super Admin Console (`/super-admin`)**:
   - Visible only to `SuperAdmin`.
   - Manage Franchises, create/assign Franchisee Admins, and inspect platform-wide Orders & Audit Logs.

---

## 5. Security Hardening Checklist
- **Authentication**: JWT Bearer (`HS256` in dev via User Secrets / `RS256` JWKS in prod) + HttpOnly `SameSite=Strict` refresh cookie; zero trust in client-supplied `X-User-Id` or `X-Role` headers in v2.
- **Authorization**: Resource-based & claim-based policies verifying `user.tenantId == product.tenantId` on every franchisee read/write.
- **Transport & Headers**: HTTPS enforcement, HSTS, Security Headers (`X-Content-Type-Options`, `Content-Security-Policy`, `Referrer-Policy`).
- **Secrets & Logging**: No keys in `appsettings.json` (use `.env` / User Secrets / Azure Key Vault); redact `Authorization`, passwords, and full street addresses from structured logs.
- **Payment Security**: Never handle raw card numbers; use tokenized payment intents with HMAC signature verification and idempotency keys.

---

## 6. Phased Delivery Plan

| Phase | Scope | Key Verification |
| :--- | :--- | :--- |
| **Phase 1: Auth, Roles & Guest Cart Merge** | `users` & `franchises` containers, JWT auth (`/signup`, `/login`, `/refresh`), `Shopper`/`FranchiseAdmin`/`SuperAdmin` policies, guest-to-user cart merge. | Unit & integration tests for `401`/`403`, cross-tenant isolation, and guest cart merge. |
| **Phase 2: Multi-Tenant Catalogue & Price-ASC Search** | Hierarchical PK `[/tenantId, /id]`, composite index `(priceInr ASC, id ASC)`, Franchisee CRUD endpoints, Super Admin franchise/user management. | Paging & sorting tests proving `priceInr ASC` order with continuation tokens; ETag `412` tests. |
| **Phase 3: Live/Custom Addresses & Secured Checkout** | Address book endpoints + validation, durable `CheckoutSaga`, payment intent HMAC verification, immutable address & payment snapshots on `Order`. | Concurrency & failure-injection tests (stock rollback on payment failure). |
| **Phase 4: Frontend Portals & Storefront Flows** | Login/Sign-Up gate at checkout, Live/Custom address picker, Franchisee Portal UI, Super Admin Console UI. | Vitest + React Testing Library + `vitest-axe` tests for all roles & checkout gates. |
