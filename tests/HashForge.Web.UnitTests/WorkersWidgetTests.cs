using HashForge.Mining.Statistics;
using HashForge.Web.Services;
using HashForge.Web.Widgets;
using static HashForge.Web.UnitTests.WidgetTestData;

namespace HashForge.Web.UnitTests;

public sealed class WorkersWidgetTests
{
    private const string Alice = "bc1qalicealicealice111111";
    private const string Bob = "bc1qbobbobbobbobbob222222";

    private readonly IPoolOverview _overview = Substitute.For<IPoolOverview>();
    private readonly IStatisticsReader _statistics = Substitute.For<IStatisticsReader>();

    public WorkersWidgetTests()
    {
        _overview.GetPools().Returns([Pool("solo"), Pool("pplns")]);
        _statistics.GetMiners(Arg.Any<string>()).Returns([]);
    }

    private async Task<ListResponse> ReadAsync() =>
        Assert.IsType<ListResponse>(await new WorkersWidget(_overview, _statistics).ReadAsync(CancellationToken.None));

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_NoOneHasMined_THEN_ListIsEmptyWithAMessage()
    {
        var widget = await ReadAsync();

        Assert.Empty(widget.Items);
        Assert.Equal("No miners yet", widget.NoItemsText);
    }

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_ThereAreMoreThanThreeWorkers_THEN_TheThreeFastestAreListed()
    {
        _statistics.GetMiners("solo").Returns([Miner(
            Alice,
            new("slow", Stats(1e12, 2.1e6)),
            new("fast", Stats(104.6e12, 3.96e8)),
            new("middle", Stats(3.1e12, 1.24e7)),
            new("slowest", Stats(0.5e12, 9e9)))]);

        var widget = await ReadAsync();

        Assert.Equal(
            [
                new ListItem(Text: "105 TH/s · best 396 M", Subtext: "fast"),
                new ListItem(Text: "3.1 TH/s · best 12.4 M", Subtext: "middle"),
                new ListItem(Text: "1 TH/s · best 2.1 M", Subtext: "slow"),
            ],
            widget.Items);
    }

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_AWorkerIsOnTwoPools_THEN_ItIsListedOnceWithBothAddedUp()
    {
        _statistics.GetMiners("solo").Returns([Miner(Alice, new WorkerSnapshot("rig", Stats(1e12, 5e6)))]);
        _statistics.GetMiners("pplns").Returns([Miner(Alice, new WorkerSnapshot("rig", Stats(2e12, 4e6)))]);

        var widget = await ReadAsync();

        Assert.Equal(new ListItem(Text: "3 TH/s · best 5 M", Subtext: "rig"), Assert.Single(widget.Items));
    }

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_TwoAddressesUseTheSameWorkerName_THEN_EachIsToldApartByItsAddress()
    {
        _statistics.GetMiners("solo").Returns(
        [
            Miner(Alice, new WorkerSnapshot("rig", Stats(2e12))),
            Miner(Bob, new WorkerSnapshot("rig", Stats(1e12))),
        ]);

        var widget = await ReadAsync();

        Assert.Equal(["rig (111111)", "rig (222222)"], widget.Items.Select(i => i.Subtext));
    }

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_WorkersHaveStopped_THEN_TheMostRecentlyHeardFromComesFirst()
    {
        _statistics.GetMiners("solo").Returns([Miner(
            Alice,
            new("long-gone", Stats(lastShareAt: Now.AddDays(-9))),
            new("just-stopped", Stats(lastShareAt: Now.AddMinutes(-10))),
            new("working", Stats(1e12, lastShareAt: Now)),
            new("yesterday", Stats(lastShareAt: Now.AddDays(-1))))]);

        var widget = await ReadAsync();

        Assert.Equal(["working", "just-stopped", "yesterday"], widget.Items.Select(i => i.Subtext));
    }

    [Fact]
    public async Task GIVEN_ReadAsync_WHEN_AWorkerHasNoBestShare_THEN_OnlyItsHashrateIsShown()
    {
        _statistics.GetMiners("solo").Returns([Miner(Alice, new WorkerSnapshot("new", Stats(1.5e12)))]);

        var widget = await ReadAsync();

        Assert.Equal("1.5 TH/s", Assert.Single(widget.Items).Text);
    }
}
