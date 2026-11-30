using HashForge.Mining.Statistics;

namespace HashForge.Web.Api;

/// <summary>
/// One worker's statistics, with its connection when it has one. <see cref="Difficulty"/> and
/// <see cref="ConnectedAt"/> are null while the worker is not connected; when it has several connections
/// they describe the one open longest.
/// </summary>
public sealed record WorkerDetails(string Name, StatsSnapshot Stats, double? Difficulty, DateTimeOffset? ConnectedAt, int Connections);
