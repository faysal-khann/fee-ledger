using Application;

namespace Api.Endpoints;

public static class BranchEndpoints
{
    public static void MapBranches(this WebApplication app)
    {
        app.MapPost("/branches", async (CreateBranch body, BranchService service) =>
        {
            var branch = await service.CreateAsync(body);
            return Results.Created($"/branches/{branch.Id}", branch);
        });

        app.MapGet("/branches", async (BranchService service) => Results.Ok(await service.ListAsync()));
    }
}