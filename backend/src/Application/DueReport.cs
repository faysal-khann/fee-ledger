using Domain;

namespace Application;

public class DueByProgram
{
    public long ProgramId { get; set; }
    public string ProgramName { get; set; } = "";
    public long Students { get; set; }
    public long StudentsWithDue { get; set; }
    public long Payable { get; set; }
    public long Paid { get; set; }
    public long Due { get; set; }
}

public record DueData(string BranchName, List<DueByProgram> Programs);

public record DueReport(long BranchId, string BranchName, long Students, long StudentsWithDue,
    long TotalPayable, long TotalPaid, long TotalDue, List<DueByProgram> Programs);

public interface IDueReportStore
{
    /// <summary>Returns null if the branch does not exist.</summary>
    Task<DueData?> DueByProgramAsync(long branchId);
}

public class DueReportService(IDueReportStore store)
{
    /// <summary>Total due of every student admitted at the branch, split by program.</summary>
    public async Task<DueReport> GetAsync(long branchId)
    {
        var data = await store.DueByProgramAsync(branchId)
                   ?? throw new RuleException(ErrorKind.NotFound, "Branch not found.");
        var p = data.Programs;
        return new DueReport(branchId, data.BranchName, p.Sum(x => x.Students), p.Sum(x => x.StudentsWithDue),
            p.Sum(x => x.Payable), p.Sum(x => x.Paid), p.Sum(x => x.Due), p);
    }
}