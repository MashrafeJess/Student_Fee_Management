# Decisions

Why this system is built the way it is. Each entry is a choice that had a plausible alternative,
so the reasoning is worth recording.

## 1. The database enforces the money rules, not just the application

Every rule the brief calls mandatory is expressed as a constraint or trigger in PostgreSQL, and
only then as a check in C#:

| Rule | Where it is actually enforced |
|---|---|
| A student can never pay more than their payable | `ck_students_not_overpaid` |
| `total_payable = total_fee - discount_amount` | `ck_students_payable_consistent` |
| Discount is 0–100% | `ck_students_discount_range` |
| A receipt number is exactly 10 digits | `ck_payments_receipt_format` |
| A payment can be reversed at most once | `ux_payment_reversals_payment` |
| Payments and reversals are never edited or deleted | `fee_payments_immutable`, `fee_payment_reversals_immutable` |

The application checks exist to return a friendly message. The database checks exist because the
application is not the only thing that will ever touch this data — a migration, an admin with
`psql`, or a future second service will. A money ledger whose correctness lives only in one
service's code is one careless `UPDATE` away from being wrong.

This was verified rather than assumed: issuing `UPDATE payments SET amount = ...` and
`DELETE FROM payments` directly in `psql` are both rejected by the triggers, and a direct
`UPDATE students SET total_paid = total_payable + 1` is rejected by the check constraint.

**Trade-off:** the rules are now in two places and must be kept in step. Accepted, because the
cost of a silent money error is far higher than the cost of a duplicated rule.

## 2. Gapless receipt numbers come from a counter row, not a SEQUENCE

The brief requires a receipt series with no gaps. A PostgreSQL `SEQUENCE` cannot do this: sequences
are deliberately non-transactional, so a rolled-back payment permanently burns its number.

Instead each branch has a row in `branch_receipt_sequences`, and the number is taken with an
`UPDATE ... RETURNING` inside the payment transaction. If the payment rolls back, so does the
number.

**Trade-off:** that row is a serialisation point — two cashiers at the same branch cannot be
issued numbers in parallel. This is not an implementation limitation but a consequence of what
"gapless and strictly ordered" means; any correct implementation has the same bottleneck.

The load test locates the bottleneck rather than assuming it. Concentrating 1000 payments on a
single student runs at 205.6/sec, while spreading the same 1000 over twenty students runs at
130.2/sec. If the per-student advisory lock were the limit, the single-student run would be the
slower of the two; it is the faster one. Both draw from the same per-branch counter, so that counter
is the real serialisation point, and spreading across students only adds row and page contention
without relieving it.

This was proved by the due-ceiling load test: 1000 concurrent payments against a student who could
only accept 500 produced exactly 500 receipts numbered `0000001..0000500`. The 500 rejected
payments consumed no numbers at all.

## 3. Receipt format: 3-digit branch code + 7-digit serial

`0070000027` is branch 007, receipt 27. The brief asks that a receipt number make it clear which
branch issued it, and that it be 10 digits. Three digits allow 999 branches and seven allow
9,999,999 receipts per branch; exhausting either raises an explicit error rather than silently
wrapping or widening the number.

The branch code itself is assigned from a sequence on branch insert, so it is stable and short
rather than being derived from the branch's row id.

## 4. No overpayment: one conditional UPDATE under a per-student lock

Taking money is:

```sql
SELECT fee_lock_student(:studentId);          -- pg_advisory_xact_lock, released on commit
UPDATE students SET total_paid = total_paid + :amount
 WHERE id = :studentId AND total_paid + :amount <= total_payable;
```

If that `UPDATE` touches 0 rows, the amount exceeded the due and the request becomes a 422. The
check and the write are a single statement, so there is no window between "read the due" and
"write the new total" for another cashier to slip into.

The advisory lock is taken on the student, not the table, and is held only for the transaction. It
is what makes the payment and the reversal paths serialise against each other across *all* API
instances, not just within one process — a `lock` statement in C# would only protect a single
server.

**Verified:** 64 concurrent cashiers paying into one student with 500,000 payable and 1000 payments
of 1000 taka produced exactly 500 accepted and exactly 500 rejected. Not 499, not 501.

## 5. The ledger is append-only; a reversal is a new row

