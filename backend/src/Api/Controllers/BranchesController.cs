using Application;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("branches")]
public class BranchesController(BranchService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateBranch body)
    {
        var branch = await service.CreateAsync(body);
        return Created($"/branches/{branch.Id}", branch);
    }

    [HttpGet]
    public async Task<IActionResult> List() => Ok(await service.ListAsync());
}