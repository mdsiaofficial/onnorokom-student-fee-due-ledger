using FluentValidation.TestHelper;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Requests;
using StudentFeeLedger.Api.Validation;
using Xunit;

namespace StudentFeeLedger.Tests;

public class FeeCalculatorTests
{
    [Theory]
    [InlineData(175, "50", 88)]        // 87.5 rounds up
    [InlineData(1000, "0", 0)]
    [InlineData(1000, "100", 1000)]
    [InlineData(10000, "15", 1500)]
    [InlineData(1000, "12.34", 123)]   // 123.4
    [InlineData(1001, "12.34", 124)]   // 123.5234
    [InlineData(1, "50", 1)]           // 0.5 rounds up
    [InlineData(3, "10", 0)]           // 0.3
    [InlineData(99999, "33.33", 33330)] // 33329.6667
    [InlineData(25, "0.01", 0)]        // 0.0025
    [InlineData(5000, "0.01", 1)]      // 0.5
    [InlineData(100_000_000, "99.99", 99_990_000)]
    public void Discount_RoundsHalfUp(long totalFee, string percent, long expected)
    {
        Assert.Equal(expected, FeeCalculator.Discount(totalFee, decimal.Parse(percent)));
    }

    [Fact]
    public void SplitDiscount_LargestRemainder_SumsToTotal()
    {
        Assert.Equal([17L, 33L, 50L], FeeCalculator.SplitDiscount([100, 200, 300], 100));
    }

    [Fact]
    public void SplitDiscount_TiesGoToEarlierCourse()
    {
        Assert.Equal([1L, 0L, 0L], FeeCalculator.SplitDiscount([1, 1, 1], 1));
        Assert.Equal([1L, 1L, 0L], FeeCalculator.SplitDiscount([1, 1, 1], 2));
    }

    [Fact]
    public void SplitDiscount_RandomInputs_AlwaysSumExactlyAndStayWithinFee()
    {
        var random = new Random(42);
        for (var i = 0; i < 2000; i++)
        {
            var fees = Enumerable.Range(0, random.Next(1, 8)).Select(_ => (long)random.Next(1, 50_000)).ToList();
            var pct = random.Next(0, 10001) / 100m;
            var total = FeeCalculator.Discount(fees.Sum(), pct);

            var shares = FeeCalculator.SplitDiscount(fees, total);

            Assert.Equal(total, shares.Sum());
            for (var c = 0; c < fees.Count; c++)
            {
                Assert.InRange(shares[c], 0, fees[c]);
            }
        }
    }

    [Theory]
    [InlineData("0", true)]
    [InlineData("100", true)]
    [InlineData("12.34", true)]
    [InlineData("0.01", true)]
    [InlineData("12.340", true)]
    [InlineData("12.345", false)]
    [InlineData("0.001", false)]
    [InlineData("-0.01", false)]
    [InlineData("-1", false)]
    [InlineData("100.01", false)]
    [InlineData("101", false)]
    public void IsValidPercent_EnforcesRangeAndTwoDecimals(string percent, bool expected)
    {
        Assert.Equal(expected, FeeCalculator.IsValidPercent(decimal.Parse(percent)));
    }

    [Theory]
    [InlineData("12.345")]
    [InlineData("-5")]
    [InlineData("100.5")]
    public void StudentRequestValidator_RejectsBadDiscountPercent(string percent)
    {
        var request = new CreateStudentRequest("Rahim", "01712345678", Guid.NewGuid(), Guid.NewGuid(), [Guid.NewGuid()], decimal.Parse(percent));

        new CreateStudentRequestValidator().TestValidate(request)
            .ShouldHaveValidationErrorFor(x => x.DiscountPercent).WithErrorCode("INVALID_DISCOUNT_PERCENT");
    }

    [Fact]
    public void Discount_InvalidPercent_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FeeCalculator.Discount(1000, 12.345m));
    }
}
