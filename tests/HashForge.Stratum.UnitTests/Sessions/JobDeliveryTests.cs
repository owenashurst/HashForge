using System.Text.Json;
using HashForge.Mining.Jobs;
using HashForge.Stratum.Sessions;

namespace HashForge.Stratum.UnitTests.Sessions;

public sealed class JobDeliveryTests
{
    private const string TipA = "000000000000000000000000000000000000000000000000000000000000000a";
    private const string TipB = "000000000000000000000000000000000000000000000000000000000000000b";

    private readonly FakeConnection _connection = new();
    private readonly VarDiffController _varDiff = NewVarDiff();
    private readonly JobDelivery _delivery;

    public JobDeliveryTests() => _delivery = new JobDelivery(new MinerChannel(_connection, TimeSpan.FromSeconds(30)), _varDiff);

    private static VarDiffController NewVarDiff() =>
        new(StratumTestKit.Options(o => { o.MinDifficulty = 1; o.MaxDifficulty = 1e12; }).Value, StratumTestKit.Now);

    private void SetDifficulty(double difficulty) => _varDiff.SetDifficulty(difficulty, StratumTestKit.Now);

    /// <summary>Every line the miner was sent, as "difficulty N" or "job ID".</summary>
    private IEnumerable<string> Wire() => _connection.Sent.Select(line =>
    {
        using var document = JsonDocument.Parse(line);
        var parameters = document.RootElement.GetProperty("params");
        return document.RootElement.GetProperty("method").GetString() == "mining.notify"
            ? $"job {parameters[0].GetString()}"
            : $"difficulty {parameters[0].GetDouble()}";
    });

    private static MiningJob Job(string id, long sequence, string tip) =>
        HandlerTestData.Job(StratumTestKit.Pool(), id, sequence, tip);

