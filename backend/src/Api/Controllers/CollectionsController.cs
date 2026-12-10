using Application;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
public class CollectionsController(PaymentService service) : ControllerBase
{
    [HttpGet("branches/{branchId:long}/collections")]
    public async Task<IActionResult> Get(long branchId, [FromQuery] string? date) =>
        Ok(await service.CollectionAsync(branchId, date));
}