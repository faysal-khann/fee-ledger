using Dapper;
using Npgsql;

namespace Infrastructure;

public static class Schema
{
    public static async Task ApplyAsync(NpgsqlDataSource db)
    {
        await using var stream = typeof(Schema).Assembly.GetManifestResourceStream("Infrastructure.schema.sql")
            ?? throw new InvalidOperationException("schema.sql is missing.");
        using var reader = new StreamReader(stream);
        var sql = await reader.ReadToEndAsync();

        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        // The lock stops two instances from applying the schema at once.
        await conn.ExecuteAsync("SELECT pg_advisory_xact_lock(727001)", transaction: tx);
        await conn.ExecuteAsync(sql, transaction: tx);
        await tx.CommitAsync();
    }
}