# IPL Franchise Merchandise Store

Full-stack e-commerce application built with **ASP.NET Core Web API (.NET 11)**, **Azure Cosmos DB SDK v3**, and **React + TypeScript**.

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
The API listens on `http://localhost:5000` (or the port printed in console) and seeds 6 IPL products (`MI Jersey`, `CSK Cap`, `RCB Flag`, `KKR Signed Photo`, `GT Jersey`, `RR Cap`).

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

## Key API Endpoints (`/api/v1`)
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
