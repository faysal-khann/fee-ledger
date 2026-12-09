using Application;

namespace Api.Endpoints;

public static class ProgramEndpoints
{
    public static void MapPrograms(this WebApplication app)
    {
        app.MapPost("/programs", async (CreateProgram body, ProgramService service) =>
        {
            var id = await service.CreateAsync(body);
            return Results.Created($"/programs/{id}", new { id });
        });

        app.MapGet("/programs", async (ProgramService service) => Results.Ok(await service.ListAsync()));

        app.MapPatch("/courses/{courseId:long}", async (long courseId, ChangeFee body, ProgramService service) =>
            Results.Ok(await service.ChangeFeeAsync(courseId, body)));
    }
}