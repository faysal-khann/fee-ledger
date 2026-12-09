using Application;

namespace Api.Endpoints;

public static class StudentEndpoints
{
    public static void MapStudents(this WebApplication app)
    {
        app.MapPost("/students", async (Admit body, StudentService service) =>
        {
            var details = await service.AdmitAsync(body);
            return Results.Created($"/students/{details.Student.Id}", details);
        });

        app.MapGet("/students", async (string? search, StudentService service) =>
            Results.Ok(await service.SearchAsync(search)));

        app.MapGet("/students/{studentId:long}", async (long studentId, StudentService service) =>
            Results.Ok(await service.GetAsync(studentId)));
    }
}