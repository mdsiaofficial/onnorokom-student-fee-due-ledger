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


* **Frontend UI**: [http://localhost:3000](http://localhost:3000)
* **Backend API**: [http://localhost:8080](http://localhost:8080)
* **Interactive Swagger Docs**: [http://localhost:8080/swagger](http://localhost:8080/swagger)
* **Health Readiness**: [http://localhost:8080/health/ready](http://localhost:8080/health/ready) (liveness: `/health/live`)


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