# AI Usage Disclosure (`AI-USAGE.md`)

## Tools Used
- **Antigravity (Gemini)**: Used for initial solution scaffolding, boilerplate generation (DTOs, Cosmos DB document mappings, React components, Vitest/xUnit test suites, Dockerfiles, and CI YAML), and drafting `DESIGN.md` and `README.md`.

## Where AI Helped
- Rapidly scaffolding the 4-layer .NET 11 solution (`Domain`, `Application`, `Infrastructure`, `Api`) and React + TypeScript + Vite frontend.
- Generating comprehensive boundary, concurrency (`Task.WhenAll`), and accessibility (`vitest-axe`) test cases.

## Human Engineering & Verification
- Designed and reviewed the Cosmos DB partition key strategy (`/id` for products to prevent hot partitions; `/userId` for carts, orders, and idempotency).
- Designed the optimistic-concurrency Saga with reverse compensating stock rollback for multi-partition checkouts.
- Verified all builds and automated tests (`dotnet test`, `npm run build`, `npm test`) locally.
