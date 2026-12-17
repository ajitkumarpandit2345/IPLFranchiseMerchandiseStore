# IPL Frenz Store

Full-stack multi-franchise IPL merchandise e-commerce application built with **ASP.NET Core Web API (.NET 11)**, **Azure Cosmos DB SDK v3**, and **React + TypeScript**.

## Prerequisites
- [.NET 11 SDK](https://dotnet.microsoft.com/) (`11.0.100`)
- [Node.js 24+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/) (for running the Cosmos DB Linux Emulator & full stack via Docker Compose)

---

## Quick Start (One Command via Docker Compose)
```bash
docker compose up --build
```
- **Frontend**: http://localhost:5173
- **API**: http://localhost:5000 (`GET /health/live`, `GET /health/ready`)
- **Cosmos DB Emulator**: https://localhost:8081

---

## Local Development (Without Docker)

### 1. Run the Backend API
By default, `appsettings.json` connects to the local Cosmos DB Emulator at `https://localhost:8081`.
To run locally **without** starting the Cosmos DB Emulator (using the built-in thread-safe `InMemory` provider):
```bash
dotnet run --project src/IplStore.Api -- --Cosmos:StorageProvider=InMemory
```
The API listens on `http://localhost:5000` (or the port printed in console) and seeds all **10 IPL franchises** (`CSK`, `DC`, `GT`, `KKR`, `LSG`, `MI`, `PBKS`, `RR`, `RCB`, `SRH`) with **50+ official merchandise products** (at least 5 per franchise).

### 2. Run the Frontend
```bash
cd frontend
npm install
npm run dev
```
Open http://localhost:5173. The Vite dev server proxies `/api/*` to `http://localhost:5000`.

---

## Running Automated Tests

### Backend Unit & Integration Tests (xUnit)
```bash
dotnet test
```
Covers:
- `IplStore.UnitTests`: Stock boundary (`1 -> 0`), cart quantity boundaries (`1`, `10`, `0`, `11`), INR 2-decimal validation, shipping threshold (`₹999.00`).
- `IplStore.IntegrationTests`: Full Asha & Ravi walkthrough, parallel `Task.WhenAll` race on the last `KKR Signed Photo`, Saga rollback on partial failure, idempotent cart & checkout retries, `412 Precondition Failed` on stale ETag, price-change acceptance gate, and `429` rate limiting with `Retry-After`.

### Frontend Tests (Vitest + React Testing Library + `vitest-axe`)
```bash
cd frontend
npm test
```
Covers typed API client contracts, validation errors, price-change acceptance, double-submit/retry `orderId` stability, and `axe` accessibility checks.

---

## Version 2 – 4 Multi-Franchisee Platform
See [DESIGN_v2.md](implementation/DESIGN_v2.md), [DESIGN_v3.md](implementation/DESIGN_v3.md), and [DESIGN_v4.md](implementation/DESIGN_v4.md) for the platform evolution and architecture.

### Demo Accounts (Seeded Automatically)
| Role | Email | Password | Scope |
| :--- | :--- | :--- | :--- |
| **Super Admin** | `superadmin@iplstore.in` | `Super@123` | All 10 franchises, registered shoppers, orders, universal audit logs |
| **Franchise Admin (MI/CSK/etc.)** | `{code}.admin@iplstore.in` | `Franchise@123` | Tenant-isolated products & shipping status updates (e.g. `mi.admin@iplstore.in`) |
| **Shopper (Ajit Pandit)** | `ajit.pandit@iplstore.in` | `Shopper@123` | Saved address, checkout & shipping tracking |
| **Shopper (Keshav Pandit)** | `keshav.pandit@iplstore.in` | `Shopper@123` | Saved address, checkout & shipping tracking |

### Key v2 API Endpoints (`/api/v2`)
- `POST /api/v2/auth/signup`, `POST /api/v2/auth/login`, `GET /api/v2/auth/me` — JWT auth with automatic guest-cart merge (`X-Guest-Id`)
- `GET /api/v2/products` — Public catalogue sorted **ascending by price** (`priceInr ASC`), defaulting to `pageSize=8`
- `GET/PUT/DELETE/POST /api/v2/cart/*` — Guest (`X-Guest-Id`) & authenticated shopper cart
- `GET/POST/PUT/DELETE /api/v2/me/addresses` — Saved, live GPS, and custom Indian PIN-validated delivery addresses
- `POST /api/v2/payment-intent` & `POST /api/v2/checkout` — Secured checkout with HMAC payment verification & Saga rollback
- `GET/POST/PUT/DELETE /api/v2/franchise/products`, `GET /api/v2/franchise/orders`, `PATCH /api/v2/franchise/orders/{orderId}/shipping` — Tenant-isolated Franchisee Portal & shipping tracking updates
- `GET/POST/PATCH /api/v2/admin/franchises`, `/api/v2/admin/users`, `PATCH /api/v2/admin/users/{userId}/status`, `/api/v2/admin/orders`, `/api/v2/admin/audit` — Super Admin Console & universal audit log

---

## Key v1 API Endpoints (`/api/v1`)
- `GET /api/v1/products?q=&type=&franchise=&pageSize=&continuationToken=` — Paged search & listing
- `GET /api/v1/products/{id}` — Product details + `ETag` header
- `PATCH /api/v1/admin/products/{id}` — Optimistic-concurrency price/stock update (`X-Role: admin`, `If-Match`)
- `GET /api/v1/admin/products/{id}/audit` — Price & stock audit trail (`X-Role: admin`)
- `GET /api/v1/cart` — Live-enriched cart with price-change & stock-issue flags
- `PUT /api/v1/cart/items` — Idempotent add/update (`X-Request-Id`)
- `DELETE /api/v1/cart/items/{productId}` — Idempotent remove (`X-Request-Id`)
- `POST /api/v1/cart/accept-price` — Accept updated prices (`X-Request-Id`)
- `POST /api/v1/checkout` — Idempotent all-or-nothing checkout (`orderId`)
- `GET /api/v1/orders?from=&to=&pageSize=&continuationToken=` — Paged UTC order history (newest first)