Reversing a payment does not modify or delete it. It inserts a `payment_reversals` row, flips the
payment's `is_reversed` flag, and subtracts the amount from the student's `total_paid`. The
original payment, its receipt number and its timestamp stay exactly as they were.

A reversal **increases** the student's due, because it takes back money that was previously
counted as paid.

**Trade-off:** reports must remember to exclude reversed payments, and the table grows forever.
Both are acceptable: an audit trail that can be edited is not an audit trail.

## 6. Bangladesh day is computed once, on write, and stored

Timestamps are stored in UTC, but "which day did this money arrive on" is a Bangladesh question.
Every payment carries `received_on_bd_date` and every reversal carries `reversed_on_bd_date`,
computed at insert time by `fee_bd_date()` (UTC + 6).

The daily collection report then filters on an indexed date column instead of applying a timezone
conversion to every row at query time. The report is also immune to the server's own timezone — the
API, the database and the browser can each be set to anything.

The frontend does the same in reverse: it formats with `Intl.DateTimeFormat(..., { timeZone:
'Asia/Dhaka' })` and converts date-time input to UTC by arithmetic, never via the browser's local
zone. Tested on five machine timezones (Asia/Dhaka, UTC, America/New_York, Pacific/Kiritimati,
Europe/London) with identical output.

## 7. `clock_timestamp()`, not `now()`, in the future-date guards

This one was a real bug, found by testing. PostgreSQL's `now()` returns the time the *transaction*
started. The application sets `ReversedAt = DateTime.UtcNow` after opening the transaction, so a
guard written as `reversed_at > now()` rejected every legitimate reversal as "in the future".

`clock_timestamp()` returns the actual current time and is correct here. Fixed in migration
`LedgerClockFix`.

## 8. Discount rounds half-up, and the fee is frozen at enrolment

`decimal.Round(..., MidpointRounding.AwayFromZero)` — 50% of 175 is 87.5, which becomes **88**, not
87. Banker's rounding is the .NET default and would have given 88 here too but 86 for 172.5; for
money owed by a student, consistently rounding the discount up in the student's favour is easier to
explain at a counter.

Course fees are copied into `student_courses` at enrolment. Changing a course's fee later does not
retroactively change what an already-enrolled student owes. **Verified:** raising a course from
12,000 to 20,000 left an enrolled student's payable at 29,750 unchanged.

## 9. Idempotency lives in PostgreSQL, not Redis

`POST /students/{id}/payments` and `POST /payments/{id}/reversal` accept an `Idempotency-Key`
header. The key is stored on the payment row with a partial unique index
(`ux_payments_idempotency_key WHERE idempotency_key IS NOT NULL`), and a replayed key returns the
original payment instead of creating a second one.

Redis would be the fashionable place for this. It is the wrong place: the key must be committed in
the *same transaction* as the payment it protects. If the key lived in Redis, a crash between
"write key to Redis" and "commit payment to PostgreSQL" would either double-charge a student or
permanently block a legitimate retry. Correctness beats a saved round trip.

## 10. What Redis caches, and what it deliberately does not

Redis caches **reference data and reports**. It does not touch the money path.

| Cached | Key | Invalidated by | TTL |
|---|---|---|---|
| Branch list | `fee:branches` | creating a branch | 1 h |
| Programs with courses and fees | `fee:programs` | creating a program, changing a course fee | 1 h |
| Daily collection report | hash `fee:collection:{branchId}`, field = date | any payment or reversal at that branch | 2 min |
| Branch due report | hash `fee:dues:{branchId}`, field = filter | any payment, reversal or enrolment at that branch | 2 min |

**Never cached:** a student's ledger (`GET /students/{id}`), the student list, and every write path.
These are what a cashier looks at immediately before and after taking money. A stale due figure
there would mean taking the wrong amount, so they always read live from PostgreSQL.

**Reports are grouped one hash per branch.** The first implementation used one key per report and
invalidated with a prefix `SCAN`. That was measurably wrong: with invalidation on every payment it
cut write throughput from 143 to 112 payments/sec. Grouping each branch's reports into a single
Redis hash turns invalidation into one O(1) `DEL` of two keys and recovered most of that.

**Invalidation happens after the database transaction commits.** A reader can therefore briefly see
an old report, but can never see a report counting a payment that PostgreSQL rolled back.