    private IEnumerable<(string JobId, bool CleanJobs)> Sent() => _connection.Sent.Where(line => line.Contains("mining.notify", StringComparison.Ordinal)).Select(line =>
    {
        using var document = JsonDocument.Parse(line);
        var parameters = document.RootElement.GetProperty("params");
        return (parameters[0].GetString()!, parameters[8].GetBoolean());
    });

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_FirstJobIsSent_THEN_MinerIsToldToStartClean()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);

        Assert.Equal([("1", true)], Sent());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_WorkIsRefreshedOnSameTip_THEN_MinerKeepsItsCurrentWork()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        await _delivery.SendAsync(Job("2", 2, TipA), CancellationToken.None);

        Assert.Equal([("1", true), ("2", false)], Sent());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_ChainTipChanges_THEN_MinerIsToldToDropOldWork()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        await _delivery.SendAsync(Job("2", 2, TipB), CancellationToken.None);

        Assert.Equal([("1", true), ("2", true)], Sent());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_OlderJobArrivesAfterNewerOne_THEN_OlderJobIsNeverSent()
    {
        await _delivery.SendAsync(Job("new", 5, TipB), CancellationToken.None);

        await _delivery.SendAsync(Job("old", 4, TipA), CancellationToken.None);

        Assert.Equal([("new", true)], Sent());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_MinerAlreadyHasTheJob_THEN_ItIsNotSentAgain()
    {
        var job = Job("1", 1, TipA);

        await _delivery.SendAsync(job, CancellationToken.None);
        await _delivery.SendAsync(job, CancellationToken.None);

        Assert.Equal([("1", true)], Sent());
        Assert.NotNull(_delivery.DifficultyFor("1"));
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_AFreshJobOnTheSameTemplateFollows_THEN_ItIsSentWithoutCleaning()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        await _delivery.SendAsync(Job("2", 1, TipA), CancellationToken.None);

        Assert.Equal([("1", true), ("2", false)], Sent());
    }

    [Fact]
    public async Task GIVEN_DifficultyFor_WHEN_JobsWereSentOnSameTip_THEN_AllOfThemAreKnownWhateverTheCase()
    {
        await _delivery.SendAsync(Job("a1", 1, TipA), CancellationToken.None);
        await _delivery.SendAsync(Job("a2", 2, TipA), CancellationToken.None);

        Assert.NotNull(_delivery.DifficultyFor("a1"));
        Assert.NotNull(_delivery.DifficultyFor("A2"));
        Assert.Null(_delivery.DifficultyFor("a3"));
    }

    [Fact]
    public async Task GIVEN_DifficultyFor_WHEN_ChainTipChanged_THEN_JobsFromOldTipAreForgotten()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        await _delivery.SendAsync(Job("2", 2, TipB), CancellationToken.None);

        Assert.Null(_delivery.DifficultyFor("1"));
        Assert.NotNull(_delivery.DifficultyFor("2"));
    }

    [Fact]
    public async Task GIVEN_DifficultyFor_WHEN_JobWasDroppedAsOutOfDate_THEN_ItIsNotKnown()
    {
        await _delivery.SendAsync(Job("new", 5, TipB), CancellationToken.None);
        await _delivery.SendAsync(Job("old", 4, TipB), CancellationToken.None);

        Assert.Null(_delivery.DifficultyFor("old"));
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_ManyJobsRaceInRandomOrder_THEN_MinerOnlyEverMovesForward()
    {
        var jobs = Enumerable.Range(1, 200).Select(i => Job(i.ToString("x"), i, i % 10 == 0 ? TipB : TipA)).ToList();

        await Task.WhenAll(jobs.OrderBy(_ => Random.Shared.Next()).Select(job => Task.Run(() => _delivery.SendAsync(job, CancellationToken.None))));

        var sequences = Sent().Select(s => Convert.ToInt64(s.JobId, 16)).ToList();
        Assert.Equal(sequences.Order(), sequences);
        Assert.Equal(200, sequences[^1]);
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_SameJobGoesToTwoMiners_THEN_BothAreSentTheVerySameEncodedLine()
    {
        var otherConnection = new FakeConnection();
        var otherDelivery = new JobDelivery(new MinerChannel(otherConnection, TimeSpan.FromSeconds(30)), NewVarDiff());
        var job = Job("1", 1, TipA);

        await _delivery.SendAsync(job, CancellationToken.None);
        await otherDelivery.SendAsync(job, CancellationToken.None);

        // Equal memory means the same array, not a copy: the line was built once for both.
        Assert.Equal(Assert.Single(_connection.EncodedLines), Assert.Single(otherConnection.EncodedLines));
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_OneMinerHasSeenTheTipAndAnotherHasNot_THEN_EachGetsTheRightCleanFlag()
    {
        var newcomer = new FakeConnection();
        var newcomerDelivery = new JobDelivery(new MinerChannel(newcomer, TimeSpan.FromSeconds(30)), NewVarDiff());
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        var refreshed = Job("2", 2, TipA);

        await _delivery.SendAsync(refreshed, CancellationToken.None);
        await newcomerDelivery.SendAsync(refreshed, CancellationToken.None);

        Assert.Equal([("1", true), ("2", false)], Sent());
        using var document = JsonDocument.Parse(newcomer.Sent[^1]);
        Assert.True(document.RootElement.GetProperty("params")[8].GetBoolean());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_MinerHasNotBeenToldItsDifficulty_THEN_TheDifficultyGoesOutJustBeforeTheJob()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        await _delivery.SendAsync(Job("2", 2, TipA), CancellationToken.None);

        Assert.Equal(["difficulty 1024", "job 1", "job 2"], Wire());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_DifficultyHasChanged_THEN_ItGoesOutJustBeforeTheNextJobAndAppliesToThatJobOnly()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        SetDifficulty(4096);

        await _delivery.SendAsync(Job("2", 1, TipA), CancellationToken.None);

        Assert.Equal(["difficulty 1024", "job 1", "difficulty 4096", "job 2"], Wire());
        Assert.Equal(1024, _delivery.DifficultyFor("1"));
        Assert.Equal(4096, _delivery.DifficultyFor("2"));
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_DifficultyIsUnchanged_THEN_ItIsNotSentAgain()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        await _delivery.SendAsync(Job("2", 2, TipA), CancellationToken.None);
        await _delivery.SendAsync(Job("3", 3, TipB), CancellationToken.None);

        Assert.Equal(["difficulty 1024", "job 1", "job 2", "job 3"], Wire());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_DifficultyGoesBackToAnEarlierValue_THEN_TheMinerIsToldAgain()
    {
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        SetDifficulty(4096);
        await _delivery.SendAsync(Job("2", 1, TipA), CancellationToken.None);
        SetDifficulty(1024);

        await _delivery.SendAsync(Job("3", 1, TipA), CancellationToken.None);

        Assert.Equal(["difficulty 1024", "job 1", "difficulty 4096", "job 2", "difficulty 1024", "job 3"], Wire());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_AJobIsNotSent_THEN_AChangedDifficultyWaitsForTheNextJobThatIs()
    {
        var job = Job("2", 2, TipA);
        await _delivery.SendAsync(job, CancellationToken.None);
        SetDifficulty(4096);

        // Neither goes out: the miner already has one, and the other is older than what it has.
        await _delivery.SendAsync(job, CancellationToken.None);
        await _delivery.SendAsync(Job("1", 1, TipA), CancellationToken.None);
        Assert.Equal(["difficulty 1024", "job 2"], Wire());
        Assert.Equal(1024, _delivery.DifficultyFor("2"));
        Assert.Null(_delivery.DifficultyFor("1"));

        await _delivery.SendAsync(Job("3", 3, TipA), CancellationToken.None);

        Assert.Equal(["difficulty 1024", "job 2", "difficulty 4096", "job 3"], Wire());
    }

    [Fact]
    public async Task GIVEN_DifficultyFor_WHEN_JobNumberIsSpelledInAnotherCase_THEN_ItIsStillFound()
    {
        await _delivery.SendAsync(Job("a1", 1, TipA), CancellationToken.None);

        Assert.Equal(1024, _delivery.DifficultyFor("A1"));
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_JobsRaceWithDifficultyChanges_THEN_EveryJobIsJudgedByTheDifficultyTheMinerWasToldJustBeforeIt()
    {
        var sends = Enumerable.Range(1, 300).Select(i => Task.Run(async () =>
        {
            if (i % 3 == 0)
            {
                _varDiff.SetDifficulty(1024 + i, StratumTestKit.Now);
            }

            await _delivery.SendAsync(Job(i.ToString("x", System.Globalization.CultureInfo.InvariantCulture), 1, TipA), CancellationToken.None);
        }));

        await Task.WhenAll(sends);

        // Replay the wire as the miner saw it.
        var inForce = 0d;
        var jobs = 0;
        foreach (var line in Wire())
        {
            var parts = line.Split(' ');
            if (parts[0] == "difficulty")
            {
                inForce = double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                jobs++;
                Assert.Equal(inForce, _delivery.DifficultyFor(parts[1]));
            }
        }

        Assert.Equal(300, jobs);
    }
}
