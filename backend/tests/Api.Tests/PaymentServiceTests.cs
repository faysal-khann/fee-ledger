using Application;
using Domain;
using Xunit;

namespace Api.Tests;

/// <summary>Checks the input rules of PaymentService without a database.</summary>
public class PaymentServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 5, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CapturingStore : IPaymentStore
    {
        public NewPayment? Taken;

        public Task<PaymentReceipt> TakeAsync(long studentId, NewPayment payment)
        {
            Taken = payment;
            return Task.FromResult(new PaymentReceipt(1, "0010000001", studentId, payment.BranchId,
                payment.Amount, payment.ReceivedAtUtc, 0, false));
        }

        public Task<ReversalReceipt> ReverseAsync(long paymentId, string reason) => throw new NotImplementedException();
        public Task<CollectionData?> CollectionAsync(long branchId, DateTime fromUtc, DateTime toUtc) =>
            throw new NotImplementedException();
    }

    private static (PaymentService Service, CapturingStore Store) Create()
    {
        var store = new CapturingStore();
        return (new PaymentService(store, new FixedClock()), store);
    }

    [Fact]
    public async Task A_received_time_in_the_future_is_refused()
    {
        var (service, store) = Create();
        var error = await Assert.ThrowsAsync<RuleException>(() =>
            service.TakeAsync(1, new TakePayment(1, 100, "2026-12-10T11:00:01+06:00", Guid.NewGuid()))); // 1 second ahead
        Assert.Equal(ErrorKind.Invalid, error.Kind);
        Assert.True(store.Taken is null);
    }

    [Fact]
    public async Task The_current_moment_is_allowed()
    {
        var (service, store) = Create();
        await service.TakeAsync(1, new TakePayment(1, 100, "2026-12-10T11:00:00+06:00", Guid.NewGuid()));
        Assert.Equal(Now.UtcDateTime, store.Taken!.ReceivedAtUtc);
    }

    [Fact]
    public async Task An_empty_received_time_means_now_on_the_server()
    {
        var (service, store) = Create();
        await service.TakeAsync(1, new TakePayment(1, 100, null, Guid.NewGuid()));
        Assert.Equal(Now.UtcDateTime, store.Taken!.ReceivedAtUtc);
    }

    [Fact]
    public async Task Bad_amounts_and_missing_keys_are_refused_before_the_database()
    {
        var (service, store) = Create();
        await Assert.ThrowsAsync<RuleException>(() => service.TakeAsync(1, new TakePayment(1, 0, null, Guid.NewGuid())));
        await Assert.ThrowsAsync<RuleException>(() => service.TakeAsync(1, new TakePayment(1, -5, null, Guid.NewGuid())));
        await Assert.ThrowsAsync<RuleException>(() => service.TakeAsync(1, new TakePayment(1, null, null, Guid.NewGuid())));
        await Assert.ThrowsAsync<RuleException>(() => service.TakeAsync(1, new TakePayment(1, 100, null, null)));
        await Assert.ThrowsAsync<RuleException>(() => service.TakeAsync(1, new TakePayment(null, 100, null, Guid.NewGuid())));
        Assert.True(store.Taken is null);
    }
}