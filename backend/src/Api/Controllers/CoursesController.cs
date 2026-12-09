using Application;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("courses")]
public class CoursesController(ProgramService service) : ControllerBase
{
    [HttpPatch("{courseId:long}")]
    public async Task<IActionResult> ChangeFee(long courseId, ChangeFee body) =>
        Ok(await service.ChangeFeeAsync(courseId, body));
}