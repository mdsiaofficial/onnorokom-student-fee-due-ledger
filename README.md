# Student Fee & Due Ledger

A containerized fee-collection and due-tracking system for a training institute, built with **.NET 11 Minimal APIs**, **PostgreSQL 19**, **Redis 8** and **React 19 (TypeScript + Vite + Tailwind CSS 4)**.

Branches admit students into programs (a program is a set of courses with fees), apply a percentage discount, collect part-payments against a receipt, and reverse mistakes. The money rules are strict: **a student can never pay more than they owe, receipt numbers are gapless per branch, a repeated request never takes a payment twice, and the payment ledger is append-only** — even with several backend instances on one database.

Design choices and trade-offs are in [`DECISIONS.md`](DECISIONS.md), the stack in [`TECH_STACK.md`](TECH_STACK.md), and AI usage in [`AI_USAGE.md`](AI_USAGE.md).

---
## Before details - in short

Start using docker:

```bash
docker compose up --build -d
```

Stop the docker:

```bash
docker compose down
```

Automatic test:

  ```bash
  docker compose --profile test build backend-tests
  docker compose --profile test run --rm backend-tests
  ```

Load test k6:

```bash
docker compose up -d --build db redis backend
docker run --rm --network host -i grafana/k6 run - < scripts/load-test/payments.js
# or: docker compose --profile loadtest run --rm k6
```

## 1. Quick Start

Run the complete stack with a single command (no local runtime installations required):

```bash
docker compose up --build -d
```

