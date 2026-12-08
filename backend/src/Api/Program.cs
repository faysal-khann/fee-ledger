using Api;
using Api.Endpoints;
using Dapper;
using Npgsql;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Override with env vars: ConnectionStrings__Postgres, ConnectionStrings__Redis, Cors__Origin
var pg = builder.Configuration.GetConnectionString("Postgres")
         ?? "Host=localhost;Port=15432;Database=feeledger;Username=fee;Password=fee";
var redis = builder.Configuration.GetConnectionString("Redis")
            ?? "localhost:6379,abortConnect=false";
var origin = builder.Configuration["Cors:Origin"] ?? "http://localhost:5173";

builder.WebHost.UseUrls("http://localhost:8080");
builder.Services.AddSingleton(NpgsqlDataSource.Create(pg));
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origin).AllowAnyHeader().AllowAnyMethod()));
// Make bad JSON reach our error handler, so the client always gets a readable message.
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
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

app.UseCors();
app.UseApiErrors();
app.UseSwagger();
app.UseSwaggerUI();
app.MapGet("/health", async (NpgsqlDataSource db, IConnectionMultiplexer cache) =>
{
    await using var conn = await db.OpenConnectionAsync();
    await conn.ExecuteScalarAsync<int>("SELECT 1");
    await cache.GetDatabase().PingAsync();
    return Results.Ok(new { status = "ok" });
});

app.MapBranches();
app.MapPrograms();
app.MapStudents();

app.Run();