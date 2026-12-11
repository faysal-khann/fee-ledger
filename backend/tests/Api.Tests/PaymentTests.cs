using Application;
using Domain;
using Npgsql;
using Xunit;

namespace Api.Tests;

/// <summary>The money rules, tested against a real PostgreSQL with many requests at the same time.</summary>
public class PaymentTests(TestDb db) : IClassFixture<TestDb>
{
    private Task<PaymentReceipt> Take(long studentId, long branchId, long amount, Guid? key = null) =>
        db.PaymentSvc.TakeAsync(studentId, new TakePayment(branchId, amount, null, key ?? Guid.NewGuid()));

    private static async Task<(PaymentReceipt? Receipt, RuleException? Error)> Try(Func<Task<PaymentReceipt>> action)
    {
        try { return (await action(), null); }
        catch (RuleException ex) { return (null, ex); }
    }

    private static long Serial(PaymentReceipt r) => long.Parse(r.ReceiptNo[3..]);

    [Fact]
    public async Task Many_payments_at_once_never_take_more_than_the_due()
    {
        var (branch, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 1000);

        // 40 cashiers each take 100 from a student who owes 1000.
        var results = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => Try(() => Take(student, branch, 100))));

        var accepted = results.Where(r => r.Receipt is not null).Select(r => r.Receipt!).ToList();
        var refused = results.Where(r => r.Error is not null).Select(r => r.Error!).ToList();
        Assert.Equal(10, accepted.Count);
        Assert.Equal(30, refused.Count);
        Assert.All(refused, e => Assert.Equal(ErrorKind.NotAllowed, e.Kind));
        Assert.Equal(Enumerable.Range(1, 10).Select(i => (long)i), accepted.Select(Serial).Order());

        var details = await db.StudentSvc.GetAsync(student);
        Assert.Equal(1000, details.Student.Paid);
        Assert.Equal(0, details.Student.Due);
    }

    [Fact]
    public async Task Receipt_numbers_have_no_gaps_or_repeats_even_when_many_payments_fail()
    {
        var (branch, code) = await db.NewBranchAsync();
        var students = new List<long>();
        for (var i = 0; i < 3; i++) students.Add(await db.NewStudentAsync(branch, 300));

        // 30 payments of 100 for 3 students who owe 300 each: 9 can succeed and 21 must fail.
        var results = await Task.WhenAll(Enumerable.Range(0, 30).Select(i => Try(() => Take(students[i % 3], branch, 100))));

        var accepted = results.Where(r => r.Receipt is not null).Select(r => r.Receipt!).ToList();
        Assert.Equal(9, accepted.Count);
        Assert.Equal(9, accepted.Select(r => r.ReceiptNo).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 9).Select(i => (long)i), accepted.Select(Serial).Order());
        Assert.All(accepted, r => Assert.True(r.ReceiptNo.StartsWith($"{code:D3}") && r.ReceiptNo.Length == 10));
    }

    [Fact]
    public async Task Each_branch_numbers_its_own_receipts_and_a_student_can_pay_at_any_branch()
    {
        var (a, codeA) = await db.NewBranchAsync();
        var (b, codeB) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(a, 1000);

        var atA = await Take(student, a, 100);
        var atB = await Take(student, b, 100);
        var atBAgain = await Take(student, b, 100);

        Assert.Equal(Payments.ReceiptNumber(codeA, 1), atA.ReceiptNo);
        Assert.Equal(Payments.ReceiptNumber(codeB, 1), atB.ReceiptNo);
        Assert.Equal(Payments.ReceiptNumber(codeB, 2), atBAgain.ReceiptNo);
        Assert.Equal(b, atB.BranchId);
    }

    [Fact]
    public async Task The_same_request_sent_ten_times_at_once_makes_one_payment()
    {
        var (branch, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 1000);
        var key = Guid.NewGuid();

        var receipts = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Take(student, branch, 100, key)));

        Assert.Single(receipts.Select(r => r.Id).Distinct());
        Assert.Equal(1, receipts.Count(r => !r.Replayed));
        var details = await db.StudentSvc.GetAsync(student);
        Assert.Single(details.Payments);
        Assert.Equal(100, details.Student.Paid);
    }

    [Fact]
    public async Task A_request_key_cannot_be_reused_for_another_student()
    {
        var (branch, _) = await db.NewBranchAsync();
        var one = await db.NewStudentAsync(branch, 1000);
        var two = await db.NewStudentAsync(branch, 1000);
        var key = Guid.NewGuid();
        await Take(one, branch, 100, key);

        var error = await Assert.ThrowsAsync<RuleException>(() => Take(two, branch, 100, key));
        Assert.Equal(ErrorKind.Conflict, error.Kind);
        Assert.Equal(0, (await db.StudentSvc.GetAsync(two)).Student.Paid);
    }

    [Fact]
    public async Task A_payment_is_reversed_only_once_and_its_receipt_number_is_never_reused()
    {
        var (branch, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 1000);
        var first = await Take(student, branch, 1000);

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => TryReverse(db, first.Id)));

        Assert.Equal(1, results.Count(r => r.Error is null));
        Assert.All(results.Where(r => r.Error is not null), r => Assert.Equal(ErrorKind.Conflict, r.Error!.Kind));
        var afterReversal = (await db.StudentSvc.GetAsync(student)).Student;
        Assert.Equal(0, afterReversal.Paid);
        Assert.Equal(1000, afterReversal.Due); // the reversal gives the due back

        var second = await Take(student, branch, 1000);
        Assert.Equal(Serial(first) + 1, Serial(second)); // the reversed receipt number is not handed out again
        Assert.Equal(0, (await db.StudentSvc.GetAsync(student)).Student.Due);
    }

    [Fact]
    public async Task The_due_still_applies_after_a_reversal()
    {
        var (branch, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 1000);
        var paid = await Take(student, branch, 1000);
        await Assert.ThrowsAsync<RuleException>(() => Take(student, branch, 1)); // nothing is due

        await db.PaymentSvc.ReverseAsync(paid.Id, new ReversePayment("Wrong student"));
        await Take(student, branch, 1000);
        var error = await Assert.ThrowsAsync<RuleException>(() => Take(student, branch, 1));
        Assert.Equal(ErrorKind.NotAllowed, error.Kind);
    }

    [Fact]
    public async Task Unknown_students_payments_and_branches_give_clear_errors_and_use_no_receipt_number()
    {
        var (branch, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 1000);

        var noStudent = await Assert.ThrowsAsync<RuleException>(() => Take(999999, branch, 100));
        Assert.Equal(ErrorKind.NotFound, noStudent.Kind);
        var noPayment = await Assert.ThrowsAsync<RuleException>(() => db.PaymentSvc.ReverseAsync(999999, new ReversePayment("x")));
        Assert.Equal(ErrorKind.NotFound, noPayment.Kind);
        var noBranch = await Assert.ThrowsAsync<RuleException>(() => Take(student, 999999, 100));
        Assert.Equal(ErrorKind.Invalid, noBranch.Kind);
        var tooMuch = await Assert.ThrowsAsync<RuleException>(() => Take(student, branch, 5000));
        Assert.Equal(ErrorKind.NotAllowed, tooMuch.Kind);

        Assert.Equal(1, Serial(await Take(student, branch, 100))); // none of the failures used up a number
    }

    [Fact]
    public async Task A_reversal_needs_a_reason()
    {
        var (branch, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 1000);
        var paid = await Take(student, branch, 100);

        var error = await Assert.ThrowsAsync<RuleException>(() => db.PaymentSvc.ReverseAsync(paid.Id, new ReversePayment("   ")));
        Assert.Equal(ErrorKind.Invalid, error.Kind);
        Assert.Equal(100, (await db.StudentSvc.GetAsync(student)).Student.Paid);
    }

    [Fact]
    public async Task Payments_and_reversals_cannot_be_edited_or_deleted_in_the_database()
    {
        var (branch, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 1000);
        var paid = await Take(student, branch, 100);
        await db.PaymentSvc.ReverseAsync(paid.Id, new ReversePayment("test"));

        foreach (var sql in new[]
                 {
                     $"UPDATE payments SET amount = 1 WHERE id = {paid.Id}",
                     $"DELETE FROM payments WHERE id = {paid.Id}",
                     "UPDATE reversals SET reason = 'changed'",
                     "DELETE FROM reversals",
                 })
        {
            await using var command = db.Source.CreateCommand(sql);
            await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        }
    }

    private static Task<(ReversalReceipt? Receipt, RuleException? Error)> TryReverse(TestDb db, long paymentId) =>
        TryReverseCore(() => db.PaymentSvc.ReverseAsync(paymentId, new ReversePayment("Wrong amount")));

    private static async Task<(ReversalReceipt? Receipt, RuleException? Error)> TryReverseCore(Func<Task<ReversalReceipt>> action)
    {
        try { return (await action(), null); }
        catch (RuleException ex) { return (null, ex); }
    }
}