* **Frontend UI**: [http://localhost:3000](http://localhost:3000)
* **Backend API**: [http://localhost:8080](http://localhost:8080)
* **Interactive Swagger Docs**: [http://localhost:8080/swagger](http://localhost:8080/swagger)
* **Health Readiness**: [http://localhost:8080/health/ready](http://localhost:8080/health/ready) (liveness: `/health/live`)

On first start the backend applies the migrations and seeds a demo dataset, so the UI is usable immediately: 6 branches (Dhaka, Chattogram, Sylhet, Khulna, Rajshahi, Barishal), 6 programs with courses, and the same 10 demo students in every branch (60 total) covering full, partial, installment, historical, cross-branch and small payments, no payment, and reversed payments at varied discounts. Seeding only happens on an empty database (`SEED_DEMO_DATA`).

To stop all containers (data is kept in a named volume):
```bash
docker compose down
```

### Reset the database

```bash
docker compose down -v        # also deletes the db volume (student_fee_ledger_db_data)
docker compose up --build -d  # fresh schema + demo data
```

---

## 2. Using the UI

The UI is Bangla by default; the **English / বাংলা** toggle in the header switches it (the choice is remembered). Pick your **branch** in the header dropdown first — admissions and payments are disabled without one.

1. **Setup** (`/setup`)
   * *Branches*: enter a name and create it. The system assigns a 3-digit code (`001`…`999`) that prefixes every receipt number. Names are unique (case-insensitive).
   * *New program*: a program name plus one or more courses, each with a fee in whole BDT.
   * *Programs & courses*: edit a course fee. A changed fee only applies to **new** admissions; existing students keep the fee they were admitted at.
2. **Admission** (`/admission`) — student name, mobile (7–15 digits, optional leading `+`), program, one or more of its courses, and a discount percent (0–100, up to 2 decimals). The saved admission shows the total fee, discount and payable.
3. **Students** (`/students`) — the newest students first for the header branch, with total payable / paid / due. Search by name or mobile; the list is capped (default 200). Click **Details**.
4. **Student details** (`/students/:id`)
   * *Take payment*: amount (whole BDT, not above the current due). The receiving branch is the one chosen in the header (the cashier's branch — it may differ from the admission branch). *Received at* is optional: leave it empty for "now", or enter a past time in Bangladesh time. On success the receipt number (e.g. `0010000001`) is shown.
   * Double-clicking or retrying after a timeout never takes the payment twice (the form sends an `Idempotency-Key`).
   * *Payments & reversals*: every receipt with its branch and status. **Reverse** asks for a mandatory reason; the receipt stays in the list marked *Reversed* and the due goes back up.
5. **Daily collections** (`/collections`) — pick a date (Bangladesh day) for the header branch: payments received that day, reversals made that day, and the net collection.
6. **Due report** (`/due-report`) — per program for the header branch: student count, total payable, total paid, total due, plus a grand total.

---

## 3. Automated Tests

All backend tests are xUnit integration tests that boot the real API (`WebApplicationFactory<Program>`) against a **real PostgreSQL** (each run creates and drops its own throwaway database, so nothing is left behind and no manual cleanup is needed).

### Run everything

* **Via Docker (recommended)**:
  ```bash
  docker compose --profile test build backend-tests
  docker compose --profile test run --rm backend-tests
  ```
  *(Or `./scripts/test-e2e.sh`; `./scripts/test-e2e.sh local` runs `dotnet test` on the host.)*
* **Locally** (needs a reachable PostgreSQL; see below):
  ```bash
  dotnet test backend/StudentFeeLedger.sln --logger:"console;verbosity=normal"
  ```

For local runs, point the tests at a PostgreSQL with `ConnectionStrings__Default` (or `TEST_CONNECTION_STRING`); without it the fixture tries `localhost:5432` with `postgres/postgres`. The Postgres user must be allowed to `CREATE DATABASE`.

```bash
docker run -d --rm --name sfl_pg -e POSTGRES_PASSWORD=postgres -p 55432:5432 postgres:19-alpine postgres -c max_connections=250
ConnectionStrings__Default="Host=localhost;Port=55432;Database=student_fee_ledger;Username=postgres;Password=postgres;" \
  dotnet test backend/StudentFeeLedger.sln
```

### Run a category

Append `--filter` (Docker: after the service name; local: after `dotnet test …`):

| Category | Filter | What it proves |
|---|---|---|
| Concurrency — payments | `FullyQualifiedName~ConcurrentPaymentsTests` | 150 parallel payments never exceed the payable; accepted sum == payable |
| Receipt numbers | `FullyQualifiedName~ReceiptSequenceTests` | gapless per-branch numbers under parallel load, independent branches |
| Idempotency | `FullyQualifiedName~IdempotencyTests` | same key → one payment (also 20 in parallel); different payload → 422 |
| Reversals | `FullyQualifiedName~ReversalTests` | append-only reversal, 409 on repeat, never-reused receipts, payments racing a reversal |
| Reports | `FullyQualifiedName~CollectionReportTests` | Asia/Dhaka day boundaries, reversal counted on its own day |
| Fee maths & snapshot | `FullyQualifiedName~FeeCalculatorTests\|FullyQualifiedName~FeeSnapshotTests` | half-up rounding, largest-remainder split, fee snapshot at admission |
| API contract | `FullyQualifiedName~ApiContractTests` | status codes, ProblemDetails + error codes, append-only triggers |
| Redis outage | `FullyQualifiedName~RedisOutageTests` | API stays ready and correct with Redis unreachable |
| Hardening / multi-instance | `FullyQualifiedName~HardeningTests` | two app instances on one DB (60 payments + reversals), cache staleness, limits, TRUNCATE blocked |

```bash
# Docker
docker compose --profile test run --rm backend-tests --filter "FullyQualifiedName~ConcurrentPaymentsTests"
# Local
dotnet test backend/StudentFeeLedger.sln --filter "FullyQualifiedName~ConcurrentPaymentsTests"
```

### Frontend tests

```bash
cd frontend
npm ci
npm test        # vitest run — date/number/branch-code formatters
npm run build   # tsc -b && vite build (type-check)
```

---

## 4. Load Test (k6)

`scripts/load-test/payments.js` hammers payments (each followed by an idempotent replay) and reversals (each followed by a duplicate reversal) on 100 students of **one** branch, so every payment contends on one receipt-counter row — the worst case by design.

```bash
docker compose up -d --build db redis backend
docker run --rm --network host -i grafana/k6 run - < scripts/load-test/payments.js
# or: docker compose --profile loadtest run --rm k6
```

Options: `BASE_URL` (default `http://localhost:8080`), `STUDENTS` (default 100). Full details: [`scripts/load-test/README.md`](scripts/load-test/README.md).

**Measured** (laptop, everything on one machine, one backend instance, ramp 5→50 VUs, 50 VUs for 30 s; [`RESULTS.md`](scripts/load-test/RESULTS.md)):

| Metric | Value |
|---|---|
| Payments created (201) / idempotent replays (200) | 8,193 / 8,193 |
| Reversals created (201) / duplicate reversals (409) | 2,489 / 2,489 |
| HTTP requests | 21,466 (~461 req/s) |
| Checks passed | 21,364 / 21,364 |
| Unexpected responses | 0.00 % |
| Payment p95 | 458 ms |
| Reversal p95 | 74 ms |
| All requests avg / p90 / p95 | 88 ms / 270 ms / 362 ms |

Integrity check afterwards (SQL): 8,193 payments with `receipt_seq` 1…8,193 (gapless, no duplicates); 0 students with non-reversed payments above their payable.

---

## 5. Configuration

Each app owns one env file, loaded by Docker Compose (`env_file:`). Both files are committed with working local defaults (no real credentials), so `docker compose up` needs no setup. Templates: `backend/.env.example`, `frontend/.env.example`.

### `backend/.env`

| Variable | Default | Purpose |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Development` | Environment name |
| `ASPNETCORE_HTTP_PORTS` | `8080` | Port Kestrel listens on |
| `POSTGRES_USER` / `POSTGRES_PASSWORD` / `POSTGRES_DB` | `postgres` / `postgres` / `student_fee_ledger` | Bootstraps the `db` service |
| `ConnectionStrings__Default` | `Host=db;Port=5432;Database=student_fee_ledger;Username=postgres;Password=postgres;Include Error Detail=true;` | PostgreSQL connection used by the API. Keep credentials in sync with the `POSTGRES_*` values |
| `REDIS_CONNECTION_STRING` | `redis:6379` | Redis for the branch/program cache. **Empty** → in-memory cache (no Redis needed). Unreachable → the API falls back to the database |
| `SEED_DEMO_DATA` | `true` | Seed the demo dataset (6 branches, 6 programs, 60 students with payments and reversals) when the database is empty |
| `CORS_ALLOWED_ORIGINS` | `http://localhost:3000` | Comma-separated browser origins allowed to call the API |

### `frontend/.env`

| Variable | Default | Purpose |
|---|---|---|
| `VITE_API_BASE_URL` | `http://localhost:8080` | Backend URL **as the browser reaches it** (not the Docker-internal `backend` host) |

### Switching connections

* **External PostgreSQL / Redis**: edit `ConnectionStrings__Default` and `REDIS_CONNECTION_STRING` in `backend/.env`, then `docker compose up -d --force-recreate backend` (the `db`/`redis` services can then be ignored).
* **Run the API on the host** against the Compose database: uncomment `ports: - "5432:5432"` under `db` in `docker-compose.yml`, use `Host=localhost` in the connection string, then
  ```bash
  docker compose up -d db redis
  set -a; source backend/.env; set +a
  ConnectionStrings__Default="Host=localhost;Port=5432;Database=student_fee_ledger;Username=postgres;Password=postgres;" REDIS_CONNECTION_STRING=localhost:6379 \
    dotnet run --project backend/src/StudentFeeLedger.Api
  ```
  (Redis has no host port either; leave `REDIS_CONNECTION_STRING` empty to use the in-memory cache.)
* **Different API URL for the UI** (another host/port): set `VITE_API_BASE_URL` in `frontend/.env`, add the UI's origin to `CORS_ALLOWED_ORIGINS`, and `docker compose up -d --force-recreate frontend backend`.
* After changing `POSTGRES_PASSWORD` on an existing volume, recreate it: `docker compose down -v`.

---

## 6. API

Base URL `http://localhost:8080`. JSON is camelCase; errors are RFC 7807-style `application/problem+json` with `type`, `title`, `status`, `detail` and a stable **`code`**. Money is whole BDT (integers). Full contract: [Swagger](http://localhost:8080/swagger).

| # | Method & path | Purpose | Success | Error codes |
|---|---|---|---|---|
| 1 | `POST /branches` | Create a branch (gets a 3-digit code + receipt counter) | 201 | 400 `INVALID_BRANCH_DATA`, 409 `BRANCH_NAME_EXISTS`, 422 `BRANCH_LIMIT_REACHED` |
| 2 | `GET /branches` | List branches (cached) | 200 | — |
| 3 | `POST /programs` | Create a program with its courses (1–100) | 201 | 400 `INVALID_PROGRAM_DATA` |
| 4 | `GET /programs` | List programs with courses (cached) | 200 | — |
| 5 | `PATCH /courses/{courseId}` | Change a course's current fee (new admissions only) | 200 | 400 `INVALID_COURSE_DATA`, 404 `COURSE_NOT_FOUND` |
| 6 | `POST /students` | Admit a student (fee snapshot + discount) | 201 | 400 `INVALID_STUDENT_DATA` / `INVALID_DISCOUNT_PERCENT`, 404 `BRANCH_NOT_FOUND` / `PROGRAM_NOT_FOUND` / `COURSE_NOT_FOUND`, 422 `COURSE_NOT_IN_PROGRAM` |
| 7 | `GET /students?search=&name=&mobile=&branchId=&programId=&limit=` | List students, newest first (`limit` 1–1000, default 200; `search`/`name`/`mobile` ≤ 100 chars) | 200 | 400 `INVALID_LIMIT` / `INVALID_SEARCH`, 404 `BRANCH_NOT_FOUND` / `PROGRAM_NOT_FOUND` |
| 8 | `GET /students/{studentId}` | Student with courses, totals and payments (+ reversal info) | 200 | 404 `STUDENT_NOT_FOUND` |
| 9 | `POST /students/{studentId}/payments` | Take a payment. **Header `Idempotency-Key` required.** Body: `branchId`, `amount`, optional `receivedAt` | 201 (200 + `Idempotent-Replayed: true` on replay) | 400 `IDEMPOTENCY_KEY_REQUIRED` / `INVALID_IDEMPOTENCY_KEY` / `INVALID_PAYMENT_DATA`, 404 `STUDENT_NOT_FOUND` / `BRANCH_NOT_FOUND`, 422 `AMOUNT_EXCEEDS_DUE` / `FUTURE_RECEIVED_AT` / `IDEMPOTENCY_KEY_REUSED` / `RECEIPT_SEQUENCE_EXHAUSTED` |
| 10 | `POST /payments/{paymentId}/reversal` | Reverse a payment (body: `reason`, required) | 201 | 400 `INVALID_REVERSAL_DATA`, 404 `PAYMENT_NOT_FOUND`, 409 `ALREADY_REVERSED` |
| 11 | `GET /branches/{branchId}/collections?date=YYYY-MM-DD` | Payments and reversals for a Bangladesh day, with net total | 200 | 400 `INVALID_DATE`, 404 `BRANCH_NOT_FOUND` |
| 12 | `GET /branches/{branchId}/due-report` | Per-program payable / paid / due for the branch's students | 200 | 404 `BRANCH_NOT_FOUND` |

Also: `GET /health/live`, `GET /health/ready` (database reachable, else 503). Any malformed body or parameter returns 400 `BAD_REQUEST`; unexpected failures return 500 `INTERNAL_SERVER_ERROR` with a generic message.

---

## 7. Project Structure

```
.
├── docker-compose.yml        # db, redis, backend, frontend (+ test / loadtest profiles)
├── README.md  DECISIONS.md  TECH_STACK.md  AI_USAGE.md
├── scripts/
│   ├── test-e2e.sh           # docker (default) or local test runner
│   └── load-test/            # k6 script, README and measured RESULTS.md
├── backend/
│   ├── .env                  # API + PostgreSQL + Redis configuration
│   ├── Dockerfile            # build → test-runner → runtime stages
│   ├── StudentFeeLedger.sln
│   ├── src/StudentFeeLedger.Api/
│   │   ├── Domain/           # entities, ProblemException
│   │   ├── Application/Services/   # Branch, Program, Student, Payment, Report services + FeeCalculator
│   │   ├── Infrastructure/   # EF Core context + migrations, migrator/seeder, CatalogCache (Redis)
│   │   ├── Endpoints/        # Minimal-API route groups
│   │   ├── Validation/       # FluentValidation validators, limits, Idempotency-Key check
│   │   ├── Middleware/       # ProblemDetails exception handler
│   │   └── Contracts/        # request / response DTOs
│   └── tests/StudentFeeLedger.Tests/   # xUnit integration + concurrency tests, fixtures
└── frontend/
    ├── .env                  # VITE_API_BASE_URL
    └── src/                  # api/, components/, pages/, stores/, hooks/, i18n/ (bn, en), utils/
```
