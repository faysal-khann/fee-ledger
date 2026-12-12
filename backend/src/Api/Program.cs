using Api;
using Application;
using Dapper;
using Infrastructure;
using Microsoft.AspNetCore.Mvc;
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

// Infrastructure
builder.Services.AddSingleton(NpgsqlDataSource.Create(pg));
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));
builder.Services.AddSingleton<IBranchStore, BranchStore>();
builder.Services.AddSingleton<IProgramStore, ProgramStore>();
builder.Services.AddSingleton<IProgramCache, RedisProgramCache>();
builder.Services.AddSingleton<IStudentStore, StudentStore>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPaymentStore, PaymentStore>();
builder.Services.AddSingleton<IDueReportStore, DueReportStore>();
// Application
builder.Services.AddScoped<BranchService>();
builder.Services.AddScoped<ProgramService>();
builder.Services.AddScoped<StudentService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<DueReportService>();

// Web
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origin).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddControllers().ConfigureApiBehaviorOptions(o =>
    // Bad JSON or a missing body gets the same readable error format as everything else.
    o.InvalidModelStateResponseFactory = _ =>
        new BadRequestObjectResult(new { error = "The request is not valid. Check the values you entered." }));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

await Schema.ApplyAsync(app.Services.GetRequiredService<NpgsqlDataSource>());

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

app.MapControllers();

app.Run();