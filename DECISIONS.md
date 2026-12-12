# Decisions

## Assumptions where the brief was unclear

- **Money** is whole taka stored as `bigint`. The discount is calculated with `decimal` and rounded half up (`MidpointRounding.AwayFromZero`), so 87.5 becomes 88.
- **Fee snapshot.** At admission each course's fee is copied into `student_courses`, and the total, discount and payable are stored on the student. Later fee changes cannot affect them.
- **Mobile number** must be 11 digits starting with `01`.
- **Branch code** is chosen by the admin (1 to 999) and becomes the first 3 digits of that branch's receipt numbers. The last 7 digits are the branch's own running serial number.
- **A student belongs to the branch where they were admitted.** A payment belongs to the branch the cashier selected, which may be a different branch.
- **Names**: course names must be different inside one program. Program names and branch names are unique.
- **Discount** is applied to the total fee, as the brief says, not per course.
- **Due** = payable minus the sum of payments that have not been reversed. Reversing a payment raises the due again.
- **Error codes**: 400 invalid input, 404 not found, 409 conflict (a repeat reversal, duplicates), 422 amount above the due.
- **Future `receivedAt`** is rejected with 400, with no tolerance. If the field is empty, the server uses its own current time, which avoids false errors from a cashier's clock being a few seconds ahead. A time sent without an offset is read as Bangladesh time.
- **Backdated payments.** `receivedAt` can be earlier than today. The payment then counts in that earlier day's report, as the brief requires, which means an old report can change when a backdated payment is added. Reversals are different: they always count on the day they were made, so reversing never changes an old day.
- **"Day"** means Bangladesh time (UTC+6). A fixed +6 offset is used because Bangladesh has no daylight saving. This behaves the same on Windows and Linux servers.
- **Collection report** shows payments received that day, reversals made that day (for payments of that branch), and the net total ("cash to count"). The original payment stays in its own day.
- **Branch due report** (bonus): `GET /branches/{branchId}/due-report` covers the students **admitted at** that branch, not payments taken there, and splits the due by program. Due excludes reversed payments, and the report also shows how many students still owe money. It is one SQL query, so it is consistent. It is not cached, because it is money data that must be current. For very large branches I would add a summary table.

## Concurrency and correctness

- **Payments and reversals lock the student row** (`SELECT ... FOR UPDATE`) inside a database transaction. Concurrent requests for the same student run one after another, so the due check is always correct. This works with several app instances because the lock is in PostgreSQL, not in the app's memory.
- **The checks run as separate statements after the lock**, so each one sees everything committed before the lock was granted.
- **Receipt numbers** come from a counter row per branch, increased inside the payment transaction. A rollback undoes the increment, so a number is never skipped or repeated. A PostgreSQL sequence was rejected because it skips numbers when a transaction rolls back.
- **Lock order** is always student first, then the branch counter, so payments cannot deadlock. The due check happens before the counter is touched, so a refused payment never holds the branch lock.
- **Double clicks.** The UI disables the button while a request is running, and every "take payment" request carries a unique key (`idempotencyKey`) with a database unique constraint. Sending the same request again returns the first receipt (200) and creates nothing new. A second reversal returns 409, enforced by a unique constraint on `reversals.payment_id`.
- **Payments and reversals cannot be edited or deleted.** Database triggers block it, so corrections are always a reversal plus a new payment.
- **The schema is applied on startup** under a PostgreSQL advisory lock, so several instances starting together cannot collide.

## Redis

Redis caches the program list (with courses and current fees) for up to 60 seconds. The cache key contains a version number that changes whenever a program or a fee changes, so a slow reader can never save old data under the new key. If Redis is down, the app reads from PostgreSQL instead. Payment correctness never depends on Redis. I did not cache student, payment or report data, because stale money figures are worse than a slower query.

## Architecture

The backend has four layers (Domain, Application, Infrastructure, Api) with controllers. It is intentionally light: no MediatR and no generic repositories. The cost is more files for a small app. The benefit is that business rules can be tested without a database, and the whole payment transaction stays in one Infrastructure method so the money rules cannot be split apart by accident.

Dapper is used instead of a full ORM because the money logic depends on exact SQL: locks, the counter update and consistent snapshot reads.

## UI decisions

- The cashier's branch is chosen in a dropdown at the top and remembered in the browser. Payments, admissions and the reports use that branch.
- Every "take payment" request carries a new unique key. The button is also disabled while sending, so a double click can never charge twice. The key changes whenever the form is edited.
- The reverse button works the same way. If a reversal comes back as "already reversed" (409), the page reloads to show the real state.
- All times shown are formatted for `Asia/Dhaka`, so the computer's own timezone does not matter. A time typed by the cashier is read as Bangladesh time and sent with `+06:00`. Leaving it empty means "now" on the server.
- The UI shows the server's own error message wherever possible. If the server cannot be reached, it says so, and an error boundary catches unexpected page errors, so there is never a blank page.
- Plain React with hash routing and plain CSS: no router or UI library, to keep the project small. The cost is that it looks basic.

## Trade-offs

- Taking a payment locks one student row and one branch counter row. Payments in the same branch are therefore serialized for a very short time, which is the price of gap-free receipt numbers. The load test in the README shows the resulting speed.
- There is no login, as the brief says, so anyone can pick any branch.

## What I would change for production

- Add login, roles (cashier or admin) and a record of who took or reversed each payment.
- Use a migration tool such as DbUp or EF migrations instead of applying `schema.sql` on startup.
- Add structured logging, metrics, a health check for each dependency, and rate limiting.
- Run several app instances behind a load balancer, with a PostgreSQL primary and a replica for reports.
- Add a nightly job that checks each branch's receipt numbers for gaps and alerts on any.
- Let admins correct fees only through an audited process.
- Use HTTPS, a secrets manager for connection strings, and a stricter CORS setting.
- Add end-to-end browser tests for the cashier flow.