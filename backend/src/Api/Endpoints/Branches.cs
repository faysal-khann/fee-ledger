using Dapper;
using Npgsql;

namespace Api.Endpoints;

public record CreateBranch(string? Name, int? Code);

public class Branch
{
    public long Id { get; set; }
    public int Code { get; set; }
    public string Name { get; set; } = "";
}

public static class Branches
{
    public static void MapBranches(this WebApplication app)
    {
        app.MapPost("/branches", async (CreateBranch body, NpgsqlDataSource db) =>
        {
            var name = Errors.Required(body.Name, "Branch name");
            if (body.Code is null or < 1 or > 999)
                throw Errors.BadRequest("Branch code must be from 1 to 999.");

            await using var conn = await db.OpenConnectionAsync();
            var branch = await conn.QuerySingleAsync<Branch>(
                "INSERT INTO branches (code, name) VALUES (@Code, @name) RETURNING id, code, name",
                new { body.Code, name });
            return Results.Created($"/branches/{branch.Id}", branch);
        });

        app.MapGet("/branches", async (NpgsqlDataSource db) =>
        {
            await using var conn = await db.OpenConnectionAsync();
            return Results.Ok(await conn.QueryAsync<Branch>("SELECT id, code, name FROM branches ORDER BY code"));
        });
    }
}