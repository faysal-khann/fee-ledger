using Application;
using Domain;
using Infrastructure;
using Xunit;

namespace Api.Tests;

public class DueReportTests(TestDb db) : IClassFixture<TestDb>
{
    private readonly DueReportService _report = new(new DueReportStore(db.Source));

    private async Task<(long ProgramId, long CourseId)> NewProgramAsync(string name, long fee)
    {
        var programId = await db.ProgramSvc.CreateAsync(new CreateProgram(name, [new CreateCourse("C", fee)]));
        var program = (await db.ProgramSvc.ListAsync()).Single(p => p.Id == programId);
        return (programId, program.Courses[0].Id);
    }

    private async Task<long> AdmitAsync(long branch, (long ProgramId, long CourseId) program, decimal discount = 0) =>
        (await db.StudentSvc.AdmitAsync(
            new Admit(branch, program.ProgramId, "Due Student", "01712345678", [program.CourseId], discount))).Student.Id;

    private Task<PaymentReceipt> PayAsync(long student, long branch, long amount) =>
        db.PaymentSvc.TakeAsync(student, new TakePayment(branch, amount, null, Guid.NewGuid()));

    [Fact]
    public async Task Due_is_added_up_per_program_for_students_admitted_at_the_branch_and_reversals_count()
    {
        var (a, _) = await db.NewBranchAsync();
        var (b, _) = await db.NewBranchAsync();
        var web = await NewProgramAsync("Due Web", 1000);
        var data = await NewProgramAsync("Due Data", 2000);

        var s1 = await AdmitAsync(a, web, 10);   // payable 900, pays it all
        var s2 = await AdmitAsync(a, web);       // payable 1000, pays 400
        var s3 = await AdmitAsync(a, data);      // payable 2000, pays 500 and it is reversed
        await AdmitAsync(b, web);                // another branch: must not appear in branch A's report

        await PayAsync(s1, a, 900);
        await PayAsync(s2, a, 400);
        var mistake = await PayAsync(s3, a, 500);
        await db.PaymentSvc.ReverseAsync(mistake.Id, new ReversePayment("Wrong student"));

        var report = await _report.GetAsync(a);

        var w = report.Programs.Single(p => p.ProgramName == "Due Web");
        Assert.Equal(2, w.Students);
        Assert.Equal(1, w.StudentsWithDue);
        Assert.Equal(1900, w.Payable);
        Assert.Equal(1300, w.Paid);
        Assert.Equal(600, w.Due);

        var d = report.Programs.Single(p => p.ProgramName == "Due Data");
        Assert.Equal(1, d.Students);
        Assert.Equal(1, d.StudentsWithDue);
        Assert.Equal(2000, d.Due);   // the reversed payment is not counted as paid

        Assert.Equal(2, report.Programs.Count);
        Assert.Equal(3, report.Students);
        Assert.Equal(2, report.StudentsWithDue);
        Assert.Equal(3900, report.TotalPayable);
        Assert.Equal(1300, report.TotalPaid);
        Assert.Equal(2600, report.TotalDue);

        var other = await _report.GetAsync(b);
        Assert.Equal(1000, other.TotalDue);
    }

    [Fact]
    public async Task A_branch_without_students_has_an_empty_report_and_an_unknown_branch_is_not_found()
    {
        var (empty, _) = await db.NewBranchAsync();
        var report = await _report.GetAsync(empty);
        Assert.Equal(0, report.TotalDue);
        Assert.Equal(0, report.Programs.Count);

        var error = await Assert.ThrowsAsync<RuleException>(() => _report.GetAsync(999999));
        Assert.Equal(ErrorKind.NotFound, error.Kind);
    }
}