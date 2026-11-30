using HashForge.Mining.Statistics;

namespace HashForge.Web.Api;

/// <summary>One miner (a payout address) as the API gives it: its statistics and each of its workers.</summary>
public sealed record MinerDetails(string Address, StatsSnapshot Stats, IReadOnlyList<WorkerDetails> Workers);
