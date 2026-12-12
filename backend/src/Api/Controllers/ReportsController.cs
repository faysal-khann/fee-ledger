using Application;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
public class ReportsController(DueReportService service) : ControllerBase
{
    [HttpGet("branches/{branchId:long}/due-report")]
    public async Task<IActionResult> Due(long branchId) => Ok(await service.GetAsync(branchId));
}