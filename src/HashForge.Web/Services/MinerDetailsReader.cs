using HashForge.Mining.Statistics;
using HashForge.Stratum.Sessions;
using HashForge.Web.Api;

namespace HashForge.Web.Services;

public sealed class MinerDetailsReader(IStatisticsReader statistics, IConnectedMiners connected) : IMinerDetailsReader
{
    public MinerDetails? Find(string poolName, string address)
    {
        if (statistics.GetMiner(poolName, address) is not { } miner)
        {
            return null;
        }

        // Oldest first, so the connection a worker is described by is the one it has had open longest.
        var sessions = connected.GetSessions()
            .Where(s => s.MinerAddress == address && string.Equals(s.PoolName, poolName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.ConnectedAt)
            .ToList();
        return new MinerDetails(miner.Address, miner.Stats, [.. miner.Workers.Select(worker => Describe(worker, sessions))]);
    }

    private static WorkerDetails Describe(WorkerSnapshot worker, List<SessionInfo> minerSessions)
    {
        var own = minerSessions.Where(s => s.Workers.Contains(worker.Name, StringComparer.Ordinal)).ToList();
        return new WorkerDetails(worker.Name, worker.Stats, own.FirstOrDefault()?.Difficulty, own.FirstOrDefault()?.ConnectedAt, own.Count);
    }
}
