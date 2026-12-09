using Application;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("programs")]
public class ProgramsController(ProgramService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateProgram body)
    {
        var id = await service.CreateAsync(body);
        return Created($"/programs/{id}", new { id });
    }

    [HttpGet]
    public async Task<IActionResult> List() => Ok(await service.ListAsync());
}