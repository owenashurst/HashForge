using HashForge.Domain;
using HashForge.Mining.Network;
using HashForge.Mining.Notifications;
using HashForge.Mining.Statistics;
using Microsoft.Extensions.Options;

namespace HashForge.Mining.UnitTests.Notifications;

public sealed class PoolEventNotifierTests
{
    private const string Alice = "alice-address-0001";
    private const string Bob = "bob-address-000002";

    private readonly INotificationOutbox _outbox = Substitute.For<INotificationOutbox>();
    private readonly NetworkStatsStore _networkStats = new();
    private readonly NotificationOptions _options = new();

    public PoolEventNotifierTests() =>
        _networkStats.Update(new NetworkStats("main", 1, 1, 1_000_000, 0, "00", false, 1, true, 0, TestData.Now));

    private PoolEventNotifier Notifier() => new(_outbox, TestData.DifficultyFrom(_networkStats), Options.Create(_options));

    private static ShareResult ShareFrom(string address, string workerName = "rig", string pool = "pplns", double actual = 150, int seconds = 0) =>
        TestData.Share(pool, new WorkerIdentity(address, workerName), actual: actual, timestamp: TestData.Now.AddSeconds(seconds));

    [Fact]
    public void GIVEN_OnBestShare_WHEN_NotificationsAreOn_THEN_BestShareIsQueuedWithWorkerAndNetworkDifficulty()
    {
        Notifier().OnBestShare(TestData.Share(actual: 900), true, false);

        _outbox.Received(1).Enqueue(new BestShareNotification(
            "pplns", new BestShare(900, TestData.Worker.FullName, TestData.Now), 1_000_000));
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_NetworkDifficultyUnknown_THEN_QueuedWithZeroDifficulty()
    {
        new PoolEventNotifier(_outbox, TestData.DifficultyFrom(new NetworkStatsStore()), Options.Create(_options)).OnBestShare(TestData.Share(), true, false);

        _outbox.Received(1).Enqueue(Arg.Is<BestShareNotification>(n => n.NetworkDifficulty == 0));
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_OptionIsOff_THEN_NothingIsQueued()
    {
        _options.NotifyBestShare = false;

        Notifier().OnBestShare(TestData.Share(), true, false);

        _outbox.DidNotReceiveWithAnyArgs().Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_RecordsFallWithinCooldown_THEN_OnlyFirstIsNotifiedUntilCooldownPasses()
    {
        _options.BestShareCooldownSeconds = 60;
        var notifier = Notifier();

        notifier.OnBestShare(TestData.Share(actual: 600), true, false);
        notifier.OnBestShare(TestData.Share(actual: 700, timestamp: TestData.Now.AddSeconds(59)), true, false);
        _outbox.ReceivedWithAnyArgs(1).Enqueue(default!);

        notifier.OnBestShare(TestData.Share(actual: 800, timestamp: TestData.Now.AddSeconds(60)), true, false);
        _outbox.ReceivedWithAnyArgs(2).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_DifferentPoolsSetRecords_THEN_EachPoolHasItsOwnCooldown()
    {
        var notifier = Notifier();

        notifier.OnBestShare(TestData.Share("solo"), true, false);
        notifier.OnBestShare(TestData.Share("pplns"), true, false);

        _outbox.ReceivedWithAnyArgs(2).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_ShareIsOnlyAWorkersBest_THEN_NothingIsQueuedByDefault()
    {
        Notifier().OnBestShare(TestData.Share(), false, true);

        _outbox.DidNotReceiveWithAnyArgs().Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_WorkerBestShareIsOn_THEN_WorkerRecordIsQueued()
    {
        _options.NotifyWorkerBestShare = true;

        Notifier().OnBestShare(TestData.Share(actual: 900), false, true);

        _outbox.Received(1).Enqueue(new WorkerBestShareNotification(
            "pplns", new BestShare(900, TestData.Worker.FullName, TestData.Now), 1_000_000));
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_ShareIsBothRecords_THEN_OnlyThePoolRecordIsQueued()
    {
        _options.NotifyWorkerBestShare = true;

        Notifier().OnBestShare(TestData.Share(actual: 900), true, true);

        _outbox.Received(1).Enqueue(Arg.Any<BestShareNotification>());
        _outbox.ReceivedWithAnyArgs(1).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_ShareIsBothRecordsButPoolAnnouncementIsCoolingDown_THEN_WorkerRecordIsQueuedInstead()
    {
        _options.NotifyWorkerBestShare = true;
        var notifier = Notifier();
        notifier.OnBestShare(ShareFrom(Bob, "other", actual: 500), true, false);

        notifier.OnBestShare(ShareFrom(Alice, actual: 900, seconds: 10), true, true);

        _outbox.Received(1).Enqueue(Arg.Is<WorkerBestShareNotification>(n => n.Share.Worker == $"{Alice}.rig"));
        _outbox.ReceivedWithAnyArgs(2).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_PoolRecordIsOffButWorkerRecordIsOn_THEN_WorkerRecordIsQueuedForAShareThatIsBoth()
    {
        _options.NotifyBestShare = false;
        _options.NotifyWorkerBestShare = true;

        Notifier().OnBestShare(TestData.Share(actual: 900), true, true);

        _outbox.Received(1).Enqueue(Arg.Any<WorkerBestShareNotification>());
        _outbox.ReceivedWithAnyArgs(1).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_WorkerRecordIsBelowTheMinimum_THEN_NothingIsQueued()
    {
        _options.NotifyWorkerBestShare = true;
        _options.WorkerBestShareMinDifficulty = 1000;
        var notifier = Notifier();

        notifier.OnBestShare(TestData.Share(actual: 999), false, true);
        _outbox.DidNotReceiveWithAnyArgs().Enqueue(default!);

        notifier.OnBestShare(TestData.Share(actual: 1000), false, true);
        _outbox.ReceivedWithAnyArgs(1).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_WorkerRecordsFallWithinCooldown_THEN_EachWorkerHasItsOwnCooldown()
    {
        _options.NotifyWorkerBestShare = true;
        _options.BestShareCooldownSeconds = 60;
        var notifier = Notifier();

        notifier.OnBestShare(ShareFrom(Alice, "one"), false, true);
        notifier.OnBestShare(ShareFrom(Alice, "one", seconds: 59), false, true);
        notifier.OnBestShare(ShareFrom(Alice, "two", seconds: 59), false, true);
        _outbox.ReceivedWithAnyArgs(2).Enqueue(default!);

        notifier.OnBestShare(ShareFrom(Alice, "one", seconds: 60), false, true);
        _outbox.ReceivedWithAnyArgs(3).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_SameWorkerNameIsUsedOnTwoPools_THEN_EachPoolHasItsOwnCooldown()
    {
        _options.NotifyWorkerBestShare = true;
        var notifier = Notifier();

        notifier.OnBestShare(ShareFrom(Alice, pool: "solo"), false, true);
        notifier.OnBestShare(ShareFrom(Alice, pool: "pplns"), false, true);

        _outbox.ReceivedWithAnyArgs(2).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_AddressesAreListed_THEN_OnlyThoseAddressesAreAnnounced()
    {
        _options.NotifyWorkerBestShare = true;
        _options.NotifyAddresses = $"{Alice}, {Bob.ToUpperInvariant()}";
        var notifier = Notifier();

        notifier.OnBestShare(ShareFrom("someone-else-0003"), true, true);
        _outbox.DidNotReceiveWithAnyArgs().Enqueue(default!);

        notifier.OnBestShare(ShareFrom(Alice), true, false);
        notifier.OnBestShare(ShareFrom(Bob, pool: "solo"), false, true);
        _outbox.ReceivedWithAnyArgs(2).Enqueue(default!);
    }

    [Fact]
    public void GIVEN_OnBestShare_WHEN_NoAddressesAreListed_THEN_EveryAddressIsAnnounced()
    {
        _options.NotifyAddresses = "  ";
        var notifier = Notifier();

        notifier.OnBestShare(ShareFrom(Alice), true, false);
        notifier.OnBestShare(ShareFrom(Bob, pool: "solo"), true, false);

        _outbox.ReceivedWithAnyArgs(2).Enqueue(default!);
    }

    [Fact]
    public async Task GIVEN_OnBlockFoundAsync_WHEN_OptionIsOn_THEN_BlockNotificationIsQueued()
    {
        var block = TestData.Block();

        await Notifier().OnBlockFoundAsync(block, CancellationToken.None);

        _outbox.Received(1).Enqueue(new BlockFoundNotification(block));
    }

    [Fact]
    public async Task GIVEN_OnBlockFoundAsync_WHEN_AddressesAreListedAndAnotherMinerFoundIt_THEN_BlockIsStillQueued()
    {
        _options.NotifyAddresses = Alice;
        var block = TestData.Block(worker: new WorkerIdentity(Bob, "rig"));

        await Notifier().OnBlockFoundAsync(block, CancellationToken.None);

        _outbox.Received(1).Enqueue(new BlockFoundNotification(block));
    }

    [Fact]
    public async Task GIVEN_OnBlockFoundAsync_WHEN_OptionIsOff_THEN_NothingIsQueued()
    {
        _options.NotifyBlockFound = false;

        await Notifier().OnBlockFoundAsync(TestData.Block(), CancellationToken.None);

        _outbox.DidNotReceiveWithAnyArgs().Enqueue(default!);
    }
}
