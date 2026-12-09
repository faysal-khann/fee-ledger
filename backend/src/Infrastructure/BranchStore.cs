using Application;
using Dapper;
using Domain;
using Npgsql;

namespace Infrastructure;

public class BranchStore(NpgsqlDataSource db) : IBranchStore
{
    public async Task<Branch> AddAsync(string name, int code)
    {
        await using var conn = await db.OpenConnectionAsync();
        try
        {
            return await conn.QuerySingleAsync<Branch>(
                "INSERT INTO branches (code, name) VALUES (@code, @name) RETURNING id, code, name",
                new { code, name });
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new RuleException(ErrorKind.Conflict, "A branch with this name or code already exists.");
        }
    }

    public async Task<List<Branch>> ListAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        return (await conn.QueryAsync<Branch>("SELECT id, code, name FROM branches ORDER BY code")).ToList();
    }
}