**Redis is optional and failure is not fatal.** `AbortOnConnectFail = false` plus
`BacklogPolicy.FailFast` means a cache call fails immediately when Redis is down rather than
queueing until it times out; `RedisCacheStore` catches those failures, logs a warning and falls
through to PostgreSQL. Leaving `ConnectionStrings:Redis` empty swaps in a no-op cache. `GET /health`
reports `connected`, `unavailable` or `disabled`.

**Verified** by pointing the API at a dead Redis port: every endpoint including the payment path
kept working, and after the first request latency returned to normal.

### Measured effect

Same machine, same data, one API instance at a time — 1000 payments at 64 concurrent, then 500
reads of each endpoint at 64 concurrent.

| | Cache off | Cache on |
|---|---|---|
| Payments/sec | 140.0 | 130.2 |
| `GET /branches` | 2160 req/s, p50 29 ms | **7016 req/s, p50 8 ms** |
| `GET /programs` | 1270 req/s, p50 42 ms | **6552 req/s, p50 8 ms** |
| `GET /branches/{id}/dues` | 923 req/s, p50 60 ms | **2523 req/s, p50 25 ms** |
| `GET .../collections` (1000 payments) | 118 req/s, p50 536 ms | **273 req/s, p50 206 ms** |

Writes pay about 7% for the invalidation. Reads gain 2.3x to 5.2x. A fee counter does far more
looking up than taking in, so this is the right side of the trade. The collection report gains least
because at 1000 payments its cost is dominated by serialising the JSON, which the cache does not
avoid.

## 11. Three projects, and interfaces separate from implementations

`Database` holds entities, EF configurations and migrations; `Business` holds services, DTOs and
caching; `WebAPI` holds controllers and host wiring. `WebAPI` depends on `Business`, which depends
on `Database`.

There is no repository layer. `DbContext` already is one — wrapping it in per-entity repositories
that only forward to EF adds indirection without adding a seam, and makes the one place that
genuinely needs careful SQL (the payment transaction) harder to read.

Everything that touches the database goes through EF Core LINQ, including the two PL/pgSQL
functions, which are mapped with `HasDbFunction` so they are called from LINQ rather than as raw
SQL strings.

## 12. Errors are RFC 7807 problem documents

Services return a `ServiceResult` carrying one of `Validation`, `NotFound`, `Conflict` or
`Unprocessable`; `ApiControllerBase` maps those to 400, 404, 409 and 422. HTTP status codes are
chosen to mean something specific: 422 is "the request was understood but the amount exceeds the
due", which is different from 400 "the amount is not a number".

The frontend shows `detail` from the problem document, so the message the cashier sees is the one
the service wrote.

## 13. Frontend: React Context and `fetch`, no state library

Six screens, one piece of cross-screen state (the selected branch). Redux or React Query would be
more machinery than the problem has. The selected branch lives in a Context backed by
`localStorage`; everything else is local to its screen.

Double submission is blocked twice: the button disables while a request is in flight, and each
payment or reversal carries a fresh `Idempotency-Key`, so even a duplicate request that reaches the
server cannot produce a second payment.

An `ErrorBoundary` wraps the router, because a blank white page is the worst possible failure for
someone handling cash.

## 14. Configuration and secrets

`ConnectionStrings__DefaultConnection`, `ConnectionStrings__Redis` and `ASPNETCORE_URLS` override
`appsettings.json`; the frontend reads `VITE_API_BASE_URL`. Nothing needs editing in a file to point
the system at a different database, cache or API host.

`appsettings.json` deliberately contains **no password**. Local development uses .NET User Secrets,
which live outside the repository; deployment uses the environment variable. This repository is
public, so a working credential must never be committed to it.

## 15. Repository layout

The brief asks for `backend/` and `frontend/` folders. They are at `src/backend/` and
`src/frontend/` instead, keeping the two solutions together under one `src/` root. The separation
the brief asks for is preserved; only the nesting differs.

## Known limitations

- **No authentication.** Cashier and branch are supplied by the client. The brief does not ask for
  auth, and adding a half-built login would be worse than leaving the seam visible.
- **No automated test project.** Correctness is checked by the load test, which asserts the
  mandatory rules through the public API, and by manual verification recorded above. Unit tests
  around `CalculateDiscount` and the payment transaction would be the first thing to add.
- **The collection report is unpaginated.** At 1000 payments a day per branch this is fine; at
  100,000 it would need paging.
- **Branch codes stop at 999.**
