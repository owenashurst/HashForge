using System.Numerics;
using HashForge.Bitcoin.Primitives;
using HashForge.Bitcoin.Rpc;
using HashForge.Domain;
using HashForge.Mining.Jobs;
using HashForge.Mining.Payouts;

namespace HashForge.Mining.UnitTests.Jobs;

public sealed class JobTests
{
    private readonly IPayoutPlanSource _weights = Substitute.For<IPayoutPlanSource>();
    private readonly IAddressScriptResolver _resolver = Substitute.For<IAddressScriptResolver>();
    private readonly IJobFactory _factoryStub = Substitute.For<IJobFactory>();
    private readonly PoolDefinition _shared = TestData.Pool("pplns", PayoutScheme.Pplns, 1);
    private readonly PoolDefinition _solo = TestData.Pool("solo", PayoutScheme.Solo, 2);

    public JobTests()
    {
        _resolver.ResolveAsync(TestData.MinerAddress, Arg.Any<CancellationToken>()).Returns(new AddressResolution(true, [0x51], null));
        _resolver.ResolveAsync(TestData.FeeAddress, Arg.Any<CancellationToken>()).Returns(new AddressResolution(true, [0x52], null));
        _weights.GetPlan(Arg.Any<PoolDefinition>(), Arg.Any<string>()).Returns(new PayoutPlan(new Dictionary<string, double> { [TestData.MinerAddress] = 1 }));
        _weights.IsMinerSpecific(Arg.Any<PoolDefinition>()).Returns(call => call.Arg<PoolDefinition>().Scheme == PayoutScheme.Solo);
        _factoryStub.CreateAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(call => TestData.Job(call.Arg<PoolDefinition>(), call.Arg<BlockTemplate>(), call.Arg<JobIdentity>()?.Id ?? "none", call.Arg<JobIdentity>()?.TemplateSequence ?? 0));
    }

    private JobFactory Factory() => new(_weights, _resolver, TestData.Options());

    [Theory]
    [InlineData(0, 5)]
    [InlineData(2, 2)]
    [InlineData(9, 5)]
    public async Task GIVEN_CreateAsync_WHEN_PoolWideOutputCeilingSet_THEN_NoMoreMinersArePaidThanItAllows(int ceiling, int expectedPaid)
    {
        var miners = Enumerable.Range(1, 5).ToDictionary(i => $"miner{i}", i => (double)i);
        _weights.GetPlan(Arg.Any<PoolDefinition>(), Arg.Any<string>()).Returns(new PayoutPlan(miners));
        _resolver.ResolveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new AddressResolution(true, [0x51], null));
        var factory = new JobFactory(_weights, _resolver, TestData.Options(o => o.MaxCoinbaseOutputsCeiling = ceiling));

        var job = await factory.CreateAsync(new JobIdentity("1", 0), _shared with { FeePercent = 0 }, TestData.Template(), TestData.MinerAddress, CancellationToken.None);

