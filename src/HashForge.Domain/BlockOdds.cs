namespace HashForge.Domain;

/// <summary>
/// The odds of finding a block. Every hash is an independent try, so blocks arrive at random at a steady
/// average rate: the wait for one has no memory, and work already done brings the next no nearer.
/// </summary>
public static class BlockOdds
{
    /// <summary>The time between blocks that the network's difficulty is set to keep to.</summary>
    public const double TargetBlockSeconds = 600;

    /// <summary>
    /// How long a hashrate takes, on average, to find a block at a network difficulty, in seconds. Null when
    /// either is unknown or zero, since no time can then be given. Seconds, not a time span, because a small
    /// miner's wait runs to more years than a time span can hold.
    /// </summary>
    public static double? ExpectedSeconds(double hashrate, double networkDifficulty)
    {
        if (!double.IsFinite(hashrate) || !double.IsFinite(networkDifficulty) || hashrate <= 0 || networkDifficulty <= 0)
        {
            return null;
        }

        return networkDifficulty * WorkMath.HashesPerDifficulty / hashrate;
    }

    /// <summary>
    /// The chance, from 0 to 1, that any one block on the network is found by this hashrate: its share of
    /// all the mining there is, taking the network to be finding blocks at the pace it aims for.
    /// </summary>
    public static double? ChancePerBlock(double hashrate, double networkDifficulty) =>
        ExpectedSeconds(hashrate, networkDifficulty) is { } expected ? Math.Min(1, TargetBlockSeconds / expected) : null;

    /// <summary>The chance, from 0 to 1, of finding at least one block within a period; null when it cannot be worked out.</summary>
    public static double? ChanceWithin(double hashrate, double networkDifficulty, TimeSpan period)
    {
        if (ExpectedSeconds(hashrate, networkDifficulty) is not { } expected || period < TimeSpan.Zero)
        {
            return null;
        }

        return OneMinusExp(period.TotalSeconds / expected);
    }

    /// <summary>
    /// 1 - e^-x for x of zero or more. The usual chance is tiny, and worked out as written it would be lost
    /// to rounding, so small values are summed from the series instead, whose terms shrink too fast for the
    /// ones left out to matter.
    /// </summary>
    private static double OneMinusExp(double x)
    {
        const double SeriesBelow = 1e-4;
        return x < SeriesBelow ? x * (1 - (x / 2 * (1 - (x / 3)))) : 1 - Math.Exp(-x);
    }
}
