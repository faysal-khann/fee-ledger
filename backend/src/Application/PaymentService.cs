using System.Globalization;
using Domain;

namespace Application;

public class PaymentService(IPaymentStore store, TimeProvider clock)
{
    public Task<PaymentReceipt> TakeAsync(long studentId, TakePayment request)
    {
        if (request.BranchId is null) throw Check.Invalid("Choose your branch.");
        if (request.Amount is null or <= 0)
            throw Check.Invalid("Amount must be a whole number of taka, more than 0.");
        if (request.IdempotencyKey is null || request.IdempotencyKey == Guid.Empty)
            throw Check.Invalid("The request is missing its idempotency key.");

        var now = clock.GetUtcNow().UtcDateTime;
        var receivedAt = string.IsNullOrWhiteSpace(request.ReceivedAt)
            ? now
            : BangladeshTime.ParseToUtc(request.ReceivedAt);
        if (receivedAt > now) throw Check.Invalid("Received time cannot be in the future.");

        return store.TakeAsync(studentId,
            new NewPayment(request.BranchId.Value, request.Amount.Value, receivedAt, request.IdempotencyKey.Value));
    }

    public Task<ReversalReceipt> ReverseAsync(long paymentId, ReversePayment request) =>
        store.ReverseAsync(paymentId, Check.Required(request.Reason, "Reason"));

    public async Task<CollectionReport> CollectionAsync(long branchId, string? date)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            throw Check.Invalid("Date must be in the form YYYY-MM-DD.");

        var (from, to) = BangladeshTime.DayRange(day);
        var data = await store.CollectionAsync(branchId, from, to)
                   ?? throw new RuleException(ErrorKind.NotFound, "Branch not found.");

        var paid = data.Payments.Sum(p => p.Amount);
        var reversed = data.Reversals.Sum(r => r.Amount);
        return new CollectionReport(branchId, data.BranchName, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            data.Payments.Count, paid, data.Reversals.Count, reversed, paid - reversed,
            data.Payments, data.Reversals);
    }
}