namespace StudentFeeLedger.Api.Application.Services;

/// <summary>Pure integer money math (whole BDT). No floating point anywhere.</summary>
public static class FeeCalculator
{
    public static bool IsValidPercent(decimal percent) =>
        percent >= 0 && percent <= 100 && decimal.Round(percent, 2) == percent;

    /// <summary>round-half-up(totalFee * percent / 100) using integer arithmetic only.</summary>
    public static long Discount(long totalFee, decimal percent)
    {
        if (!IsValidPercent(percent))
        {
            throw new ArgumentOutOfRangeException(nameof(percent), "Percent must be 0..100 with at most 2 decimals.");
        }

        var hundredths = (long)(percent * 100m);
        return (totalFee * hundredths + 5000) / 10000;
    }

    /// <summary>
    /// Splits one already-rounded discount across courses (largest remainder) so shares sum exactly to
    /// <paramref name="totalDiscount"/>. Ties go to the earlier course, so the result is deterministic.
    /// </summary>
    public static long[] SplitDiscount(IReadOnlyList<long> fees, long totalDiscount)
    {
        var totalFee = fees.Sum();
        var shares = new long[fees.Count];
        if (totalFee == 0 || totalDiscount == 0)
        {
            return shares;
        }

        var remainders = new long[fees.Count];
        for (var i = 0; i < fees.Count; i++)
        {
            var product = (Int128)totalDiscount * fees[i];
            shares[i] = (long)(product / totalFee);
            remainders[i] = (long)(product % totalFee);
        }

        var leftover = totalDiscount - shares.Sum();
        foreach (var i in Enumerable.Range(0, fees.Count).OrderByDescending(i => remainders[i]).ThenBy(i => i).Take(checked((int)leftover)))
        {
            shares[i]++;
        }

        return shares;
    }
}
