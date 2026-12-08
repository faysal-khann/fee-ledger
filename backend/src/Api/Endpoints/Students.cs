using Dapper;
using Npgsql;

namespace Api.Endpoints;

public record Admit(long? BranchId, long? ProgramId, string? Name, string? Mobile,
    List<long>? CourseIds, decimal? DiscountPercent);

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

public static class Students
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

    public static void MapStudents(this WebApplication app)
    {
        app.MapPost("/students", async (Admit body, NpgsqlDataSource db) =>
        {
            var name = Errors.Required(body.Name, "Student name");
            var mobile = Errors.Required(body.Mobile, "Mobile number");
            if (mobile.Length != 11 || !mobile.StartsWith("01") || !mobile.All(char.IsAsciiDigit))
                throw Errors.BadRequest("Mobile number must be 11 digits starting with 01.");
            if (body.BranchId is null) throw Errors.BadRequest("Choose a branch.");
            if (body.ProgramId is null) throw Errors.BadRequest("Choose a program.");
            if (body.CourseIds is null || body.CourseIds.Count == 0)
                throw Errors.BadRequest("Choose at least one course.");
            var ids = body.CourseIds.Distinct().ToArray();
            if (ids.Length != body.CourseIds.Count)
                throw Errors.BadRequest("The same course was chosen twice.");
            var percent = body.DiscountPercent ?? 0m;

            await using var conn = await db.OpenConnectionAsync();
            await using var tx = await conn.BeginTransactionAsync();

            if (!await conn.ExecuteScalarAsync<bool>(
                    "SELECT EXISTS (SELECT 1 FROM branches WHERE id = @BranchId)", new { body.BranchId }, tx))
                throw Errors.BadRequest("Branch not found.");

            // FOR SHARE: a fee cannot change while this admission is being saved.
            var courses = (await conn.QueryAsync<StudentCourse>(
                """
                SELECT id AS CourseId, name AS CourseName, fee FROM courses
                WHERE program_id = @ProgramId AND id = ANY(@ids) ORDER BY id FOR SHARE
                """, new { body.ProgramId, ids }, tx)).ToList();
            if (courses.Count != ids.Length)
                throw Errors.BadRequest("A chosen course does not belong to this program.");

            var total = courses.Sum(c => c.Fee);
            var discount = Fees.Discount(total, percent);

            var studentId = await conn.ExecuteScalarAsync<long>(
                """
                INSERT INTO students (branch_id, program_id, name, mobile, discount_percent,
                                      total_fee, discount_amount, payable)
                VALUES (@BranchId, @ProgramId, @name, @mobile, @percent, @total, @discount, @payable)
                RETURNING id
                """,
                new { body.BranchId, body.ProgramId, name, mobile, percent, total, discount, payable = total - discount }, tx);

            foreach (var c in courses)
                await conn.ExecuteAsync(
                    "INSERT INTO student_courses (student_id, course_id, course_name, fee) VALUES (@studentId, @CourseId, @CourseName, @Fee)",
                    new { studentId, c.CourseId, c.CourseName, c.Fee }, tx);
            await tx.CommitAsync();

            return Results.Created($"/students/{studentId}", await Details(conn, studentId));
        });

        app.MapGet("/students", async (string? search, NpgsqlDataSource db) =>
        {
            await using var conn = await db.OpenConnectionAsync();
            var q = search?.Trim() ?? "";
            return Results.Ok(await conn.QueryAsync<StudentRow>(
                SelectStudents + """

                WHERE @q = '' OR strpos(lower(s.name), lower(@q)) > 0 OR strpos(s.mobile, @q) > 0
                ORDER BY s.id DESC
                """, new { q }));
        });

        app.MapGet("/students/{studentId:long}", async (long studentId, NpgsqlDataSource db) =>
        {
            await using var conn = await db.OpenConnectionAsync();
            return Results.Ok(await Details(conn, studentId));
        });
    }

    private static async Task<object> Details(NpgsqlConnection conn, long studentId)
    {
        // One snapshot, so the totals always match the payment list.
        await using var tx = await conn.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
        var student = await conn.QuerySingleOrDefaultAsync<StudentRow>(
            SelectStudents + "\nWHERE s.id = @studentId", new { studentId }, tx)
            ?? throw Errors.NotFound("Student not found.");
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
        var result = new { student, courses = courses.ToList(), payments = payments.ToList() };
        await tx.CommitAsync();
        return result;
    }
}