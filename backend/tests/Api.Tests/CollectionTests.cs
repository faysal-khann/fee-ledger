using Application;
using Domain;
using Xunit;

namespace Api.Tests;

public class CollectionTests(TestDb db) : IClassFixture<TestDb>
{
    private Task<PaymentReceipt> TakeAt(long student, long branch, long amount, string receivedAt) =>
        db.PaymentSvc.TakeAsync(student, new TakePayment(branch, amount, receivedAt, Guid.NewGuid()));

    private Task<CollectionReport> Report(long branch, string date) => db.PaymentSvc.CollectionAsync(branch, date);

    [Fact]
    public async Task A_payment_counts_on_its_Bangladesh_day_and_only_in_its_own_branch()
    {
        var (branch, _) = await db.NewBranchAsync();
        var (other, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 10000);

        await TakeAt(student, branch, 100, "2026-01-15T23:59:59+06:00"); // 17:59:59 UTC: last second of 15 Jan
        await TakeAt(student, branch, 200, "2026-01-16T00:00:00+06:00"); // 18:00:00 UTC: first second of 16 Jan
        await TakeAt(student, branch, 400, "2026-01-16T09:00:00");       // no zone: read as Bangladesh time

        var jan15 = await Report(branch, "2026-01-15");
        var jan16 = await Report(branch, "2026-01-16");
        Assert.Equal(1, jan15.PaymentsCount);
        Assert.Equal(100, jan15.PaymentsTotal);
        Assert.Equal(2, jan16.PaymentsCount);
        Assert.Equal(600, jan16.PaymentsTotal);
        Assert.Equal(600, jan16.NetCollection);
        Assert.Equal(0, (await Report(other, "2026-01-15")).PaymentsCount);
        Assert.Equal(0, (await Report(other, "2026-01-16")).PaymentsCount);
    }

    [Fact]
    public async Task A_reversal_counts_on_the_day_it_was_made_in_the_branch_of_the_original_payment()
    {
        var (home, _) = await db.NewBranchAsync();    // the student was admitted here
        var (counter, _) = await db.NewBranchAsync(); // the payment was taken here
        var student = await db.NewStudentAsync(home, 10000);
        var paid = await TakeAt(student, counter, 500, "2026-01-15T10:00:00+06:00");
        var before = await Report(counter, "2026-01-15");

        await db.PaymentSvc.ReverseAsync(paid.Id, new ReversePayment("Wrong student"));

        // The old day does not change.
        var after = await Report(counter, "2026-01-15");
        Assert.Equal(before.PaymentsCount, after.PaymentsCount);
        Assert.Equal(before.PaymentsTotal, after.PaymentsTotal);
        Assert.Equal(0, after.ReversalsCount);
        Assert.Equal(500, after.NetCollection);

        // Today shows the reversal, in the branch that took the payment.
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6)).ToString("yyyy-MM-dd");
        var todayReport = await Report(counter, today);
        Assert.Equal(1, todayReport.ReversalsCount);
        Assert.Equal(500, todayReport.ReversalsTotal);
        Assert.Equal(0, todayReport.PaymentsCount);
        Assert.Equal(-500, todayReport.NetCollection);
        Assert.Equal(0, (await Report(home, today)).ReversalsCount);
    }

    [Fact]
    public async Task A_bad_date_or_an_unknown_branch_gives_a_clear_error()
    {
        var (branch, _) = await db.NewBranchAsync();
        var badDate = await Assert.ThrowsAsync<RuleException>(() => Report(branch, "2026-13-45"));
        Assert.Equal(ErrorKind.Invalid, badDate.Kind);
        var noDate = await Assert.ThrowsAsync<RuleException>(() => db.PaymentSvc.CollectionAsync(branch, null));
        Assert.Equal(ErrorKind.Invalid, noDate.Kind);
        var noBranch = await Assert.ThrowsAsync<RuleException>(() => Report(999999, "2026-01-15"));
        Assert.Equal(ErrorKind.NotFound, noBranch.Kind);
    }
}