using Dapper;
using Npgsql;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Override with env vars: ConnectionStrings__Postgres, ConnectionStrings__Redis
var pg = builder.Configuration.GetConnectionString("Postgres")
         ?? "Host=localhost;Port=15432;Database=feeledger;Username=fee;Password=fee";
var redis = builder.Configuration.GetConnectionString("Redis")
            ?? "localhost:6379,abortConnect=false";

builder.WebHost.UseUrls("http://localhost:8080");
builder.Services.AddSingleton(NpgsqlDataSource.Create(pg));
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));

var app = builder.Build();

// Apply the schema. The advisory lock stops two instances doing it at once.
await using (var conn = await app.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync())
await using (var tx = await conn.BeginTransactionAsync())
{
    await conn.ExecuteAsync("SELECT pg_advisory_xact_lock(727001)", transaction: tx);
    var sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "schema.sql"));
    await conn.ExecuteAsync(sql, transaction: tx);
    await tx.CommitAsync();
}

app.MapGet("/health", async (NpgsqlDataSource db, IConnectionMultiplexer cache) =>
{
    await using var conn = await db.OpenConnectionAsync();
    await conn.ExecuteScalarAsync<int>("SELECT 1");
    await cache.GetDatabase().PingAsync();
    return Results.Ok(new { status = "ok" });
});

app.Run();
