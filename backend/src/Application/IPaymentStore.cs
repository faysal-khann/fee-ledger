namespace Application;

public interface IPaymentStore
{
    /// <summary>Does the whole payment (lock, checks, receipt number, insert) in one transaction.</summary>
    Task<PaymentReceipt> TakeAsync(long studentId, NewPayment payment);

    Task<ReversalReceipt> ReverseAsync(long paymentId, string reason);

    /// <summary>Returns null if the branch does not exist. The range is [fromUtc, toUtc).</summary>
    Task<CollectionData?> CollectionAsync(long branchId, DateTime fromUtc, DateTime toUtc);
}