using Application;
using Dapper;
using Domain;
using Npgsql;

namespace Infrastructure;

public class StudentStore(NpgsqlDataSource db) : IStudentStore
{
    // Paid = sum of payments that have not been reversed.
    private const string SelectStudents = """
        SELECT s.id, s.name, s.mobile,
               s.branch_id AS BranchId, b.name AS BranchName,
               s.program_id AS ProgramId, p.name AS ProgramName,
               s.discount_percent AS DiscountPercent, s.total_fee AS TotalFee,
               s.discount_amount AS DiscountAmount, s.payable,
               paid.amount AS Paid, s.payable - paid.amount AS Due
        FROM students s
        JOIN branches b ON b.id = s.branch_id
        JOIN programs p ON p.id = s.program_id
        CROSS JOIN LATERAL (
            SELECT COALESCE(SUM(pay.amount), 0)::bigint AS amount
            FROM payments pay
            WHERE pay.student_id = s.id
              AND NOT EXISTS (SELECT 1 FROM reversals r WHERE r.payment_id = pay.id)
        ) paid
        """;

    public async Task<long> AdmitAsync(NewStudent student, Func<List<StudentCourse>, FeeSummary> calculate)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        if (!await conn.ExecuteScalarAsync<bool>(
                "SELECT EXISTS (SELECT 1 FROM branches WHERE id = @BranchId)", new { student.BranchId }, tx))
            throw new RuleException(ErrorKind.Invalid, "Branch not found.");

        // FOR SHARE: a fee cannot change while this admission is being saved.
        var courses = (await conn.QueryAsync<StudentCourse>(
            """
            SELECT id AS CourseId, name AS CourseName, fee FROM courses
            WHERE program_id = @ProgramId AND id = ANY(@CourseIds) ORDER BY id FOR SHARE
            """, new { student.ProgramId, student.CourseIds }, tx)).ToList();
        if (courses.Count != student.CourseIds.Length)
            throw new RuleException(ErrorKind.Invalid, "A chosen course does not belong to this program.");

        var fees = calculate(courses);

        var studentId = await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO students (branch_id, program_id, name, mobile, discount_percent,
                                  total_fee, discount_amount, payable)
            VALUES (@BranchId, @ProgramId, @Name, @Mobile, @DiscountPercent, @Total, @Discount, @Payable)
            RETURNING id
            """,
            new
            {
                student.BranchId,
                student.ProgramId,
                student.Name,
                student.Mobile,
                student.DiscountPercent,
                fees.Total,
                fees.Discount,
                fees.Payable
            }, tx);

        foreach (var c in courses)
            await conn.ExecuteAsync(
                "INSERT INTO student_courses (student_id, course_id, course_name, fee) VALUES (@studentId, @CourseId, @CourseName, @Fee)",
                new { studentId, c.CourseId, c.CourseName, c.Fee }, tx);
        await tx.CommitAsync();
        return studentId;
    }

    public async Task<List<StudentRow>> SearchAsync(string search)
    {
        await using var conn = await db.OpenConnectionAsync();
        return (await conn.QueryAsync<StudentRow>(
            SelectStudents + """

            WHERE @q = '' OR strpos(lower(s.name), lower(@q)) > 0 OR strpos(s.mobile, @q) > 0
            ORDER BY s.id DESC
            """, new { q = search })).ToList();
    }

    public async Task<StudentDetails?> FindAsync(long studentId)
    {
        await using var conn = await db.OpenConnectionAsync();
        // One snapshot, so the totals always match the payment list.
        await using var tx = await conn.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
        var student = await conn.QuerySingleOrDefaultAsync<StudentRow>(
            SelectStudents + "\nWHERE s.id = @studentId", new { studentId }, tx);
        if (student is null) return null;

        var courses = await conn.QueryAsync<StudentCourse>(
            "SELECT course_id AS CourseId, course_name AS CourseName, fee FROM student_courses WHERE student_id = @studentId ORDER BY course_id",
            new { studentId }, tx);
        var payments = await conn.QueryAsync<PaymentRow>(
            """
            SELECT p.id, p.receipt_no AS ReceiptNo, p.amount, p.branch_id AS BranchId, b.name AS BranchName,
                   p.received_at AS ReceivedAt, r.reversed_at AS ReversedAt, r.reason AS ReversalReason
            FROM payments p
            JOIN branches b ON b.id = p.branch_id
            LEFT JOIN reversals r ON r.payment_id = p.id
            WHERE p.student_id = @studentId
            ORDER BY p.received_at, p.id
            """, new { studentId }, tx);
        var result = new StudentDetails(student, courses.ToList(), payments.ToList());
        await tx.CommitAsync();
        return result;
    }
}