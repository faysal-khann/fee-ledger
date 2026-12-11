# Student Fee and Due Ledger

A backend (C#, .NET) and a React UI for taking student fees, issuing receipts, reversing mistakes and checking each branch's daily collection.

## Requirements
- .NET 10 SDK
- Docker (for PostgreSQL and Redis)
- Node.js 20 or newer (for the frontend)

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

4. Open http://localhost:5173. Start in **Setup**: create a branch and a program with courses. Then use Admission, Students and Daily collection.

Swagger for the API: http://localhost:8080/swagger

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
- The database refuses to edit or delete payments and reversals.

## Project structure

    backend/src/Domain          business rules: discount, due, receipt number, Bangladesh time
    backend/src/Application     use cases, validation and interfaces
    backend/src/Infrastructure  PostgreSQL (Dapper), Redis, schema.sql
    backend/src/Api             controllers, error handling, startup
    backend/tests/Api.Tests     automated tests
    frontend/                   React UI (Vite)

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

Errors are returned as `{ "error": "readable message" }` with status 400 (invalid input), 404 (not found), 409 (conflict, such as a repeat reversal) or 422 (amount above the due).