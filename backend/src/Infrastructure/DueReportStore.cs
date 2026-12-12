using Application;
using Dapper;
using Npgsql;

namespace Infrastructure;

public class DueReportStore(NpgsqlDataSource db) : IDueReportStore
{
    // Due = payable minus payments that have not been reversed, summed per program.
    private const string DueByProgramSql = """
        SELECT p.id AS ProgramId, p.name AS ProgramName,
               COUNT(*) AS Students,
               COUNT(*) FILTER (WHERE s.payable > paid.amount) AS StudentsWithDue,
               SUM(s.payable)::bigint AS Payable,
               SUM(paid.amount)::bigint AS Paid,
               SUM(s.payable - paid.amount)::bigint AS Due
        FROM students s
        JOIN programs p ON p.id = s.program_id
        CROSS JOIN LATERAL (
            SELECT COALESCE(SUM(pay.amount), 0)::bigint AS amount
            FROM payments pay
            WHERE pay.student_id = s.id
              AND NOT EXISTS (SELECT 1 FROM reversals r WHERE r.payment_id = pay.id)
        ) paid
        WHERE s.branch_id = @branchId
        GROUP BY p.id, p.name
        ORDER BY p.name
        """;

    public async Task<DueData?> DueByProgramAsync(long branchId)
    {
        await using var conn = await db.OpenConnectionAsync();
        // One snapshot, so the branch name and the totals match.
        await using var tx = await conn.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
        var name = await conn.ExecuteScalarAsync<string?>(
            "SELECT name FROM branches WHERE id = @branchId", new { branchId }, tx);
        if (name is null) return null;

        var rows = await conn.QueryAsync<DueByProgram>(DueByProgramSql, new { branchId }, tx);
        var data = new DueData(name, rows.ToList());
        await tx.CommitAsync();
        return data;
    }
}