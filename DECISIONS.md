# Decisions

Three things, in order: what I assumed where the spec is silent and why, what trade-offs I took,
and what I would change before this went to production.

---

# 1. Assumptions where the spec is silent

## 1.1 Receipt numbers are 3 branch digits + 7 serial digits

The spec says a receipt number must be 10 digits and must make the issuing branch recognisable. It
does not say how to split them. I chose `BBBNNNNNNN` — `0070000027` is branch 007, receipt 27.

Three digits allow 999 branches, seven allow 9,999,999 receipts per branch. Both ceilings raise an
explicit error rather than wrapping or silently widening the number.

## 1.2 "No gaps" means no gaps *per branch*, not globally

A single global series would mean every branch in the country contending for one counter. Per-branch
also follows from 1.1: the branch prefix is part of the number, so each branch necessarily has its
own series. Each branch's receipts run `0000001, 0000002, …` with nothing skipped.

## 1.3 Discount rounds half-up to whole taka, on the total

The spec gives a discount percentage but no rounding rule, and percentages produce fractions: 50%
of 175 is 87.5.

I round **half-up** — 87.5 becomes 88 — so the discount never shrinks because of rounding, which is
the easier direction to defend at a counter. .NET's default is banker's rounding, which would give
88 here but 86 for 172.5; inconsistent in a way a student would notice.

The discount applies to the **sum** of the courses, not to each course separately. Rounding once
avoids accumulating per-course rounding error.

## 1.4 Fees are frozen at enrolment

The spec does not say what happens to an enrolled student when a course fee later changes. I assumed
**nothing** — the fee is copied into `student_courses` at enrolment, so changing a course's price
affects only future enrolments.

A student who agreed to pay 29,750 does not owe more because the institute raised a price afterwards.
Verified: raising a course 12,000 → 20,000 left an enrolled student's payable unchanged.

## 1.5 A reversal increases the due

The spec does not state the direction. A reversal gives money back, so it was never really paid: the
student's `total_paid` drops and their due goes **up** by that amount.

## 1.6 Reversals are full-amount, once per payment

No partial reversals — `ReversePaymentRequest` carries a reason, not an amount. A payment is either
reversed whole or not at all, and only once (`ux_payment_reversals_payment`). Partial refunds are a
different business operation and inventing one the spec never asked for would add a second way for
the paid total to drift.

## 1.7 A payment counts on its own Bangladesh day; a reversal on the day it is made

For the daily collection report. A payment taken on the 8th stays in the 8th's report even if it is
reversed on the 10th; the reversal appears in the 10th's report. This keeps each day's cash figure
matching what the branch actually handled that day, instead of silently rewriting a closed day.

Bangladesh day, not UTC day, because the report is read in Dhaka.

## 1.8 Money is whole taka

Stored as `long`, not `decimal`. Fees, payments and dues are integers; no paisa anywhere. Integer
arithmetic cannot drift, and course fees in this domain are round numbers. Only the discount
*percentage* is `decimal`, so 12.5% is expressible.

## 1.9 Overpayment is rejected, not banked

An amount above the remaining due returns 422 with the exact amount that can be taken. The
alternative — accepting it as credit — invents an advance-balance concept the spec does not have.

## 1.10 No authentication; cashier is a free-text name

The spec never mentions users, login or roles, so there are none. `cashierName` and `reversedBy` are
strings the client supplies, recorded for the audit trail but not verified. A half-built login would
be worse than an honestly absent one. See 3.1.

## 1.11 A student belongs to one branch and one program

`Student` carries a single `BranchId` and `ProgramId`, with courses drawn from that program. Someone
enrolling in a second program is a second student record.

## 1.12 Mobile numbers are indexed but not unique

Indexed for search, not constrained. Siblings sharing a guardian's number is ordinary, and a
uniqueness error at the counter would be an obstacle, not a safeguard.

## 1.13 Deviation: the two folders sit under `src/`

