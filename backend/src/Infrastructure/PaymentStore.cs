using Application;
using Dapper;
using Domain;
using Npgsql;

namespace Infrastructure;

public class PaymentStore(NpgsqlDataSource db) : IPaymentStore
{
    // Due = payable - payments that have not been reversed.
    private const string DueSql = """
        SELECT s.payable - COALESCE((SELECT SUM(p.amount) FROM payments p
                                     WHERE p.student_id = s.id
                                       AND NOT EXISTS (SELECT 1 FROM reversals r WHERE r.payment_id = p.id)), 0)::bigint
        FROM students s WHERE s.id = @studentId
        """;

    private class Counter
    {
        public int Code { get; set; }
        public int LastReceipt { get; set; }
    }

    private class PaymentRecord
    {
        public long Id { get; set; }
        public long StudentId { get; set; }
        public long BranchId { get; set; }
        public string ReceiptNo { get; set; } = "";
        public long Amount { get; set; }
        public DateTime ReceivedAt { get; set; }
    }

    public async Task<PaymentReceipt> TakeAsync(long studentId, NewPayment p)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            // 1. Lock the student. Other payments and reversals for this student wait here.
            //    Every check below is a new statement, so it sees everything committed before the lock.
            if (await conn.ExecuteScalarAsync<long?>(
                    "SELECT id FROM students WHERE id = @studentId FOR UPDATE", new { studentId }, tx) is null)
                throw new RuleException(ErrorKind.NotFound, "Student not found.");

            // 2. The same request sent again (double click, retry) returns the first result.
            var old = await conn.QuerySingleOrDefaultAsync<PaymentRecord>(
                """
                SELECT id, student_id AS StudentId, branch_id AS BranchId, receipt_no AS ReceiptNo,
                       amount, received_at AS ReceivedAt
                FROM payments WHERE idempotency_key = @IdempotencyKey
                """, new { p.IdempotencyKey }, tx);
            var due = await conn.ExecuteScalarAsync<long>(DueSql, new { studentId }, tx);
            if (old is not null)
            {
                if (old.StudentId != studentId)
                    throw new RuleException(ErrorKind.Conflict, "This request was already used for another payment.");
                await tx.CommitAsync();
                return new PaymentReceipt(old.Id, old.ReceiptNo, studentId, old.BranchId, old.Amount,
                    old.ReceivedAt, due, true);
            }

            // 3. Never take more than the due.
            Payments.EnsureAllowed(p.Amount, due);

            // 4. Next receipt number for the branch. The row lock keeps numbers in order, and a
            //    rollback undoes the increment, so there are no gaps and no repeats.
            var counter = await conn.QuerySingleOrDefaultAsync<Counter>(
                "UPDATE branches SET last_receipt = last_receipt + 1 WHERE id = @BranchId RETURNING code, last_receipt AS LastReceipt",
                new { p.BranchId }, tx)
                ?? throw new RuleException(ErrorKind.Invalid, "Branch not found.");
            var receiptNo = Payments.ReceiptNumber(counter.Code, counter.LastReceipt);

            // 5. Save.
            var id = await conn.ExecuteScalarAsync<long>(
                """
                INSERT INTO payments (student_id, branch_id, receipt_no, amount, received_at, idempotency_key)
                VALUES (@studentId, @BranchId, @receiptNo, @Amount, @ReceivedAtUtc, @IdempotencyKey)
                RETURNING id
                """, new { studentId, p.BranchId, receiptNo, p.Amount, p.ReceivedAtUtc, p.IdempotencyKey }, tx);
            await tx.CommitAsync();
            return new PaymentReceipt(id, receiptNo, studentId, p.BranchId, p.Amount, p.ReceivedAtUtc, due - p.Amount, false);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new RuleException(ErrorKind.Conflict, "This payment request was already used.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.CheckViolation)
        {
            throw new RuleException(ErrorKind.Conflict, "This branch has used all its receipt numbers.");
        }
    }

    public async Task<ReversalReceipt> ReverseAsync(long paymentId, string reason)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            var payment = await conn.QuerySingleOrDefaultAsync<PaymentRecord>(
                "SELECT id, student_id AS StudentId, receipt_no AS ReceiptNo, amount FROM payments WHERE id = @paymentId",
                new { paymentId }, tx)
                ?? throw new RuleException(ErrorKind.NotFound, "Payment not found.");
            var studentId = payment.StudentId;

            // Same lock as payments, so a reversal and a payment for one student never run together.
            await conn.ExecuteScalarAsync<long?>(
                "SELECT id FROM students WHERE id = @studentId FOR UPDATE", new { studentId }, tx);

            if (await conn.ExecuteScalarAsync<bool>(
                    "SELECT EXISTS (SELECT 1 FROM reversals WHERE payment_id = @paymentId)", new { paymentId }, tx))
                throw new RuleException(ErrorKind.Conflict, "This payment has already been reversed.");

            var reversedAt = await conn.ExecuteScalarAsync<DateTime>(
                "INSERT INTO reversals (payment_id, reason, reversed_at) VALUES (@paymentId, @reason, clock_timestamp()) RETURNING reversed_at",
                new { paymentId, reason }, tx);
            var due = await conn.ExecuteScalarAsync<long>(DueSql, new { studentId }, tx);
            await tx.CommitAsync();
            return new ReversalReceipt(paymentId, payment.ReceiptNo, studentId, payment.Amount, reason, reversedAt, due);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new RuleException(ErrorKind.Conflict, "This payment has already been reversed.");
        }
    }

    public async Task<CollectionData?> CollectionAsync(long branchId, DateTime fromUtc, DateTime toUtc)
    {
        await using var conn = await db.OpenConnectionAsync();
        // One snapshot, so payments and reversals in the report match each other.
        await using var tx = await conn.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);

        var branchName = await conn.ExecuteScalarAsync<string?>(
            "SELECT name FROM branches WHERE id = @branchId", new { branchId }, tx);
        if (branchName is null) return null;

        var payments = await conn.QueryAsync<CollectionPayment>(
            """
            SELECT p.receipt_no AS ReceiptNo, p.student_id AS StudentId, s.name AS StudentName,
                   p.amount, p.received_at AS ReceivedAt
            FROM payments p JOIN students s ON s.id = p.student_id
            WHERE p.branch_id = @branchId AND p.received_at >= @fromUtc AND p.received_at < @toUtc
            ORDER BY p.received_at, p.id
            """, new { branchId, fromUtc, toUtc }, tx);

        // A reversal belongs to the day it was made, in the branch of the original payment.
        var reversals = await conn.QueryAsync<CollectionReversal>(
            """
            SELECT p.receipt_no AS ReceiptNo, p.student_id AS StudentId, s.name AS StudentName,
                   p.amount, r.reason, r.reversed_at AS ReversedAt, p.received_at AS ReceivedAt
            FROM reversals r
            JOIN payments p ON p.id = r.payment_id
            JOIN students s ON s.id = p.student_id
            WHERE p.branch_id = @branchId AND r.reversed_at >= @fromUtc AND r.reversed_at < @toUtc
            ORDER BY r.reversed_at, r.id
            """, new { branchId, fromUtc, toUtc }, tx);

        var data = new CollectionData(branchName, payments.ToList(), reversals.ToList());
        await tx.CommitAsync();
        return data;
    }
}