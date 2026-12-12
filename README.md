# Student Fee and Due Ledger

A backend (C#, .NET) and a React UI for taking student fees, issuing receipts, reversing mistakes and checking each branch's daily collection and dues.

## Requirements
- .NET 10 SDK
- Docker (for PostgreSQL and Redis)
- Node.js  v24.15.0. (for the frontend and the load test)

## Run

1. Start PostgreSQL and Redis:

       docker compose up -d

2. Start the backend at http://localhost:8080. The database tables are created automatically on startup.

       cd backend/src/Api
       dotnet run

3. Start the frontend at http://localhost:5173:

       cd frontend
       npm install
       npm run dev

4. Open http://localhost:5173.

Swagger for the API: http://localhost:8080/swagger

## Using the app

1. **Setup:** create a branch (for example name "Dhanmondi", code 1), then create a program with its courses and fees.
2. Choose the branch in the dropdown at the top. Payments, admissions and reports use it.
3. **Admission:** enter the student's details, pick the program and courses, and a discount percentage. The fee table, discount and payable amount appear after saving.
4. **Students:** search by name or mobile number, and open a student for the full account.
5. On a student's page, **take a payment** (the time is optional) and **reverse** a payment with a reason.
6. **Daily collection:** choose a date to see payments, reversals and the cash to count for the selected branch.
7. **Due report:** shows the total due for the students admitted at the selected branch, split by program.

## Configuration (environment variables)

| Variable | Default | Purpose |
|---|---|---|
| `ConnectionStrings__Postgres` | `Host=localhost;Port=15432;Database=feeledger;Username=fee;Password=fee` | PostgreSQL |
| `ConnectionStrings__Redis` | `localhost:6379,abortConnect=false` | Redis |
| `Cors__Origin` | `http://localhost:5173` | Frontend address the backend accepts |
| `VITE_API_URL` (frontend) | `http://localhost:8080` | Backend address. Copy `frontend/.env.example` to `frontend/.env` to change it. |

PostgreSQL is published on host port **15432**, not 5432, because some Windows computers reserve 5432.

## Tests

Needs PostgreSQL running (`docker compose up -d`). Each test class creates a temporary database and drops it afterwards.

    cd backend
    dotnet test

If PostgreSQL is not on port 15432, set `TEST_POSTGRES`, for example `Host=localhost;Port=5432;Username=me;Password=secret`.

What the tests cover:
- Discount rounding (87.5 becomes 88), receipt number format, Bangladesh day boundaries and time parsing.
- 40 payments at the same time for one student: never more than the due, and receipt numbers 1 to 10 with no gaps or repeats.
- Receipt numbers across several students, with many failing payments.
- The same request sent 10 times at once makes one payment.
- A payment reversed 10 times at once is reversed once, and its receipt number is never reused.
- Fee changes do not affect students already admitted.
- Collection report: a payment counts on its Bangladesh day, and a reversal counts on the day it was made, in the original payment's branch.
- Due report: due per program for the students of one branch, with reversed payments not counted as paid.
- The database refuses to edit or delete payments and reversals.

Last run on my machine (.NET 10):

    Test summary: total: 42, failed: 0, succeeded: 42, skipped: 0, duration: 5.4s

## Project structure

    backend/src/Domain          business rules: discount, due, receipt number, Bangladesh time
    backend/src/Application     use cases, validation and interfaces
    backend/src/Infrastructure  PostgreSQL (Dapper), Redis, schema.sql
    backend/src/Api             controllers, error handling, startup
    backend/tests/Api.Tests     automated tests
    frontend/                   React UI (Vite)
    loadtest/                   load test script

See `DECISIONS.md` for the choices made and why, and `AI_USAGE.md` for how AI was used.

## API

| Method and path | Purpose |
|---|---|
| `POST /branches`, `GET /branches` | Create and list branches |
| `POST /programs`, `GET /programs` | Create programs with courses, list them with current fees |
| `PATCH /courses/{courseId}` | Change a course fee |
| `POST /students` | Admission |
| `GET /students?search=` | Student list with due, searchable by name or mobile |
| `GET /students/{studentId}` | Full account of one student |
| `POST /students/{studentId}/payments` | Take a payment |
| `POST /payments/{paymentId}/reversal` | Reverse a payment |
| `GET /branches/{branchId}/collections?date=YYYY-MM-DD` | Daily collection report |
| `GET /branches/{branchId}/due-report` | Bonus: total due of the students admitted at a branch, split by program |

Errors are returned as `{ "error": "readable message" }` with status 400 (invalid input), 404 (not found), 409 (conflict, such as a repeat reversal) or 422 (amount above the due).

## Load test

    node loadtest/loadtest.mjs

Needs Node 18 or newer and the backend running. It creates its own branch, programs and students, then runs four scenarios and checks the results after each:

1. 40 students each receive 15 payments of 100 at the same time (each owes 1000, so 10 should be accepted).
2. 200 requests at once for one student who owes 10000 (exactly 100 should be accepted).
3. The same payment request sent 50 times at once (exactly one payment should be created).
4. 30 payments each reversed 3 times at once (exactly one reversal each, the other two get 409).

It also checks that no student paid more than the due, that account totals match their payment lists, and that the branch's receipt numbers run 1 to N with no gaps or repeats. It exits with an error if any check fails. Settings can be changed with the environment variables `API_URL`, `STUDENTS`, `PAYMENTS_PER_STUDENT`, `CONCURRENCY` and `HOT_REQUESTS`.

Result on my machine: AMD Ryzen 7 4800H, 16 threads, 15 GB RAM, Windows, Node v24.15.0, concurrency 50, with the backend and PostgreSQL on the same computer.

| Scenario | Requests | Seconds | Req/s | p50 ms | p95 ms | p99 ms | Max ms | Statuses |
|---|---|---|---|---|---|---|---|---|
| 1. Many students paying at once | 600 | 2.41 | 249 | 128 | 619 | 968 | 1261 | 201:400 422:200 |
| 2. One student, many cashiers at once | 200 | 1.08 | 184 | 249 | 402 | 419 | 425 | 201:100 422:100 |
| 3. Same request sent 50 times (double click) | 50 | 0.27 | 186 | 165 | 258 | 266 | 266 | 200:49 201:1 |
| 4. Each of 30 payments reversed 3 times at once | 90 | 0.22 | 417 | 88 | 173 | 185 | 185 | 201:30 409:60 |

All 13 correctness checks passed: no student paid more than the due, the branch's 501 receipt numbers ran from 1 to 501 with no gaps or repeats, the same request sent 50 times made one payment, and each payment was reversed exactly once.

Speed is modest, at roughly 200 to 250 payments per second. This is expected from the design: every payment for the same student waits for that student's row lock, and every payment in the same branch briefly waits for the branch's receipt counter, which is what keeps receipt numbers gap-free. The slowest scenario (1) also includes the first requests after startup, which are slower while connections open. If more speed were needed, I would first measure where the time goes, then consider a pre-allocated block of receipt numbers per cashier counter, which would need a separate audit trail to keep the no-gaps guarantee.