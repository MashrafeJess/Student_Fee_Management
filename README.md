# Student Fee & Due Ledger

Fee and due ledger for an IT training institute: branches, programs with courses, student enrolment
with a percentage discount, counter payments with gapless receipt numbers, reversals, and daily
collection reports. Everything is doable from the web UI.

- **Frontend** — React 18, TypeScript, Vite
- **Backend** — .NET 10, ASP.NET Core, EF Core
- **Database** — PostgreSQL 14+
- **Cache** — Redis 3+ (optional at runtime)
- **Runs on** — `http://localhost:8080`

## Layout

```
src/
  backend/     .NET solution (Database, Business, WebAPI, LoadTest)
  frontend/    React 18 + TypeScript app (Vite)
```

## Prerequisites

- .NET SDK 10
- PostgreSQL 14 or newer, running and reachable
- Redis, running and reachable (optional — the API runs without it)
- `dotnet-ef` tool: `dotnet tool install --global dotnet-ef`
- Node.js 20 or newer (for the frontend)

## Running

```bash
cd src/backend

# 1. point at your database - required, appsettings.json carries no password
export ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=student_fee;Username=postgres;Password=yourpassword"

# optional - defaults to localhost:6379; leave blank to run without caching
export ConnectionStrings__Redis="localhost:6379"

# 2. create the schema (creates the database if it does not exist)
dotnet ef database update --project Database --startup-project WebAPI

# 3. run the API
dotnet run --project WebAPI --launch-profile http
```

