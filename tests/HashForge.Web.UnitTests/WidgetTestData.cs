using HashForge.Domain;
using HashForge.Mining.Statistics;

namespace HashForge.Web.UnitTests;

internal static class WidgetTestData
{
    public static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static StatsSnapshot Stats(double hashrate = 0, double? best = null, DateTimeOffset? lastShareAt = null) =>
        new(1, 0, new Dictionary<ShareOutcome, long>(), 0, 0, hashrate, hashrate, hashrate, hashrate,
            best is { } difficulty ? new BestShare(difficulty, "addr.rig", Now) : null, lastShareAt ?? Now);

    public static PoolSnapshot Pool(string name = "solo", double hashrate = 0, int workers = 0) =>
        new(name, PayoutScheme.Solo, 3333, Stats(hashrate), workers, workers);

    public static MinerSnapshot Miner(string address, params WorkerSnapshot[] workers) => new(address, Stats(), workers);
}
