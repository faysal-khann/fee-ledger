namespace Domain;

public static class Payments
{
    public static void EnsureAllowed(long amount, long due)
    {
        if (amount <= 0)
            throw new RuleException(ErrorKind.Invalid, "Amount must be more than 0.");
        if (amount > due)
            throw new RuleException(ErrorKind.NotAllowed, $"Amount is more than the due ({due} taka).");
    }

    /// <summary>10 digits: 3 for the branch code, 7 for the branch's serial number.</summary>
    public static string ReceiptNumber(int branchCode, int serial)
    {
        if (branchCode is < 1 or > 999 || serial is < 1 or > 9_999_999)
            throw new RuleException(ErrorKind.Conflict, "Receipt number is out of range.");
        return $"{branchCode:D3}{serial:D7}";
    }
}