To run the tests, see [Running the tests](#running-the-tests) below.

The API is then on `http://localhost:8080`. `GET /health` answers
`{"status":"ok","cache":"connected"}` — `cache` reads `unavailable` if Redis is configured but
unreachable, and `disabled` if no Redis connection string is set. The API works in all three cases.

On Windows PowerShell use `$env:ConnectionStrings__DefaultConnection = "..."` instead of `export`.

### Trying the API by hand

With the API running in Development, Swagger UI is at **`http://localhost:8080/swagger`** — every
endpoint, its request body and its responses, with "Try it out" to send real requests. The raw
OpenAPI 3.1 document is at `http://localhost:8080/openapi/v1.json`.

Both are Development-only and are not served in Production.

### Frontend

In a second terminal:

```bash
cd src/frontend
npm install
cp .env.example .env      # optional - only if the API is not on localhost:8080
npm run dev
```

Open `http://localhost:5173`. Pick a branch from the dropdown at the top of the page; every
payment is taken in that branch's name, and the choice is remembered between visits.

If the database is empty, start on **Setup**: create a branch, then a program with its courses.

## Configuration

| Setting | Environment variable | Default |
|---|---|---|
| PostgreSQL connection | `ConnectionStrings__DefaultConnection` | `Host=localhost;Port=5432;Database=student_fee;Username=postgres` (no password — set one, see below) |
| Redis connection | `ConnectionStrings__Redis` | `localhost:6379` (blank disables caching) |
| Listen URL | `ASPNETCORE_URLS` | `http://localhost:8080` |
| Backend URL used by the frontend | `VITE_API_BASE_URL` | `http://localhost:8080` |

Environment variables override `appsettings.json`, so the database, cache and API host can all be
moved without editing a file.

### Database password

`appsettings.json` contains no password, because this repository is public. Supply one either way:

```bash
# per shell, or in your deployment environment
export ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=student_fee;Username=postgres;Password=yourpassword"
```

```bash
# or store it on your machine, outside the repository, for local development
cd src/backend
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=student_fee;Username=postgres;Password=yourpassword" --project WebAPI
```

### Caching

Redis caches the branch list, the programs-and-courses list, the daily collection report and the
branch due report. It never caches a student's ledger or any write path, and every cached report is
dropped the moment a payment, reversal or enrolment touches that branch. If Redis is down or
unconfigured the API serves everything from PostgreSQL instead — `GET /health` reports `connected`,
`unavailable` or `disabled`. `DECISIONS.md` has the full reasoning and measured figures.

## Screens

| Screen | What it does |
|---|---|
| Setup | Create branches, create programs with courses, change a course fee |
| Enrol | Name, mobile, program, one or more courses, discount %. Shows course-wise fee, discount and payable before and after saving |
| Students | All students with program, payable, paid and due. Search by name or mobile |
| Student details | Course-wise fee, discount, payable, paid, due; every payment and reversal; a "take money" form and a "Reverse" button per payment |
| Daily collection | Collection report for a branch and a date |
| Branch dues | *(bonus)* Total due at a branch, split by program |

Everything can be done from the UI — no Postman or database access is needed.

All dates and times are shown in Bangladesh time (Asia/Dhaka) whatever timezone the cashier's
computer is set to, and the "received at" field is read as Bangladesh time too. Taking money or
reversing twice in quick succession cannot produce two records: the button is disabled while the
request is in flight, and each action carries an `Idempotency-Key` the server de-duplicates on.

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

Swagger UI at `/swagger` documents all of these and can call them directly.

`POST /students/{id}/payments` and `POST /payments/{id}/reversal` accept an optional
`Idempotency-Key` header, so a double-clicked button cannot produce two payments.

Error responses are RFC 7807 problem documents: `400` invalid input, `404` unknown id,
`409` already reversed / duplicate, `422` more than the due.

## Running the tests

There is one test suite: a load test that also asserts correctness. It lives in
`src/backend/LoadTest/`, needs no extra tooling and no database credentials, and drives everything
through the public API. Start the API first, then:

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
| `--reads` | `500` | Reads of each report endpoint after the write phase (`0` skips) |

It measures write throughput, re-reads the data through the API and asserts the rules the brief
calls mandatory, then measures read throughput. A fast ledger that loses money is worthless, so the
run exits non-zero if any check fails.

### Results

Measured on a developer laptop (Windows 11, PostgreSQL 18 and Redis local, API and database on the
same machine, Debug build of the API). Latency is end to end.

Caching on and off were measured back to back on the same machine with one API instance running at
a time, so the two columns are comparable to each other — not to numbers from any other run.

**Writes — 1000 payments across 20 students, 64 concurrent**

| | Cache off | Cache on |
|---|---|---|
| Throughput | 140.0 payments/sec | 130.2 payments/sec |
| Latency p50 | 298 ms | 338 ms |
| Latency p99 | 2453 ms | 2727 ms |
| 201 Created | 1000 | 1000 |
| Failed | 0 | 0 |

Writes pay about 7% for cache invalidation, because every payment drops its branch's cached reports.

**Reads — 500 requests per endpoint, 64 concurrent, against the branch just loaded with 1000 payments**

| Endpoint | Cache off | Cache on |
|---|---|---|
| `GET /branches` | 2160 req/s, p50 29 ms | **7016 req/s, p50 8 ms** |
| `GET /programs` | 1270 req/s, p50 42 ms | **6552 req/s, p50 8 ms** |
| `GET /branches/{id}/dues` | 923 req/s, p50 60 ms | **2523 req/s, p50 25 ms** |
| `GET /branches/{id}/collections` | 118 req/s, p50 536 ms | **273 req/s, p50 206 ms** |

The collection report gains least because at 1000 payments its cost is dominated by serialising the
JSON, which caching does not avoid.

**Correctness under load** — asserted on every run, through the API only:

```
[PASS] receipt numbers unique                 1000 issued, 1000 distinct
[PASS] receipt series gapless                 0000001..0001000, 1000 issued
[PASS] every receipt is 10 digits             1000 checked
[PASS] collection total matches accepted payments reported 100000, expected 100000
[PASS] no student overpaid                    0 of 20 over their payable
[PASS] paid total matches ledger              0 of 20 disagree
```

**Due ceiling under contention.** 1000 payments of 1000 taka fired at a single student whose payable
is 500000, at 64 concurrent — exactly half the money can legally be taken:

```
201 Created     : 500
422 Over due    : 500
Other/failed    : 0

[PASS] receipt series gapless                 0000001..0000500, 500 issued
[PASS] no student overpaid                    0 of 1
[PASS] paid total matches ledger              0 of 1 disagree
```

Exactly 500 accepted and exactly 500 refused — not 499, not 501. The gapless check matters most
here: the 500 rejected payments consumed **no** receipt numbers, because a number is allocated
inside the payment transaction and handed back when that transaction rolls back.

**Where the bottleneck actually is.** Concentrating all 1000 payments on a single student is
*faster* than spreading them over twenty:

| 1000 payments, 64 concurrent, all accepted | Throughput | p50 | p99 |
|---|---|---|---|
| Spread over 20 students | 130.2/sec | 338 ms | 2727 ms |
| All on 1 student | 205.6/sec | 300 ms | 506 ms |

That rules out the per-student advisory lock as the limit — if it were, the single-student run would
be the slower one. Both runs draw from the same per-branch receipt counter, and that shared counter
is the real serialisation point; spreading across students only adds row and page contention in
PostgreSQL without relieving it. A gapless, strictly ordered series cannot be produced concurrently,
which is the trade-off the receipt rule demands.

## Further reading

- `DECISIONS.md` — why the system is built this way, and the trade-offs taken
- `AI_USAGE.md` — how AI tools were used, and what they got wrong
