using Domain;
using Xunit;

namespace Api.Tests;

public class DomainTests
{
    [Theory]
    [InlineData(175, 50, 88)]        // 87.5 goes up
    [InlineData(1, 50, 1)]           // 0.5 goes up
    [InlineData(18000, 15, 2700)]
    [InlineData(10000, 0, 0)]
    [InlineData(10000, 100, 10000)]
    [InlineData(999, 33.33, 333)]    // 332.9967 rounds to 333
    [InlineData(1, 49.99, 0)]        // 0.4999 rounds down
    [InlineData(12345, 12.5, 1543)]  // 1543.125 rounds down
    public void Discount_is_rounded_to_whole_taka_with_exact_halves_going_up(long total, double percent, long expected) =>
        Assert.Equal(expected, Fees.Discount(total, (decimal)percent));

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(10.123)]
    public void Discount_outside_0_to_100_or_with_more_than_2_decimals_is_refused(double percent)
    {
        var error = Assert.Throws<RuleException>(() => Fees.Discount(1000, (decimal)percent));
        Assert.Equal(ErrorKind.Invalid, error.Kind);
    }

    [Fact]
    public void Receipt_number_is_the_branch_code_then_the_serial()
    {
        Assert.Equal("0020000001", Payments.ReceiptNumber(2, 1));
        Assert.Equal("0010000015", Payments.ReceiptNumber(1, 15));
        Assert.Equal("9999999999", Payments.ReceiptNumber(999, 9_999_999));
    }

    [Fact]
    public void Receipt_number_out_of_range_is_refused()
    {
        Assert.Throws<RuleException>(() => Payments.ReceiptNumber(1, 10_000_000));
        Assert.Throws<RuleException>(() => Payments.ReceiptNumber(1000, 1));
        Assert.Throws<RuleException>(() => Payments.ReceiptNumber(0, 1));
    }

    [Fact]
    public void A_payment_above_the_due_is_refused_but_exactly_the_due_is_fine()
    {
        var error = Assert.Throws<RuleException>(() => Payments.EnsureAllowed(101, 100));
        Assert.Equal(ErrorKind.NotAllowed, error.Kind);
        Payments.EnsureAllowed(100, 100);
        Assert.Throws<RuleException>(() => Payments.EnsureAllowed(0, 100));
    }

    [Fact]
    public void A_Bangladesh_day_runs_from_18_00_UTC_to_18_00_UTC()
    {
        var (from, to) = BangladeshTime.DayRange(new DateOnly(2026, 12, 9));
        Assert.Equal(new DateTime(2026, 12, 8, 18, 0, 0, DateTimeKind.Utc), from);
        Assert.Equal(new DateTime(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc), to);
    }

    [Theory]
    [InlineData("2026-12-10T10:30:00+06:00")]
    [InlineData("2026-12-10T04:30:00Z")]
    [InlineData("2026-12-10T10:30:00")] // no zone: Bangladesh time, whatever the server's timezone is
    public void Times_are_converted_to_UTC_using_Bangladesh_time_when_no_zone_is_given(string text) =>
        Assert.Equal(new DateTime(2026, 12, 10, 4, 30, 0, DateTimeKind.Utc), BangladeshTime.ParseToUtc(text));

    [Fact]
    public void A_time_that_is_not_a_date_is_refused()
    {
        var error = Assert.Throws<RuleException>(() => BangladeshTime.ParseToUtc("yesterday-ish"));
        Assert.Equal(ErrorKind.Invalid, error.Kind);
    }
}