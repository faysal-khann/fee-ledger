# AI Usage

**Tool:** Claude (Anthropic), used as a coding assistant throughout.

## Where I used it
- Planning the schedule and the project structure.
- The database schema, the API, the payment and reversal transaction, and the collection report.
- Splitting the backend into four layers.
- The React screens.
- The automated tests.
- The bonus branch due report and the load test script.
- Fixing setup problems (Docker, package versions, build errors).
- Drafting these documents.

## Where the AI was wrong, and how I found it
- **Package versions.** After the layers were created, the build failed with a "package downgrade" error, because the same packages were referenced at different versions in two projects. The build output showed it. I kept the packages only in `Infrastructure`.
- **Docker ports.** The default PostgreSQL port 5432 was blocked on my Windows computer, and so was 5433. The error showed it, and I moved to port 15432.
- **Missing file.** The build said `Payments` did not exist, because a file from an earlier step had not been added to the `Domain` project. The compiler error showed it.
- **A first concurrency test that proved nothing.** The AI's first database test ran no payments at all, because variables are not substituted inside `DO $$` blocks in `psql`. The empty result tables showed it. The test was rewritten and then showed exactly the right number of accepted and refused payments, with no gaps in receipt numbers.

## How I checked the AI's work
- I ran the app and every API request myself, and clicked through every screen.
- I read and understood the payment transaction, because the money rules depend on it.
- I ran the automated tests (42 passed). To prove they catch real bugs, I removed the row lock (`FOR UPDATE`) from the payment code and confirmed the many-payments test failed.
- I ran the load test against the real app. It passed all 13 checks, and the numbers in the README are from my own run. (The AI had first tested the script against a stand-in server with deliberate bugs, to confirm it reports failures.)
- I cloned the repository into a new folder and ran it using only the README.