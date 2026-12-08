using HashForge.Mining.Statistics;

namespace HashForge.Mining.Notifications;

/// <summary>One worker has beaten its own best share. The share's worker is the full name, <c>address.name</c>.</summary>
public sealed record WorkerBestShareNotification(string PoolName, BestShare Share, double NetworkDifficulty) : PoolNotification;
