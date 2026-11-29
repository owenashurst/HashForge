namespace HashForge.Domain.UnitTests;

public sealed class BlockOddsTests
{
    // One difficulty-1 share a second: a hashrate that meets a difficulty of N once every N seconds on average.
    private const double OneDifficultyPerSecond = WorkMath.HashesPerDifficulty;

    [Fact]
    public void GIVEN_ExpectedSeconds_WHEN_HashrateFindsOneDifficultyASecond_THEN_WaitEqualsTheNetworkDifficulty()
    {
        Assert.Equal(600d, BlockOdds.ExpectedSeconds(OneDifficultyPerSecond, 600)!.Value, precision: 9);
    }

    [Fact]
    public void GIVEN_ExpectedSeconds_WHEN_HashrateDoubles_THEN_WaitHalves()
    {
        Assert.Equal(300d, BlockOdds.ExpectedSeconds(2 * OneDifficultyPerSecond, 600)!.Value, precision: 9);
    }

    [Theory]
    [InlineData(0, 600)]
    [InlineData(-1, 600)]
    [InlineData(double.NaN, 600)]
    [InlineData(double.PositiveInfinity, 600)]
    [InlineData(1e12, 0)]
    [InlineData(1e12, -5)]
    [InlineData(1e12, double.NaN)]
    public void GIVEN_BlockOdds_WHEN_HashrateOrDifficultyIsUnknown_THEN_NoOddsAreGiven(double hashrate, double difficulty)
    {
        Assert.Null(BlockOdds.ExpectedSeconds(hashrate, difficulty));
        Assert.Null(BlockOdds.ChancePerBlock(hashrate, difficulty));
        Assert.Null(BlockOdds.ChanceWithin(hashrate, difficulty, TimeSpan.FromDays(1)));
    }

    [Fact]
    public void GIVEN_ChanceWithin_WHEN_PeriodEqualsTheAverageWait_THEN_ChanceIsOneMinusOneOverE()
    {
        var chance = BlockOdds.ChanceWithin(OneDifficultyPerSecond, 600, TimeSpan.FromSeconds(600));

        Assert.Equal(1 - (1 / Math.E), chance!.Value, precision: 12);
    }

    [Fact]
    public void GIVEN_ChanceWithin_WHEN_WaitIsFarLongerThanThePeriod_THEN_TinyChanceIsNotRoundedAway()
    {
        // A wait of a trillion seconds: the chance in one second is a trillionth, which 1 - exp(-x) would lose precision on.
        var chance = BlockOdds.ChanceWithin(OneDifficultyPerSecond, 1e12, TimeSpan.FromSeconds(1));

        Assert.InRange(chance!.Value / 1e-12, 1 - 1e-9, 1 + 1e-9);
    }

    [Fact]
    public void GIVEN_ChanceWithin_WHEN_PeriodIsZeroOrNegative_THEN_ChanceIsZeroOrUnknown()
    {
        Assert.Equal(0d, BlockOdds.ChanceWithin(OneDifficultyPerSecond, 600, TimeSpan.Zero));
        Assert.Null(BlockOdds.ChanceWithin(OneDifficultyPerSecond, 600, TimeSpan.FromSeconds(-1)));
    }

    [Fact]
    public void GIVEN_ChanceWithin_WHEN_PeriodGrows_THEN_ChanceApproachesButNeverPassesCertainty()
    {
        var chance = BlockOdds.ChanceWithin(OneDifficultyPerSecond, 600, TimeSpan.FromDays(365));

        Assert.InRange(chance!.Value, 0.999999, 1);
    }

    [Fact]
    public void GIVEN_ChancePerBlock_WHEN_HashrateIsATenthOfTheNetwork_THEN_ChanceIsOneInTen()
    {
        // The whole network finds a block in the target time, so a tenth of it takes ten times as long.
        var difficulty = BlockOdds.TargetBlockSeconds * 10;

        Assert.Equal(0.1, BlockOdds.ChancePerBlock(OneDifficultyPerSecond, difficulty)!.Value, precision: 12);
    }

    [Fact]
    public void GIVEN_ChancePerBlock_WHEN_HashrateOutpacesTheNetwork_THEN_ChanceIsCappedAtCertainty()
    {
        Assert.Equal(1d, BlockOdds.ChancePerBlock(OneDifficultyPerSecond, 1));
    }
}
