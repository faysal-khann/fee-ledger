namespace Application;

// Infrastructure implements these. Application does not know about SQL or Redis.
public interface IBranchStore
{
    Task<Branch> AddAsync(string name, int code);
    Task<List<Branch>> ListAsync();
}

public interface IProgramStore
{
    Task<long> AddAsync(string name, List<NewCourse> courses);
    Task<List<ProgramDto>> ListAsync();
    Task<Course?> ChangeFeeAsync(long courseId, long fee);
}

public interface IProgramCache
{
    Task<List<ProgramDto>> GetOrLoadAsync(Func<Task<List<ProgramDto>>> load);
    Task InvalidateAsync();
}

public interface IStudentStore
{
    /// <summary>Reads the course fees and saves the student in one transaction.</summary>
    Task<long> AdmitAsync(NewStudent student, Func<List<StudentCourse>, FeeSummary> calculate);
    Task<List<StudentRow>> SearchAsync(string search);
    Task<StudentDetails?> FindAsync(long studentId);
}