The spec asks for `backend/` and `frontend/` folders. They are at `src/backend/` and
`src/frontend/`, keeping both solutions under one root. The separation the spec asks for is intact;
only the nesting differs. Flagging it rather than hoping it passes unnoticed.

---

# 2. Trade-offs

## 2.1 Money rules live in the database as well as the application

Every mandatory rule is a constraint or trigger in PostgreSQL *and* a check in C#:

| Rule | Enforced by |
|---|---|
| Never paid beyond payable | `ck_students_not_overpaid` |
| `total_payable = total_fee - discount_amount` | `ck_students_payable_consistent` |
| Discount within 0–100 | `ck_students_discount_range` |
| Receipt is exactly 10 digits | `ck_payments_receipt_format` |
| One reversal per payment | `ux_payment_reversals_payment` |
| Payments and reversals never edited or deleted | `fee_payments_immutable`, `fee_payment_reversals_immutable` |

**Cost:** the same rule is written twice and must be kept in step.
**Why anyway:** the application will not be the only thing that ever touches this data — a
migration, an admin with `psql`, a future second service. Correctness that lives only in one
service's code is one careless `UPDATE` away from gone. The C# checks exist to produce a friendly
message; the database checks exist to be true regardless.

Verified: direct `UPDATE payments SET amount = …` and `DELETE FROM payments` in `psql` are both
rejected, as is `UPDATE students SET total_paid = total_payable + 1`.

## 2.2 Gapless receipts cost concurrency

A PostgreSQL `SEQUENCE` is deliberately non-transactional, so a rolled-back payment would burn its
number forever. Instead each branch has a counter row bumped by `UPDATE … RETURNING` inside the
payment transaction, so a rollback returns the number.

**Cost:** that row serialises payments within a branch.
**Why anyway:** this is not an implementation limit but what "gapless and strictly ordered" means.
Any correct implementation has the same bottleneck.

The load test locates it rather than assuming it. 1000 payments on **one** student run at 205.6/sec;
the same 1000 spread over **twenty** run at 130.2/sec. If the per-student lock were the limit, the
single-student run would be slower — it is faster. Both draw on the same per-branch counter, which
is the real serialisation point.

Verified: 1000 concurrent payments against a student who could accept only 500 produced exactly 500
receipts, `0000001..0000500`, and the 500 rejected payments consumed no numbers.

## 2.3 The ledger is append-only, so it only grows

A reversal inserts a row and flips a flag; it never edits or deletes the payment.

**Cost:** tables grow forever, and every report must remember to exclude reversed payments.
**Why anyway:** an audit trail that can be edited is not an audit trail.

## 2.4 Redis caches reports, which means reports can be slightly stale

| Cached | Key | Dropped when | TTL |
|---|---|---|---|
| Branch list | `fee:branches` | a branch is created | 1 h |
| Programs with courses and fees | `fee:programs` | a program is created, a fee changes | 1 h |
| Daily collection report | hash `fee:collection:{branchId}`, field = date | any payment or reversal at that branch | 2 min |
| Branch due report | hash `fee:dues:{branchId}`, field = filter | any payment, reversal or enrolment at that branch | 2 min |

**Never cached:** a student's ledger, the student list, and every write path. These are what a
cashier reads immediately before taking money, and a stale due there means taking the wrong amount.

**Cost:** a report can lag by up to its TTL in the window between a write elsewhere and invalidation.
**Why anyway:** reports are read far more often than money is taken, and invalidation is immediate
for the branch that was written to. Invalidation also runs **after** the database transaction
commits, so a reader may see an old report but never one counting a payment that rolled back.

Measured, same machine, one instance at a time:

| | Cache off | Cache on |
|---|---|---|
| Payments/sec | 140.0 | 130.2 |
| `GET /branches` | 2160 req/s, p50 29 ms | **7016 req/s, p50 8 ms** |
| `GET /programs` | 1270 req/s, p50 42 ms | **6552 req/s, p50 8 ms** |
| `GET /branches/{id}/dues` | 923 req/s, p50 60 ms | **2523 req/s, p50 25 ms** |
| `GET .../collections` (1000 payments) | 118 req/s, p50 536 ms | **273 req/s, p50 206 ms** |

