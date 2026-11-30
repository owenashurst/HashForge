using System.Net;
using HashForge.Domain;
using HashForge.Mining.Statistics;
using HashForge.Stratum.Sessions;
using HashForge.Web.Services;

namespace HashForge.Web.UnitTests;

public sealed class MinerDetailsReaderTests
{
    private const string Alice = "bc1qalicealicealice";
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly IStatisticsReader _statistics = Substitute.For<IStatisticsReader>();
    private readonly IConnectedMiners _connected = Substitute.For<IConnectedMiners>();
    private readonly MinerDetailsReader _reader;

    public MinerDetailsReaderTests()
    {
        _connected.GetSessions().Returns([]);
        _statistics.GetMiner("solo", Alice).Returns(new MinerSnapshot(Alice, Stats(), [new WorkerSnapshot("rig1", Stats()), new WorkerSnapshot("rig2", Stats())]));
        _reader = new MinerDetailsReader(_statistics, _connected);
    }

    private static StatsSnapshot Stats() => new(1, 0, new Dictionary<ShareOutcome, long>(), 0, 0, 0, 0, 0, 0, null, null);

    private static SessionInfo Session(string pool, string? address, double difficulty, DateTimeOffset connectedAt, params string[] workers) =>
        new("01", pool, IPAddress.Loopback, address, workers, difficulty, 0, 0, connectedAt);

    [Fact]
    public void GIVEN_Find_WHEN_TheAddressHasNoShares_THEN_ReturnsNull()
    {
        Assert.Null(_reader.Find("solo", "bc1qnobodynobodynobody"));
    }

    [Fact]
    public void GIVEN_Find_WHEN_OnlyOneWorkerIsConnected_THEN_OnlyThatWorkerHasAConnection()
    {
        _connected.GetSessions().Returns([Session("solo", Alice, 2048, Now.AddMinutes(-4), "rig2")]);

        var miner = _reader.Find("solo", Alice)!;

        Assert.Equal((null, null, 0), (miner.Workers[0].Difficulty, miner.Workers[0].ConnectedAt, miner.Workers[0].Connections));
        Assert.Equal((2048, Now.AddMinutes(-4), 1), (miner.Workers[1].Difficulty, miner.Workers[1].ConnectedAt, miner.Workers[1].Connections));
    }

    [Fact]
    public void GIVEN_Find_WHEN_AWorkerHasSeveralConnections_THEN_ItIsDescribedByTheOneOpenLongest()
    {
        _connected.GetSessions().Returns(
        [
            Session("solo", Alice, 512, Now.AddMinutes(-1), "rig1"),
            Session("solo", Alice, 4096, Now.AddHours(-2), "rig1"),
        ]);

        var worker = _reader.Find("solo", Alice)!.Workers[0];

        Assert.Equal((4096, Now.AddHours(-2), 2), (worker.Difficulty, worker.ConnectedAt, worker.Connections));
    }

    [Fact]
    public void GIVEN_Find_WHEN_OneConnectionCarriesSeveralWorkers_THEN_EachOfThemIsConnected()
    {
        _connected.GetSessions().Returns([Session("solo", Alice, 1024, Now, "rig1", "rig2")]);

        Assert.All(_reader.Find("solo", Alice)!.Workers, worker => Assert.Equal(1024, worker.Difficulty));
    }

    [Theory]
    [InlineData("pplns", Alice)]
    [InlineData("solo", "bc1qbobbobbobbobbob")]
    [InlineData("solo", null)]
    public void GIVEN_Find_WHEN_AConnectionIsForAnotherPoolOrAddress_THEN_ItIsNotCounted(string pool, string? address)
    {
        _connected.GetSessions().Returns([Session(pool, address, 1024, Now, "rig1")]);

        Assert.Equal(0, _reader.Find("solo", Alice)!.Workers[0].Connections);
    }

    [Fact]
    public void GIVEN_Find_WHEN_ThePoolNameDiffersOnlyInCase_THEN_TheConnectionIsStillFound()
    {
        _statistics.GetMiner("SOLO", Alice).Returns(new MinerSnapshot(Alice, Stats(), [new WorkerSnapshot("rig1", Stats())]));
        _connected.GetSessions().Returns([Session("solo", Alice, 1024, Now, "rig1")]);

        Assert.Equal(1, _reader.Find("SOLO", Alice)!.Workers[0].Connections);
    }
}
