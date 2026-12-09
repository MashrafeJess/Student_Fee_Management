# Student Fee & Due Ledger

Backend for an IT training institute: branches, programs with courses, student enrolment with
a percentage discount, counter payments with gapless receipt numbers, reversals, and daily
collection reports.

- **Backend** — .NET 10, ASP.NET Core, EF Core
- **Database** — PostgreSQL 14+
- **Runs on** — `http://localhost:8080`

## Layout

```
src/
  backend/     .NET solution (Database, Business, WebAPI, LoadTest)
  frontend/    React app
```

## Prerequisites

- .NET SDK 10
- PostgreSQL 14 or newer, running and reachable
- `dotnet-ef` tool: `dotnet tool install --global dotnet-ef`

## Running

```bash
cd src/backend

# 1. point at your database (optional - see Configuration below)
export ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=student_fee;Username=postgres;Password=yourpassword"

# 2. create the schema (creates the database if it does not exist)
dotnet ef database update --project Database --startup-project WebAPI

# 3. run the API
dotnet run --project WebAPI --launch-profile http
```

The API is then on `http://localhost:8080`. `GET /health` answers `{"status":"ok"}`.

On Windows PowerShell use `$env:ConnectionStrings__DefaultConnection = "..."` instead of `export`.

## Configuration

| Setting | Environment variable | Default |
|---|---|---|
| PostgreSQL connection | `ConnectionStrings__DefaultConnection` | `Host=localhost;Port=5432;Database=student_fee;Username=postgres;Password=1234` |
| Listen URL | `ASPNETCORE_URLS` | `http://localhost:8080` |

Environment variables override `appsettings.json`, so the database can be moved without editing
any file.

## API

| Method | Path | Purpose |
|---|---|---|
| `POST` | `/branches` | Create a branch |
| `GET` | `/branches` | All branches |
| `POST` | `/programs` | Create a program with its courses |
| `GET` | `/programs` | All programs with courses and current fees |
| `PATCH` | `/courses/{courseId}` | Change a course fee |
| `POST` | `/students` | Enrol a student |
| `GET` | `/students?search=&branchId=` | All students with their due |
| `GET` | `/students/{studentId}` | Full ledger for one student |
| `POST` | `/students/{studentId}/payments` | Take money |
| `POST` | `/payments/{paymentId}/reversal` | Reverse a payment |
| `GET` | `/branches/{branchId}/collections?date=YYYY-MM-DD` | Daily collection report |
| `GET` | `/branches/{branchId}/dues?onlyWithDue=` | **(bonus)** Branch due total, split by program |

`POST /students/{id}/payments` and `POST /payments/{id}/reversal` accept an optional
`Idempotency-Key` header, so a double-clicked button cannot produce two payments.

Error responses are RFC 7807 problem documents: `400` invalid input, `404` unknown id,
`409` already reversed / duplicate, `422` more than the due.

## Load test

A self-contained load test lives in `src/backend/LoadTest/`. It needs no extra tooling and no database
credentials — everything goes through the public API.

```bash
cd src/backend
dotnet run --project LoadTest -- --students 20 --concurrency 64 --payments 1000 --amount 100
```

| Option | Default | Meaning |
|---|---|---|
| `--url` | `http://localhost:8080` | API base URL (or `API_BASE_URL`) |
| `--students` | `20` | How many student ledgers to spread load across |
| `--concurrency` | `64` | Requests in flight at once |
| `--payments` | `1000` | Total payment requests |
| `--amount` | `100` | Taka per payment |

It measures throughput and latency, then re-reads the data through the API and asserts the
rules the brief calls mandatory. A fast ledger that loses money is worthless, so the run exits
non-zero if any check fails.

### Results

Measured on a developer laptop (Windows 11, PostgreSQL 18 local, API and database on the same
machine, Debug build). Latency therefore includes everything end to end.

**Spread across 20 students — 1000 payments, 64 concurrent**

```
Duration        : 4.17 s
Throughput      : 239.9 payments/sec
201 Created     : 1000
422 Over due    : 0
Other/failed    : 0
Latency p50     : 149 ms
Latency p95     : 942 ms
Latency p99     : 1622 ms

[PASS] receipt numbers unique                 1000 issued, 1000 distinct
[PASS] receipt series gapless                 0000001..0001000, 1000 issued
[PASS] every receipt is 10 digits             1000 checked
[PASS] collection total matches accepted payments
[PASS] no student overpaid                    0 of 20
[PASS] paid total matches ledger              0 of 20 disagree
```

**All on one student — 500 payments, 64 concurrent.** The worst case: every request contends
for the same ledger lock.

```
Duration        : 2.12 s
Throughput      : 235.6 payments/sec
201 Created     : 500
Latency p50     : 260 ms
Latency p99     : 318 ms

[PASS] receipt series gapless                 0000001..0000500, 500 issued
[PASS] no student overpaid                    0 of 1
```

Throughput barely moves between the two, because the bottleneck is the per-branch receipt
counter rather than the per-student lock — a gapless, strictly ordered series cannot be
produced concurrently, which is the trade-off the receipt rule demands.

**Due ceiling under contention — 1000 payments of 1000 taka at one student with 500000 payable.**
Exactly half the money can legally be taken.

```
Duration        : 2.46 s
Throughput      : 406.7 payments/sec
201 Created     : 500
422 Over due    : 500
Other/failed    : 0
Latency p99     : 425 ms

[PASS] receipt series gapless                 0000001..0000500, 500 issued
[PASS] no student overpaid                    0 of 1
[PASS] paid total matches ledger              0 of 1 disagree
```

Exactly 500 accepted and exactly 500 refused — not 499, not 501 — with 64 cashiers racing on
one student. The gapless check matters most here: the 500 rejected payments consumed **no**
receipt numbers, because the number is allocated inside the payment transaction and handed
back when that transaction rolls back.
