using Application;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("students")]
public class StudentsController(StudentService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Admit(Admit body)
    {
        var details = await service.AdmitAsync(body);
        return Created($"/students/{details.Student.Id}", details);
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search) =>
        Ok(await service.SearchAsync(search));

    [HttpGet("{studentId:long}")]
    public async Task<IActionResult> Get(long studentId) =>
        Ok(await service.GetAsync(studentId));
}