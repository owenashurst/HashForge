using HashForge.Mining.Network;
using HashForge.Web.Services;
using HashForge.Web.Widgets;
using static HashForge.Web.UnitTests.WidgetTestData;

namespace HashForge.Web.UnitTests;

public sealed class ChanceWidgetTests
{
    private readonly IPoolOverview _overview = Substitute.For<IPoolOverview>();
    private readonly INetworkDifficulty _difficulty = Substitute.For<INetworkDifficulty>();

    private async Task<ThreeStatsResponse> ReadAsync() =>
        Assert.IsType<ThreeStatsResponse>(await new ChanceWidget(_overview, _difficulty).ReadAsync(CancellationToken.None));

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_PoolsAreHashing_THEN_GivesTheChanceForTheirHashrateTogether()
    {
        _overview.GetPools().Returns([Pool("solo", 100e12), Pool("pplns", 8.7e12)]);
        _difficulty.Current.Returns(1.5227e14);

        var widget = await ReadAsync();

        Assert.Equal(
            [
                new ThreeStatsItem("calendar", "Per day", "1 in 69.6K"),
                new ThreeStatsItem("calendar-event", "30 days", "1 in 2,320"),
                new ThreeStatsItem("calendar-stats", "Per year", "1 in 191"),
            ],
            widget.Items);
    }

    [Theory]
    [InlineData(0, 1.5e14)]
    [InlineData(1e14, 0)]
    public async Task GIVEN_ReadAsync_WHEN_NothingIsHashingOrTheDifficultyIsUnknown_THEN_ShowsDashes(double hashrate, double difficulty)
    {
        _overview.GetPools().Returns([Pool("solo", hashrate)]);
        _difficulty.Current.Returns(difficulty);

        var widget = await ReadAsync();

        Assert.All(widget.Items, item => Assert.Equal("–", item.Text));
    }
}
