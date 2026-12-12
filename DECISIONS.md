Decisions - Student Fee and Due Ledger

1. Receipts
Receipt = 3-digit branch code + 7-digit sequence (0010000042), from a per-branch counter inside the transaction. Codes lowest free 1-999. No Postgres SEQUENCE (rollback gaps); ours rolls back, gapless. Caps 999 branches, 9,999,999 each; worst: 461 req/s, p95 458 ms. Lock order student then counter.

2. Concurrency
Payments and reversals: FOR UPDATE student row, write; no in-process locks, stateless across instances. Same student serial, others parallel. Reversals take that lock, totals inside it pre-commit. Proof: 150 parallel on one student; two hosts, one DB, 60 alternating; k6 8,193 payments, no over-payment/gaps, top sequence 8193.

3. Idempotency
Globally unique Idempotency-Key: one key, one payment; UUID reused on retry. Same key/student/branch/amount + receivedAt if sent: 200, Idempotent-Replayed true, current totals. Parallel loser retries. Different inputs: 422 IDEMPOTENCY_KEY_REUSED. Omitted receivedAt uncompared on replay.

4. Reversals
Append-only row, payment untouched, payment_id unique; second reversal 409 ALREADY_REVERSED. Triggers incl statement-level block UPDATE/DELETE/TRUNCATE. Booked to original branch, counted on reversal day; reason max 500 chars. Its own receipt from that counter references the original; never reused.

5. Report day
Bangladesh day, fixed UTC+6; dates = Dhaka midnight-to-midnight UTC. No DST since 2009, exact offset, no tz database. receivedAt optional (server now if omitted); future 422 FUTURE_RECEIVED_AT, no skew; back-dating allowed.

6. Money
Whole BDT bigint; discountPercent decimal 0-100, max 2 places. Discount half-up in integers: fee*hundredths + 5000 over 10000. Largest-remainder split, ties earlier course. Int128 safe. Admission snapshots fee and share per course; later changes: new admissions only.

7. Redis
Catalog only (branch/program lists): 60 second TTL, invalidated on write. No money, receipts, counters, keys or locks. Fail-open: down/slow reads Postgres; failed call pauses 10s, lost invalidation pauses full 60 seconds until entries expire. No connection string: in-memory cache.

8. Limits and production
Limits: mobile 7-15 digits, fee 1-100m, payment 1-1b (due caps), courses 100, search 100 chars, key 8-100 non-space; branch names unique ignoring case (409), program names repeat; students header-branch, 200/1,000, unpaged. No login by design.
Production: cashier/manager/admin roles, branch from token, privileged reversals logged, fee-change audit; DB role insert/select only, migrations separate owner; Swagger off, no error detail, TLS/secrets, CORS, rate limits; keys caller-scoped 24-72h; watch counter past 9,999,999, shard; SQL aggregation, keyset paging, trigram search, read replica, real tz, injectable clock, logs/metrics/alerts.
