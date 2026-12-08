# Student Fee and Due Ledger

## Run (step 1)
Needs: .NET 10 SDK, Docker.

    docker compose up -d
    cd backend/src/Api
    dotnet run

Check: http://localhost:8080/health

Environment variables: `ConnectionStrings__Postgres`, `ConnectionStrings__Redis`.
