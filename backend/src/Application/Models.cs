namespace Application;

// Requests
public record CreateBranch(string? Name, int? Code);
public record CreateCourse(string? Name, long? Fee);
public record CreateProgram(string? Name, List<CreateCourse>? Courses);
public record ChangeFee(long? Fee);
public record Admit(long? BranchId, long? ProgramId, string? Name, string? Mobile,
    List<long>? CourseIds, decimal? DiscountPercent);

// Validated data passed to the database
public record NewCourse(string Name, long Fee);
public record NewStudent(long BranchId, long ProgramId, string Name, string Mobile,
    long[] CourseIds, decimal DiscountPercent);
public record FeeSummary(long Total, long Discount, long Payable);

// Responses
public class Branch
{
    public long Id { get; set; }
    public int Code { get; set; }
    public string Name { get; set; } = "";
}

public class Course
{
    public long Id { get; set; }
    public long ProgramId { get; set; }
    public string Name { get; set; } = "";
    public long Fee { get; set; }
}

public class ProgramDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public List<Course> Courses { get; set; } = [];
}

public class StudentRow
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public long BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public long ProgramId { get; set; }
    public string ProgramName { get; set; } = "";
    public decimal DiscountPercent { get; set; }
    public long TotalFee { get; set; }
    public long DiscountAmount { get; set; }
    public long Payable { get; set; }
    public long Paid { get; set; }
    public long Due { get; set; }
}

public class StudentCourse
{
    public long CourseId { get; set; }
    public string CourseName { get; set; } = "";
    public long Fee { get; set; }
}

public class PaymentRow
{
    public long Id { get; set; }
    public string ReceiptNo { get; set; } = "";
    public long Amount { get; set; }
    public long BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public DateTime ReceivedAt { get; set; }
    public DateTime? ReversedAt { get; set; }
    public string? ReversalReason { get; set; }
}

public record StudentDetails(StudentRow Student, List<StudentCourse> Courses, List<PaymentRow> Payments);