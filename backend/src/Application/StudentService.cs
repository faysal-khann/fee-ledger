using Domain;

namespace Application;

public class StudentService(IStudentStore store)
{
    public async Task<StudentDetails> AdmitAsync(Admit request)
    {
        var name = Check.Required(request.Name, "Student name");
        var mobile = Check.Required(request.Mobile, "Mobile number");
        if (mobile.Length != 11 || !mobile.StartsWith("01") || !mobile.All(char.IsAsciiDigit))
            throw Check.Invalid("Mobile number must be 11 digits starting with 01.");
        if (request.BranchId is null) throw Check.Invalid("Choose a branch.");
        if (request.ProgramId is null) throw Check.Invalid("Choose a program.");
        if (request.CourseIds is null || request.CourseIds.Count == 0)
            throw Check.Invalid("Choose at least one course.");
        var ids = request.CourseIds.Distinct().ToArray();
        if (ids.Length != request.CourseIds.Count)
            throw Check.Invalid("The same course was chosen twice.");
        var percent = request.DiscountPercent ?? 0m;

        var student = new NewStudent(request.BranchId.Value, request.ProgramId.Value, name, mobile, ids, percent);
        var id = await store.AdmitAsync(student, courses =>
        {
            var total = courses.Sum(c => c.Fee);
            var discount = Fees.Discount(total, percent);
            return new FeeSummary(total, discount, total - discount);
        });
        return await GetAsync(id);
    }

    public Task<List<StudentRow>> SearchAsync(string? search) => store.SearchAsync(search?.Trim() ?? "");

    public async Task<StudentDetails> GetAsync(long studentId) =>
        await store.FindAsync(studentId)
        ?? throw new RuleException(ErrorKind.NotFound, "Student not found.");
}