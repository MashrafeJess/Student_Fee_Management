# AI Usage

## Which tool, and where

**Claude (Claude Code)** — the only AI tool used.

| Part | Role |
|---|---|
| Entities, EF configurations, DTOs, controllers | Written by Claude |
| PL/pgSQL functions and triggers | Written by Claude, reviewed and corrected by me |
| Service layer, payment transaction | Written by Claude to my design |
| React frontend | Written by Claude |
| Load test | Written by Claude |
| Data model, money invariants, receipt scheme, caching policy, project structure | **Mine** |
| Migrations | Generated and applied by me |

## Where AI was wrong, and how I caught it

All three were found by **running** the system. None would have shown up in code review.

**1. Duplicate receipt-sequence row — every branch creation returned 500.**
`BranchService` inserted the `branch_receipt_sequences` row in C#, and the
`trg_branches_after_insert` trigger added later inserted it too. Caught on the first `POST /branches`
after the trigger migration: `23505 duplicate key`. Removed the C# insert; the trigger owns it.

**2. `now()` vs `clock_timestamp()` — every reversal rejected.**
The reversal trigger guarded against future dates with `reversed_at > now()`. PostgreSQL's `now()`
returns the **transaction start** time, and the application sets `ReversedAt = DateTime.UtcNow`
*after* opening the transaction, so every legitimate reversal looked like it was in the future.
Caught by attempting a real reversal and getting a 500. Fixed with `clock_timestamp()` in migration
`LedgerClockFix`.

**3. Cache invalidation that cut write throughput by 22%.**
The first Redis design stored one key per report and invalidated with a prefix `SCAN`. Since every
payment invalidates reports, that put a keyspace scan on the money path. Caught by measuring before
and after: 143 → 112 payments/sec. Fixed by grouping each branch's reports into one Redis hash, so
invalidation is a single O(1) `DEL`.

**Also corrected:** Claude kept adding things the spec never asked for — PostgreSQL error-code
handling, raw SQL where LINQ worked, a comment on nearly every line. All stripped. And two attempts
at a read benchmark measured the harness rather than the API (PowerShell runspace overhead, then
Windows `curl` process startup at ~40 ms each); both produced plausible but meaningless numbers and
were thrown away. The figures in `DECISIONS.md` come from an in-process C# harness.

## What this means for review

The riskiest code is where AI is most fluent: the payment transaction, the receipt function, and
cache invalidation. Each is backed by an assertion in the load test that runs against the live API,
so the claims in `DECISIONS.md` are reproducible rather than asserted:

```bash
cd src/backend
dotnet run --project LoadTest -- --students 20 --concurrency 64 --payments 1000
```

It exits non-zero if any invariant fails.

AI made the mechanical work much faster. It was unreliable at transaction boundaries, PostgreSQL's
time semantics, and the cost of its own caching design — all three caught only by running the thing
against a real database under concurrency.
