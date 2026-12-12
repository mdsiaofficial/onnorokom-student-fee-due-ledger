AI usage - Student Fee and Due Ledger

1. Tools I used
Claude through OpenCode. A main session split my written plan into slices; subagents took one each: backend, tests, frontend, load test, documents.

2. What AI generated, what I decided
Agents wrote most code from my plan: .NET 11 minimal API, EF Core model and migrations, fee calculator, payment and reversal services, xUnit tests, k6 script, React screen in Bangla and English.

Design was mine: per-branch counter inside payment transaction, student-row locking, append-only reversals, Redis for catalog lists only, Dhaka report day. I set limits.

3. Mistakes caught in review
- Discount split could overflow long at large fees. Now Int128, courses capped at 100 per program and admission, huge-fee test added.
- Lost Redis invalidation could revive stale lists. Cache now pauses and bypasses for 60 seconds after a lost invalidation.
- Reversal totals computed after commit could be skewed by a racing payment. Now inside the student lock, pre-commit.
- Missing counter row would have issued sequence 0. Now an internal error.
- Replay with different receivedAt passed quietly. Now 422 if client sent one and it differs.
- TRUNCATE bypassed update and delete triggers. Statement-level TRUNCATE trigger added.
- Parser text leaked into 400s. Now generic, search capped at 100 characters.

4. How I verified
Real PostgreSQL, no mocks: 150 parallel payments on one student, payments racing reversals, gapless receipts, 20 parallel requests under one key, two hosts on one database. Redis-outage test: API stayed ready and correct. k6: 8,193 payments plus replays and reversals, then SQL checks in scripts/load-test/RESULTS.md. A separate review and security audit found these fixes.
