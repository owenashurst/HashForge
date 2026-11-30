using HashForge.Domain;

namespace HashForge.Mining.Statistics;

/// <summary>
/// Read-only statistics for a worker, a miner or a whole pool. <see cref="Hashrate"/> is the headline figure,
/// averaged over the period the pool is set up with; the others are always over the period in their name.
/// A shorter period is closer to now and swings more, because fewer shares fall in it.
/// </summary>
public sealed record StatsSnapshot(
    long Accepted,
    long Rejected,
    IReadOnlyDictionary<ShareOutcome, long> RejectedByReason,
    double RoundDifficulty,
    double EffortPercent,
    double Hashrate,
    double Hashrate1m,
    double Hashrate5m,
    double Hashrate10m,
    BestShare? BestShare,
    DateTimeOffset? LastShareAt);
