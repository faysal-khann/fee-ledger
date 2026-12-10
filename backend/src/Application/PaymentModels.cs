namespace Application;

// Requests
public record TakePayment(long? BranchId, long? Amount, string? ReceivedAt, Guid? IdempotencyKey);
public record ReversePayment(string? Reason);

// Validated data passed to the database
public record NewPayment(long BranchId, long Amount, DateTime ReceivedAtUtc, Guid IdempotencyKey);

// Responses
public record PaymentReceipt(long Id, string ReceiptNo, long StudentId, long BranchId, long Amount,
    DateTime ReceivedAt, long Due, bool Replayed);

public record ReversalReceipt(long PaymentId, string ReceiptNo, long StudentId, long Amount,
    string Reason, DateTime ReversedAt, long Due);

public class CollectionPayment
{
    public string ReceiptNo { get; set; } = "";
    public long StudentId { get; set; }
    public string StudentName { get; set; } = "";
    public long Amount { get; set; }
    public DateTime ReceivedAt { get; set; }
}

public class CollectionReversal
{
    public string ReceiptNo { get; set; } = "";
    public long StudentId { get; set; }
    public string StudentName { get; set; } = "";
    public long Amount { get; set; }
    public string Reason { get; set; } = "";
    public DateTime ReversedAt { get; set; }
    public DateTime ReceivedAt { get; set; }
}

public record CollectionData(string BranchName, List<CollectionPayment> Payments, List<CollectionReversal> Reversals);

public record CollectionReport(long BranchId, string BranchName, string Date,
    int PaymentsCount, long PaymentsTotal, int ReversalsCount, long ReversalsTotal, long NetCollection,
    List<CollectionPayment> Payments, List<CollectionReversal> Reversals);