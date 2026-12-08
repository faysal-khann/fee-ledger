using System.Text.Json;
using Dapper;
using Npgsql;
using StackExchange.Redis;

namespace Api.Endpoints;

public record CreateCourse(string? Name, long? Fee);
public record CreateProgram(string? Name, List<CreateCourse>? Courses);
public record ChangeFee(long? Fee);

public class Course
{
    public long Id { get; set; }
    public long ProgramId { get; set; }
    public string Name { get; set; } = "";
    public long Fee { get; set; }
}

public class ProgramDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public List<Course> Courses { get; set; } = [];
}

public static class Programs
{
    // The cache key includes a version number. A change bumps the version,
    // so a slow reader can never put old data under the new key.
    private const string VersionKey = "programs:version";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapPrograms(this WebApplication app)
    {
        app.MapPost("/programs", async (CreateProgram body, NpgsqlDataSource db, IConnectionMultiplexer redis) =>
        {
            var name = Errors.Required(body.Name, "Program name");
            if (body.Courses is null || body.Courses.Count == 0)
                throw Errors.BadRequest("Add at least one course.");
            var courses = body.Courses
                .Select(c => new { Name = Errors.Required(c?.Name, "Course name"), Fee = Fees.Validate(c?.Fee) })
                .ToList();
            if (courses.Select(c => c.Name).Distinct().Count() != courses.Count)
                throw Errors.BadRequest("Course names in a program must be different.");

            await using var conn = await db.OpenConnectionAsync();
            await using var tx = await conn.BeginTransactionAsync();
            var id = await conn.ExecuteScalarAsync<long>(
                "INSERT INTO programs (name) VALUES (@name) RETURNING id", new { name }, tx);
            foreach (var c in courses)
                await conn.ExecuteAsync(
                    "INSERT INTO courses (program_id, name, fee) VALUES (@id, @Name, @Fee)",
                    new { id, c.Name, c.Fee }, tx);
            await tx.CommitAsync();

            await Invalidate(redis);
            return Results.Created($"/programs/{id}", new { id });
        });

        app.MapGet("/programs", async (NpgsqlDataSource db, IConnectionMultiplexer redis) =>
        {
            string? key = null;
            try
            {
                var cache = redis.GetDatabase();
                key = $"programs:{(long)await cache.StringGetAsync(VersionKey)}";
                string? hit = await cache.StringGetAsync(key);
                if (hit is not null) return Results.Content(hit, "application/json");
            }
            catch (RedisException) { /* Redis is only a cache: fall back to the database. */ }
            catch (TimeoutException) { }

            await using var conn = await db.OpenConnectionAsync();
            var programs = (await conn.QueryAsync<ProgramDto>("SELECT id, name FROM programs ORDER BY id")).ToList();
            var courses = (await conn.QueryAsync<Course>(
                "SELECT id, program_id AS ProgramId, name, fee FROM courses ORDER BY id")).ToLookup(c => c.ProgramId);
            foreach (var p in programs) p.Courses = courses[p.Id].ToList();

            var json = JsonSerializer.Serialize(programs, Json);
            try
            {
                if (key is not null)
                    await redis.GetDatabase().StringSetAsync(key, json, TimeSpan.FromSeconds(60));
            }
            catch (RedisException) { }
            catch (TimeoutException) { }
            return Results.Content(json, "application/json");
        });

        app.MapPatch("/courses/{courseId:long}", async (long courseId, ChangeFee body, NpgsqlDataSource db, IConnectionMultiplexer redis) =>
        {
            var fee = Fees.Validate(body.Fee);
            await using var conn = await db.OpenConnectionAsync();
            var course = await conn.QuerySingleOrDefaultAsync<Course>(
                "UPDATE courses SET fee = @fee WHERE id = @courseId RETURNING id, program_id AS ProgramId, name, fee",
                new { fee, courseId }) ?? throw Errors.NotFound("Course not found.");

            await Invalidate(redis);
            return Results.Ok(course);
        });
    }

    private static async Task Invalidate(IConnectionMultiplexer redis)
    {
        // The database change is already saved. If Redis is down, the 60 second expiry covers it.
        try { await redis.GetDatabase().StringIncrementAsync(VersionKey); }
        catch (RedisException) { }
        catch (TimeoutException) { }
    }
}