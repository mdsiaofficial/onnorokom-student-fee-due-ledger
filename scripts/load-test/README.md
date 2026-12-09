# Load test (k6)

Hammers the money paths against a running stack: payments (with idempotent replays) and reversals
(with double-click duplicates) on a small pool of students, so the same student rows and the same
branch receipt counter are contended by many cashiers at once.

```bash
docker compose up -d --build db redis backend
docker run --rm --network host -i grafana/k6 run - < scripts/load-test/payments.js
# or: docker compose --profile loadtest run --rm k6
```

Options (env): `BASE_URL` (default `http://localhost:8080`), `STUDENTS` (default 100).
Thresholds: no unexpected response (anything but 201 / 200 replay / 201 reversal / 409 duplicate
reversal) and p95 < 1000 ms for payments and p95 < 500 ms for reversals (all payments of one branch serialise on its receipt counter row by design). k6 exits non-zero if a threshold fails.

Measured results: see [RESULTS.md](RESULTS.md).
