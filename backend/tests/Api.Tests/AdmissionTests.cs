using Application;
using Domain;
using Xunit;

namespace Api.Tests;

public class AdmissionTests(TestDb db) : IClassFixture<TestDb>
{
    [Fact]
    public async Task Fees_are_copied_at_admission_so_a_later_fee_change_does_not_touch_the_student()
    {
        var (branch, _) = await db.NewBranchAsync();
        var programId = await db.ProgramSvc.CreateAsync(new CreateProgram("Web Development",
            [new CreateCourse("Frontend", 8000), new CreateCourse("Backend", 10000)]));
        var program = (await db.ProgramSvc.ListAsync()).Single(p => p.Id == programId);
        var courseIds = program.Courses.Select(c => c.Id).ToList();

        var admitted = await db.StudentSvc.AdmitAsync(new Admit(branch, programId, "Rahim", "01712345678", courseIds, 15));
        Assert.Equal(18000, admitted.Student.TotalFee);
        Assert.Equal(2700, admitted.Student.DiscountAmount);
        Assert.Equal(15300, admitted.Student.Payable);
        Assert.Equal(15300, admitted.Student.Due);

        await db.ProgramSvc.ChangeFeeAsync(program.Courses[0].Id, new ChangeFee(9000));

        var after = await db.StudentSvc.GetAsync(admitted.Student.Id);
        Assert.Equal(18000, after.Student.TotalFee);
        Assert.Equal(2700, after.Student.DiscountAmount);
        Assert.Equal(15300, after.Student.Payable);
        Assert.Equal(15300, after.Student.Due);
        Assert.Equal(new long[] { 8000, 10000 }, after.Courses.Select(c => c.Fee).ToArray());

        var later = await db.StudentSvc.AdmitAsync(new Admit(branch, programId, "Karim", "01812345678", courseIds, 15));
        Assert.Equal(16150, later.Student.Payable); // (9000 + 10000) less 15%
    }

    [Fact]
    public async Task The_discount_is_rounded_to_whole_taka_with_87_5_going_to_88()
    {
        var (branch, _) = await db.NewBranchAsync();
        var student = await db.NewStudentAsync(branch, 175, 50);
        var s = (await db.StudentSvc.GetAsync(student)).Student;
        Assert.Equal(88, s.DiscountAmount);
        Assert.Equal(87, s.Payable);
    }

    [Fact]
    public async Task Search_finds_students_by_part_of_the_name_or_mobile()
    {
        var (branch, _) = await db.NewBranchAsync();
        var programId = await db.ProgramSvc.CreateAsync(new CreateProgram("Search Program", [new CreateCourse("C", 100)]));
        var courseId = (await db.ProgramSvc.ListAsync()).Single(p => p.Id == programId).Courses[0].Id;
        await db.StudentSvc.AdmitAsync(new Admit(branch, programId, "Nusrat Jahan", "01911111111", [courseId], 0));
        await db.StudentSvc.AdmitAsync(new Admit(branch, programId, "Sabbir Hossain", "01822222222", [courseId], 0));

        Assert.Equal(1, (await db.StudentSvc.SearchAsync("nusr")).Count);
        Assert.Equal(1, (await db.StudentSvc.SearchAsync("0182222")).Count);
        Assert.Equal(0, (await db.StudentSvc.SearchAsync("nobody-has-this-name")).Count);
    }

    [Fact]
    public async Task Wrong_input_is_refused_with_a_message()
    {
        var (branch, _) = await db.NewBranchAsync();
        var programId = await db.ProgramSvc.CreateAsync(new CreateProgram("Input Program", [new CreateCourse("C", 100)]));
        var courseId = (await db.ProgramSvc.ListAsync()).Single(p => p.Id == programId).Courses[0].Id;

        async Task Refused(Admit request)
        {
            var error = await Assert.ThrowsAsync<RuleException>(() => db.StudentSvc.AdmitAsync(request));
            Assert.Equal(ErrorKind.Invalid, error.Kind);
        }

        await Refused(new Admit(branch, programId, "A", "01712345678", [courseId], 101));      // discount over 100
        await Refused(new Admit(branch, programId, "A", "01712345678", [courseId], 10.123m));  // 3 decimals
        await Refused(new Admit(branch, programId, "A", "12345", [courseId], 0));              // bad mobile
        await Refused(new Admit(branch, programId, "", "01712345678", [courseId], 0));         // no name
        await Refused(new Admit(branch, programId, "A", "01712345678", [], 0));                // no course
        await Refused(new Admit(branch, programId, "A", "01712345678", [courseId, courseId], 0)); // same course twice
        await Refused(new Admit(branch, programId, "A", "01712345678", [999999], 0));          // course not in program
        await Refused(new Admit(999999, programId, "A", "01712345678", [courseId], 0));        // unknown branch
    }
}