        Assert.Equal(expectedPaid, job.Payouts.Count);
    }

    [Fact]
    public void GIVEN_MiningJob_WHEN_Constructed_THEN_DerivesHeaderFieldsFromTemplate()
    {
        var template = TestData.Template(transactionCount: 3);

        var job = TestData.Job(template: template);

        Assert.Equal(0x1d00ffffu, job.Bits);
        Assert.Equal(DifficultyMath.Diff1Target, job.NetworkTarget);
        Assert.Equal(HashHex.FromDisplayHex(TestData.PreviousBlockHash), job.PreviousBlockHash);
        Assert.Equal(2, job.MerkleBranch.Count);
    }

    [Fact]
    public void GIVEN_TryRegisterSubmission_WHEN_SameHashSubmittedTwice_THEN_SecondIsRefused()
    {
        var job = TestData.Job();
        var hash = Hash(1);

        Assert.True(job.TryRegisterSubmission(hash));
        Assert.False(job.TryRegisterSubmission(hash));
        Assert.False(job.TryRegisterSubmission((byte[])hash.Clone()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(31)]
    public void GIVEN_TryRegisterSubmission_WHEN_HashesDifferInAnySingleByte_THEN_BothAreAccepted(int position)
    {
        var job = TestData.Job();
        var other = Hash(1);
        other[position] ^= 0x80;

        Assert.True(job.TryRegisterSubmission(Hash(1)));
        Assert.True(job.TryRegisterSubmission(other));
    }

    [Fact]
    public void GIVEN_TryRegisterSubmission_WHEN_ManySharesArriveAtOnce_THEN_EachHashIsAcceptedExactlyOnce()
    {
        var job = TestData.Job();
        var accepted = 0;

        // Every hash is offered four times from different threads; only one offer of each may succeed.
        Parallel.For(0, 40_000, i =>
        {
            if (job.TryRegisterSubmission(Hash(i / 4)))
            {
                Interlocked.Increment(ref accepted);
            }
        });

        Assert.Equal(10_000, accepted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    [InlineData(33)]
    public void GIVEN_TryRegisterSubmission_WHEN_HashIsNotThirtyTwoBytes_THEN_Throws(int length)
    {
        var job = TestData.Job();

        Assert.Throws<ArgumentException>(() => job.TryRegisterSubmission(new byte[length]));
    }

    [Fact]
    public void GIVEN_SubmissionKey_WHEN_BuiltFromTheSameHash_THEN_KeysAreEqual()
    {
        Assert.Equal(SubmissionKey.FromHash(Hash(5)), SubmissionKey.FromHash(Hash(5)));
        Assert.NotEqual(SubmissionKey.FromHash(Hash(5)), SubmissionKey.FromHash(Hash(6)));
    }

    /// <summary>A distinct, repeatable 32-byte hash for each seed.</summary>
    private static byte[] Hash(int seed) => System.Security.Cryptography.SHA256.HashData(BitConverter.GetBytes(seed));

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_PoolHasFee_THEN_CoinbasePaysMinerAndFeeAddress()
    {
        var template = TestData.Template();

        var job = await Factory().CreateAsync(new JobIdentity("7", 1), _shared, template, TestData.MinerAddress, CancellationToken.None);

        Assert.Equal("7", job.Id);
        Assert.Equal(
            [new PayoutEntry(TestData.MinerAddress, 309_375_000), new PayoutEntry(TestData.FeeAddress, 3_125_000)],
            job.Payouts);
        var suffix = Convert.ToHexStringLower(job.Coinbase.Suffix);
        Assert.Contains("02" + "18b0701200000000" + "0151" + "08af2f0000000000" + "0152", suffix);
        Assert.Equal(JobFactory.Extranonce1Size + 8, job.Coinbase.ExtranonceSize);
        Assert.Equal(1, job.MinersPaid);
    }

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_FeeAddressAlsoMined_THEN_ItCountsAsMinerPaid()
    {
        _weights.GetPlan(Arg.Any<PoolDefinition>(), Arg.Any<string>()).Returns(new PayoutPlan(new Dictionary<string, double> { [TestData.MinerAddress] = 1, [TestData.FeeAddress] = 1 }));

        var job = await Factory().CreateAsync(new JobIdentity("1", 1), _shared, TestData.Template(), TestData.MinerAddress, CancellationToken.None);

        Assert.Equal(2, job.Payouts.Count);
        Assert.Equal(2, job.MinersPaid);
    }

    [Fact]
    public void GIVEN_MiningJob_WHEN_MinersPaidNotSupplied_THEN_DefaultsToPayoutCount()
    {
        Assert.Equal(1, TestData.Job().MinersPaid);
    }

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_TemplateHasWitnessCommitment_THEN_CommitmentOutputIsIncluded()
    {
        var template = TestData.Template(witnessCommitment: "6a24aa21a9ed");

        var job = await Factory().CreateAsync(new JobIdentity("1", 1), _shared, template, TestData.MinerAddress, CancellationToken.None);

        Assert.Contains("0000000000000000" + "06" + "6a24aa21a9ed", Convert.ToHexStringLower(job.Coinbase.Suffix));
    }

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_Called_THEN_WeightsAreRequestedForThatMiner()
    {
        await Factory().CreateAsync(new JobIdentity("1", 1), _solo, TestData.Template(), TestData.MinerAddress, CancellationToken.None);

        _weights.Received(1).GetPlan(_solo, TestData.MinerAddress);
    }

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_PayoutAddressIsInvalid_THEN_ThrowsWithNodeReason()
    {
        _resolver.ResolveAsync(TestData.FeeAddress, Arg.Any<CancellationToken>()).Returns(new AddressResolution(false, null, "bad checksum"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Factory().CreateAsync(new JobIdentity("1", 1), _shared, TestData.Template(), TestData.MinerAddress, CancellationToken.None));

        Assert.Contains("bad checksum", exception.Message);
    }

    [Fact]
    public async Task GIVEN_GetCurrentJobAsync_WHEN_NoTemplatePublished_THEN_ReturnsNull()
    {
        var manager = new JobManager(_factoryStub, _weights);

        Assert.Null(await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None));
    }

    [Fact]
    public async Task GIVEN_GetCurrentJobAsync_WHEN_PoolIsShared_THEN_AllMinersGetSameJob()
    {
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());

        var first = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);
        var second = await manager.GetCurrentJobAsync(_shared, "b", CancellationToken.None);

        Assert.Same(first, second);
    }

    [Fact]
    public async Task GIVEN_GetCurrentJobAsync_WHEN_PoolIsSolo_THEN_EachMinerGetsOwnJobReusedPerMiner()
    {
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());

        var first = await manager.GetCurrentJobAsync(_solo, "a", CancellationToken.None);
        var again = await manager.GetCurrentJobAsync(_solo, "a", CancellationToken.None);
        var other = await manager.GetCurrentJobAsync(_solo, "b", CancellationToken.None);

        Assert.Same(first, again);
        Assert.NotSame(first, other);
        Assert.NotEqual(first!.Id, other!.Id);
    }

    [Fact]
    public async Task GIVEN_GetCurrentJobAsync_WHEN_SharedPoolHasNoHistoryYet_THEN_EachMinerGetsOwnJob()
    {
        _weights.IsMinerSpecific(_shared).Returns(true);
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());

        var first = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);
        var other = await manager.GetCurrentJobAsync(_shared, "b", CancellationToken.None);

        Assert.NotSame(first, other);
    }

    [Fact]
    public async Task GIVEN_Find_WHEN_JobWasIssued_THEN_ReturnsIt()
    {
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());
        var job = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);

        Assert.Same(job, manager.Find(job!.Id));
        Assert.Null(manager.Find("unknown"));
    }

    [Fact]
    public async Task GIVEN_Publish_WHEN_TemplateRefreshedOnSameTip_THEN_NewJobIssuedAndOldJobStillValid()
    {
        var manager = new JobManager(_factoryStub, _weights);
        var events = new List<bool>();
        manager.JobsChanged += (_, args) => events.Add(args.IsNewBlock);
        manager.Publish(TestData.Template());
        var old = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);

        manager.Publish(TestData.Template());
        var fresh = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);

        Assert.NotSame(old, fresh);
        Assert.Same(old, manager.Find(old!.Id));
        Assert.Equal([true, false], events);
    }

    [Fact]
    public async Task GIVEN_Publish_WHEN_ChainTipChanges_THEN_OldJobsBecomeStale()
    {
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());
        var old = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);
        var isNewBlock = false;
        manager.JobsChanged += (_, args) => isNewBlock = args.IsNewBlock;

        manager.Publish(TestData.Template(previousBlockHash: new string('1', 64)));

        Assert.True(isNewBlock);
        Assert.Null(manager.Find(old!.Id));
    }

    [Fact]
    public void GIVEN_MiningJob_WHEN_BitsAreRegtest_THEN_NetworkTargetIsRegtestTarget()
    {
        var job = TestData.Job(template: TestData.Template(bits: TestData.RegtestBits));

        Assert.Equal(new BigInteger(0x7fffff) << 232, job.NetworkTarget);
    }

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_PlanHasFinderBonus_THEN_FinderGetsBonusOnTopOfShare()
    {
        var pool = TestData.Pool("bonus", PayoutScheme.FinderBonus, 3) with { FinderBonusSatoshis = 100_000_000, FeePercent = 0 };
        _resolver.ResolveAsync("other", Arg.Any<CancellationToken>()).Returns(new AddressResolution(true, [0x53], null));
        _weights.GetPlan(pool, TestData.MinerAddress).Returns(new PayoutPlan(
            new Dictionary<string, double> { [TestData.MinerAddress] = 1, ["other"] = 1 },
            new FinderBonus(TestData.MinerAddress, 100_000_000)));

        var job = await Factory().CreateAsync(new JobIdentity("1", 1), pool, TestData.Template(), TestData.MinerAddress, CancellationToken.None);

        // 3.125 BTC: 1 BTC bonus to the finder, then 2.125 BTC split evenly.
        Assert.Equal(
            [new PayoutEntry(TestData.MinerAddress, 206_250_000), new PayoutEntry("other", 106_250_000)],
            job.Payouts);
        Assert.Equal(2, job.MinersPaid);
    }

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_PlanHasNoFinderBonus_THEN_NoBonusIsPaid()
    {
        var pool = TestData.Pool("prop", PayoutScheme.Prop, 3) with { FinderBonusSatoshis = 100_000_000, FeePercent = 0 };

        var job = await Factory().CreateAsync(new JobIdentity("1", 1), pool, TestData.Template(), TestData.MinerAddress, CancellationToken.None);

        Assert.Equal([new PayoutEntry(TestData.MinerAddress, 312_500_000)], job.Payouts);
    }

    [Fact]
    public async Task GIVEN_GetCurrentJobAsync_WHEN_JobCreationFailsOnce_THEN_NextRequestTriesAgainOnSameTemplate()
    {
        var attempts = 0;
        _factoryStub.CreateAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(call =>
            Interlocked.Increment(ref attempts) == 1
                ? Task.FromException<MiningJob>(new HttpRequestException("node hiccup"))
                : Task.FromResult(TestData.Job(call.Arg<PoolDefinition>(), call.Arg<BlockTemplate>(), call.Arg<JobIdentity>()?.Id ?? "none", call.Arg<JobIdentity>()?.TemplateSequence ?? 0)));
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());

        await Assert.ThrowsAsync<HttpRequestException>(() => manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None));
        var job = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);

        Assert.NotNull(job);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task GIVEN_Publish_WHEN_TemplatesArrive_THEN_EachJobCarriesAHigherSequenceThanTheLast()
    {
        var manager = new JobManager(_factoryStub, _weights);

        manager.Publish(TestData.Template());
        var first = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);
        manager.Publish(TestData.Template());
        var second = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);
        manager.Publish(TestData.Template(previousBlockHash: new string('3', 64)));
        var third = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);

        Assert.True(first!.TemplateSequence < second!.TemplateSequence);
        Assert.True(second.TemplateSequence < third!.TemplateSequence);
    }

    [Fact]
    public async Task GIVEN_Find_WHEN_JobFinishesBuildingAfterANewBlockArrived_THEN_ItIsNeverReturnedAsValid()
    {
        var building = new TaskCompletionSource<MiningJob>();
        var oldTemplate = TestData.Template();
        _factoryStub.CreateAsync(default!, default!, default!, default!, default).ReturnsForAnyArgs(building.Task);
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(oldTemplate);
        var pending = manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);

        manager.Publish(TestData.Template(previousBlockHash: new string('4', 64)));
        building.SetResult(TestData.Job(_shared, oldTemplate, "late", 1));
        await pending;

        // The manager files jobs under the ids it issues, which count up from 1.
        Assert.Null(manager.Find("1"));
        Assert.Null(manager.Find("late"));
    }

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_PoolHasZeroFeeAndNoFeeAddress_THEN_CoinbasePaysOnlyTheMiner()
    {
        var pool = TestData.Pool("free", PayoutScheme.Solo, 4) with { FeePercent = 0, FeeAddress = "" };

        var job = await Factory().CreateAsync(new JobIdentity("1", 1), pool, TestData.Template(), TestData.MinerAddress, CancellationToken.None);

        Assert.Equal([new PayoutEntry(TestData.MinerAddress, 312_500_000)], job.Payouts);
        Assert.Equal(1, job.MinersPaid);
        await _resolver.DidNotReceive().ResolveAsync(string.Empty, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GIVEN_CreateAsync_WHEN_TwoJobsDifferOnlyInTheirNumber_THEN_TheSameWorkGivesDifferentHashes()
    {
        var template = TestData.Template();
        var first = await Factory().CreateAsync(new JobIdentity("1", 1) { CoinbaseVariant = 1 }, _shared, template, TestData.MinerAddress, CancellationToken.None);
        var second = await Factory().CreateAsync(new JobIdentity("2", 1) { CoinbaseVariant = 2 }, _shared, template, TestData.MinerAddress, CancellationToken.None);
        byte[] extranonce = [.. TestData.Extranonce1, 0, 0, 0, 0, 0, 0, 0, 0];

        Assert.Equal(first.Payouts, second.Payouts);
        Assert.NotEqual(first.Coinbase.ComputeTransactionId(extranonce), second.Coinbase.ComputeTransactionId(extranonce));
    }

    [Fact]
    public async Task GIVEN_GetCurrentJobAsync_WHEN_TemplatesAreIdentical_THEN_EveryJobIsStillMarkedWithItsOwnNumber()
    {
        var manager = new JobManager(_factoryStub, _weights);
        var identities = new List<JobIdentity>();
        _factoryStub.WhenForAnyArgs(f => f.CreateAsync(default!, default!, default!, default!, default))
            .Do(call => identities.Add(call.Arg<JobIdentity>()));

        // Between blocks the node can hand out the very same template again.
        for (var i = 0; i < 3; i++)
        {
            manager.Publish(TestData.Template());
            await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);
        }

        Assert.Equal(3, identities.Select(identity => identity.CoinbaseVariant).Distinct().Count());
        Assert.All(identities, identity => Assert.Equal(identity.Id, identity.CoinbaseVariant.ToString("x")));
    }

    [Fact]
    public async Task GIVEN_CreateFreshJobAsync_WHEN_NoTemplatePublished_THEN_ReturnsNull()
    {
        var manager = new JobManager(_factoryStub, _weights);

        Assert.Null(await manager.CreateFreshJobAsync(_shared, "a", CancellationToken.None));
    }

    [Fact]
    public async Task GIVEN_CreateFreshJobAsync_WHEN_Called_THEN_EachJobIsNewOnTheCurrentTemplateAndCanBeFound()
    {
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());
        var current = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);

        var first = await manager.CreateFreshJobAsync(_shared, "a", CancellationToken.None);
        var second = await manager.CreateFreshJobAsync(_shared, "a", CancellationToken.None);

        Assert.Equal(3, new[] { current!.Id, first!.Id, second!.Id }.Distinct().Count());
        Assert.Equal(current.TemplateSequence, first.TemplateSequence);
        Assert.Same(first, manager.Find(first.Id));
        Assert.Same(second, manager.Find(second.Id));
    }

    [Fact]
    public async Task GIVEN_CreateFreshJobAsync_WHEN_Called_THEN_TheJobOtherMinersShareIsLeftAsItIs()
    {
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());
        var current = await manager.GetCurrentJobAsync(_shared, "a", CancellationToken.None);

        await manager.CreateFreshJobAsync(_shared, "a", CancellationToken.None);

        Assert.Same(current, await manager.GetCurrentJobAsync(_shared, "b", CancellationToken.None));
    }

    [Fact]
    public async Task GIVEN_CreateFreshJobAsync_WHEN_ChainTipChanges_THEN_TheJobBecomesStale()
    {
        var manager = new JobManager(_factoryStub, _weights);
        manager.Publish(TestData.Template());
        var fresh = await manager.CreateFreshJobAsync(_shared, "a", CancellationToken.None);

        manager.Publish(TestData.Template(previousBlockHash: new string('9', 64)));

        Assert.Null(manager.Find(fresh!.Id));
    }

    [Fact]
    public async Task GIVEN_CreateFreshJobAsync_WHEN_BuiltByTheRealFactory_THEN_TheSameWorkCannotGiveTheHashItGivesOnTheSharedJob()
    {
        var manager = new JobManager(Factory(), _weights);
        manager.Publish(TestData.Template());
        var shared = await manager.GetCurrentJobAsync(_shared, TestData.MinerAddress, CancellationToken.None);

        var fresh = await manager.CreateFreshJobAsync(_shared, TestData.MinerAddress, CancellationToken.None);

        // Same template, same payouts, same extranonce: only the job's own number in the coinbase differs.
        byte[] extranonce = [.. TestData.Extranonce1, 0, 0, 0, 0, 0, 0, 0, 0];
        Assert.Equal(shared!.Payouts, fresh!.Payouts);
        Assert.NotEqual(shared.Coinbase.ComputeTransactionId(extranonce), fresh.Coinbase.ComputeTransactionId(extranonce));
    }
}
