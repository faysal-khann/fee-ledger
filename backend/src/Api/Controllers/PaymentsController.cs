using Application;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
public class PaymentsController(PaymentService service) : ControllerBase
{
    [HttpPost("students/{studentId:long}/payments")]
    public async Task<IActionResult> Take(long studentId, TakePayment body)
    {
        var receipt = await service.TakeAsync(studentId, body);
        // A repeated request returns the first receipt with 200 instead of creating a new one.
        return receipt.Replayed ? Ok(receipt) : Created($"/students/{studentId}", receipt);
    }

    [HttpPost("payments/{paymentId:long}/reversal")]
    public async Task<IActionResult> Reverse(long paymentId, ReversePayment body)
    {
        var receipt = await service.ReverseAsync(paymentId, body);
        return Created($"/students/{receipt.StudentId}", receipt);
    }
}