using HashForge.Mining.History;
using HashForge.Mining.Statistics;
using HashForge.Web.Services;
using HashForge.Web.Widgets;
using static HashForge.Web.UnitTests.WidgetTestData;

namespace HashForge.Web.UnitTests;

public sealed class PoolWidgetTests
{
    private readonly IPoolOverview _overview = Substitute.For<IPoolOverview>();
    private readonly IBlockRepository _blocks = Substitute.For<IBlockRepository>();

    private async Task<FourStatsResponse> ReadAsync() =>
        Assert.IsType<FourStatsResponse>(await new PoolWidget(_overview, _blocks).ReadAsync(CancellationToken.None));

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_SeveralPoolsAreRunning_THEN_TheirFiguresAreTakenTogether()
    {
        _overview.GetPools().Returns([Pool("solo", 100e12, 2), Pool("pplns", 8.7e12, 1)]);
        _overview.GetBestShare().Returns(new BestShare(3.96e8, "addr.rig", Now));
        _blocks.CountFoundAsync(Arg.Any<CancellationToken>()).Returns(1234);

        var widget = await ReadAsync();

        Assert.Equal(
            [
                new FourStatsItem("Hashrate", "109", "TH/s"),
                new FourStatsItem("Workers", "3"),
                new FourStatsItem("Best share", "396", "M"),
                new FourStatsItem("Blocks found", "1,234"),
            ],
            widget.Items);
    }

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_NothingHasBeenMined_THEN_ShowsZeroAndADash()
    {
        _overview.GetPools().Returns([]);

        var widget = await ReadAsync();

        Assert.Equal(new FourStatsItem("Hashrate", "0", "H/s"), widget.Items[0]);
        Assert.Equal(new FourStatsItem("Workers", "0"), widget.Items[1]);
        Assert.Equal(new FourStatsItem("Best share", "–"), widget.Items[2]);
        Assert.Equal(new FourStatsItem("Blocks found", "0"), widget.Items[3]);
    }
}
