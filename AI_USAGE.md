# AI Usage

The brief permits AI tools and asks that their use be documented. This is that record.

## What was used

**Claude (Claude Code)** — used throughout, for writing most of the implementation code,
the PL/pgSQL migrations, the React frontend, the load test, and the first drafts of this file and
`DECISIONS.md`.

No other AI tool was used.

## How it was used

Roughly, the division of labour was:

**I decided:** the data model, that money invariants belong in the database rather than only in C#,
that receipt numbers needed a counter row rather than a sequence, that idempotency keys had to be in
PostgreSQL rather than Redis, what Redis should and should not cache, the project structure, and
what was in and out of scope. The migrations were generated and applied by me from the EF CLI.

**Claude wrote:** entity and configuration classes, service implementations, controllers, the
PL/pgSQL function and trigger bodies, the React components and API client, the load-test harness,
and documentation drafts.

**Everything was verified by running it**, not by reading it and assuming. That mattered — see
below.

## Where AI was wrong, and how it was caught

These are the substantive ones. All were found by running the system, not by code review.

**1. Duplicate receipt-sequence row (500 on every branch creation).**
`BranchService` created the `branch_receipt_sequences` row in C#, and the
`trg_branches_after_insert` trigger added later created it too. Creating any branch failed with
`23505 duplicate key`. The C# line was removed; the trigger is the single owner.

**2. `now()` vs `clock_timestamp()` — every reversal rejected.**
The reversal trigger guarded against future-dated reversals with `reversed_at > now()`. PostgreSQL's
`now()` is the *transaction start* time, and the application computes `ReversedAt = DateTime.UtcNow`
after opening the transaction, so every legitimate reversal looked like it was in the future and was
rejected. Only a live reversal attempt surfaced this. Fixed with `clock_timestamp()` in migration
`LedgerClockFix`.

**3. Cache invalidation that halved write throughput.**
The first Redis implementation stored one key per report and invalidated with a prefix `SCAN`. Since
every payment invalidates reports, this put a keyspace scan on the money path and dropped throughput
from 143 to 112 payments/sec. Measuring before and after is what exposed it; the fix was to group
each branch's reports into a single Redis hash so invalidation is an O(1) `DEL`.

**4. Scope creep.** Left unchecked, the assistant added things the brief never asked for — PostgreSQL
exception-code handling, raw SQL where LINQ was fine, and comments on nearly every line. These were
stripped. The rule applied was: if the brief does not ask for it and it does not make something
correct, it does not go in.

**5. A benchmark that measured the wrong thing.** Two early attempts at measuring read performance
were discarded because they measured the harness instead of the API — PowerShell's parallel runspace
overhead in one case, and Windows `curl` process startup (~40 ms each) in the other. Both produced
plausible-looking numbers that were meaningless. The figures in `DECISIONS.md` come from an
in-process C# harness in the `LoadTest` project.

## What this means for reviewing this code

The parts worth your scepticism are the parts where AI is strongest at producing plausible output:
the payment transaction, the receipt-number function, and the cache invalidation. Each of those is
backed by an assertion in the load test that runs against the live API, so the claims in
`DECISIONS.md` are reproducible rather than asserted:

```bash
cd src/backend
dotnet run --project LoadTest -- --students 20 --concurrency 64 --payments 1000
```

It exits non-zero if any invariant fails.

## Honest assessment

AI made this considerably faster to build, particularly for mechanical work — EF configurations,
DTOs, React forms, PL/pgSQL boilerplate. It was unreliable in exactly the places that mattered most:
transaction boundaries, PostgreSQL's time semantics, and the performance consequences of its own
caching design. None of those three bugs would have been caught by reading the code; all three were
caught by running it against a real database under concurrency.

The design decisions in `DECISIONS.md` are mine. The typing was largely not.
