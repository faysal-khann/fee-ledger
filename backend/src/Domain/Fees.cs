namespace Domain;

public static class Fees
{
    public const long MaxFee = 1_000_000_000;

    public static long Validate(long? fee)
    {
        if (fee is null or < 0 or > MaxFee)
            throw new RuleException(ErrorKind.Invalid, $"Fee must be a whole taka amount from 0 to {MaxFee}.");
        return fee.Value;
    }

    /// <summary>Discount on the total fee, rounded to whole taka. Exactly .5 goes up.</summary>
    public static long Discount(long totalFee, decimal percent)
    {
        if (percent < 0 || percent > 100 || decimal.Round(percent, 2) != percent)
            throw new RuleException(ErrorKind.Invalid, "Discount must be from 0 to 100 with at most 2 decimal places.");
        return (long)Math.Round(totalFee * percent / 100m, 0, MidpointRounding.AwayFromZero);
    }
}