using Domain;

namespace Application;

public class ProgramService(IProgramStore store, IProgramCache cache)
{
    public async Task<long> CreateAsync(CreateProgram request)
    {
        var name = Check.Required(request.Name, "Program name");
        if (request.Courses is null || request.Courses.Count == 0)
            throw Check.Invalid("Add at least one course.");
        var courses = request.Courses
            .Select(c => new NewCourse(Check.Required(c?.Name, "Course name"), Fees.Validate(c?.Fee)))
            .ToList();
        if (courses.Select(c => c.Name).Distinct().Count() != courses.Count)
            throw Check.Invalid("Course names in a program must be different.");

        var id = await store.AddAsync(name, courses);
        await cache.InvalidateAsync();
        return id;
    }

    public Task<List<ProgramDto>> ListAsync() => cache.GetOrLoadAsync(store.ListAsync);

    public async Task<Course> ChangeFeeAsync(long courseId, ChangeFee request)
    {
        var fee = Fees.Validate(request.Fee);
        var course = await store.ChangeFeeAsync(courseId, fee)
                     ?? throw new RuleException(ErrorKind.NotFound, "Course not found.");
        await cache.InvalidateAsync();
        return course;
    }
}