Writes pay ~7%; reads gain 2.3x–5.2x.

Redis is optional: `AbortOnConnectFail = false` with `BacklogPolicy.FailFast` means a cache call
fails immediately when Redis is down rather than queueing until timeout, and the store falls through
to PostgreSQL. Verified by pointing the API at a dead port — every endpoint including payments kept
working.

## 2.5 Idempotency keys in PostgreSQL, not Redis

The key is written in the **same transaction** as the payment it protects. In Redis, a crash between
writing the key and committing the payment would either double-charge a student or permanently block
a legitimate retry.

**Cost:** a round trip to PostgreSQL instead of Redis.
**Why anyway:** this is the one place a cache absolutely cannot be the source of truth.

## 2.6 No repository layer

`DbContext` is already one. Per-entity repositories that forward to EF add indirection without a
seam and make the one place needing careful SQL — the payment transaction — harder to read.

**Cost:** services depend on EF directly, so swapping ORM would touch them.
**Why anyway:** that swap is not going to happen, and pretending otherwise costs clarity now.

## 2.7 No unit test project

**Cost:** no fast feedback loop, and refactoring is riskier.
**Why anyway:** with limited time I put the effort into a load test that asserts the mandatory rules
against a live database under 64-way concurrency. The three real bugs in this project were all
concurrency- and PostgreSQL-semantics bugs that unit tests with a mocked context would have missed
entirely. See 3.6 — this is the first thing I would add, not something I think is unnecessary.

---

# 3. What I would change for production

## 3.1 Authentication, authorisation and a real audit trail

Today `cashierName` is whatever the client sends. In production every request would carry an
authenticated identity, payments and reversals would record the authenticated user rather than a
free-text string, and reversal would need a supervisor role — it is the one operation that moves
money backwards.

## 3.2 Secrets from a secret manager

`appsettings.json` carries no password; local development uses .NET User Secrets and deployment uses
environment variables. In production this would be a managed secret store with rotation, not an
environment variable visible in a process listing.

## 3.3 A current Redis, and a cache that handles stampedes

Development uses the Windows Redis build, which is version 3.0.504 and long unmaintained — fine for
`GET`/`SET`/`HSET`/`DEL`, not fine for production. I would run a current managed Redis.

I would also add single-flight on cache misses. Today, if a hot report expires while under load,
every concurrent request rebuilds it from PostgreSQL at once.

## 3.4 Pagination and retention

`GET /students` and the daily collection report return everything. At 1000 payments a day per branch
this is fine; at 100,000 it is not. Both need paging, and the ledger needs an archival policy since
it only grows.

## 3.5 Observability

There is no tracing, no metrics and no structured correlation between a request and the SQL it ran.
I would add OpenTelemetry, and alert on the things that actually matter here: 422 rate, reversal
rate, cache hit ratio, and receipt-sequence advance per branch.

## 3.6 Tests

A unit test project around `CalculateDiscount` and the enrolment maths, integration tests against a
throwaway PostgreSQL (Testcontainers) covering the payment transaction and reversal, and the
existing load test wired into CI as a gate rather than something run by hand.

## 3.7 Migrations as a deploy step

Migrations are applied by hand with `dotnet ef database update`. In production they would run as a
controlled, reviewed deploy step with a rollback plan.

## 3.8 Operational hardening

HTTPS and HSTS; CORS restricted to known origins instead of `AllowAnyOrigin`; rate limiting on the
payment endpoint; a tuned Npgsql pool sized against the database's `max_connections`; health checks
split into liveness and readiness so Redis being down does not take an instance out of rotation.

## 3.9 Headroom in the receipt format

999 branches and 9,999,999 receipts per branch are generous but finite. Before either became
plausible I would widen the format deliberately, with a migration, rather than discover the ceiling
when a branch hits it.
