using Application;
using Dapper;
using Domain;
using Npgsql;

namespace Infrastructure;

public class ProgramStore(NpgsqlDataSource db) : IProgramStore
{
    public async Task<long> AddAsync(string name, List<NewCourse> courses)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            var id = await conn.ExecuteScalarAsync<long>(
                "INSERT INTO programs (name) VALUES (@name) RETURNING id", new { name }, tx);
            foreach (var c in courses)
                await conn.ExecuteAsync(
                    "INSERT INTO courses (program_id, name, fee) VALUES (@id, @Name, @Fee)",
                    new { id, c.Name, c.Fee }, tx);
            await tx.CommitAsync();
            return id;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new RuleException(ErrorKind.Conflict, "A program with this name already exists.");
        }
    }

    public async Task<List<ProgramDto>> ListAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        var programs = (await conn.QueryAsync<ProgramDto>("SELECT id, name FROM programs ORDER BY id")).ToList();
        var courses = (await conn.QueryAsync<Course>(
            "SELECT id, program_id AS ProgramId, name, fee FROM courses ORDER BY id")).ToLookup(c => c.ProgramId);
        foreach (var p in programs) p.Courses = courses[p.Id].ToList();
        return programs;
    }

    public async Task<Course?> ChangeFeeAsync(long courseId, long fee)
    {
        await using var conn = await db.OpenConnectionAsync();
        return await conn.QuerySingleOrDefaultAsync<Course>(
            "UPDATE courses SET fee = @fee WHERE id = @courseId RETURNING id, program_id AS ProgramId, name, fee",
            new { fee, courseId });
    }
}