Technology stack - Student Fee and Due Ledger

Goal: money right under concurrency: no over-collect, skip/repeat receipt, double-charge, history rewrite. Transactions, row locks, integer money, concurrency tests on real DB.

1. Backend
.NET 11 minimal APIs, nullable. EF Core 11.0.1, Npgsql 11.0.0, snake-case; raw SQL for FOR UPDATE/counter UPDATE RETURNING. PostgreSQL 19 Alpine: transactions, row locks, unique indexes, triggers, timestamptz. FluentValidation 12.2.0. Redis 11.0.1 catalog only, fail-open. Swagger 11.0.1, ProblemDetails, System.Text.Json camelCase. Guid v7 keys; advisory locks; integer money long/bigint, Int128 split.

Domain entities; Application services/transactions/fee calculator; Infrastructure DbContext/migrations/seeder/cache, only Postgres/Redis layer; Endpoints HTTP. Stateless.

2. Frontend
React 19.3, TypeScript 7; Vite 8, Tailwind 4; React Query 5, Zustand 5; i18next bn/en key-identical; axios 1 interceptor; react-router-dom 7; lucide; Fontsource offline; clsx/tailwind-merge; Vitest 5.

3. Running it
Docker multi-stage: .NET 11 SDK build, Alpine non-root runtime, test stage. Compose four services health-gated: API after DB/Redis, frontend after API; wget; test/loadtest profiles; env files; volume student_fee_ledger_db_data survives down; ports 3000/8080; ICU on.

4. Testing
xUnit 2.9.3 + ASP.NET Core testing boots real program on throwaway real Postgres, dropped at exit (in-memory cannot model FOR UPDATE/triggers/races). Covered: 150 parallel one student, gapless receipts, reversal races, two hosts, one payment/key (20 parallel), money/reports/contract/resilience; Vitest formatters. k6: 8,193 payments + replays/reversals, SQL checks.

5. Not used
No Redis for money/counters/keys/locks, catalog only; no SEQUENCE (rollback gaps); no in-process locks (fail across instances); no float/decimal; no auth; no MediatR/CQRS/queue.

6. Commands
Start: docker compose up --build -d
Tests: docker compose --profile test build backend-tests, then docker compose --profile test run --rm backend-tests. Rebuild after backend changes.
Load: docker run --rm --network host -i grafana/k6 run - < scripts/load-test/payments.js
Reset: docker compose down -v
Docs: http://localhost:8080/swagger
