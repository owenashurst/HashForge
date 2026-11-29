using HashForge.Domain;

namespace HashForge.Mining.Jobs;

public interface IJobSource
{
    event EventHandler<JobsChangedEventArgs>? JobsChanged;

    /// <summary>The job a miner should work on now, or null while the node has not supplied a template.</summary>
    Task<MiningJob?> GetCurrentJobAsync(PoolDefinition pool, string minerAddress, CancellationToken cancellationToken);

    /// <summary>
    /// A new job for this miner alone, on the current template, or null while there is no template. Like
    /// every job its coinbase is its own, so nothing the miner finds on it can match a share it has already
    /// handed in, whatever its firmware does with the block time. It is what a miner is given when it needs
    /// new work between templates, as when its difficulty changes.
    /// </summary>
    Task<MiningJob?> CreateFreshJobAsync(PoolDefinition pool, string minerAddress, CancellationToken cancellationToken);

    /// <summary>Finds a job that is still valid for the current chain tip.</summary>
    MiningJob? Find(string jobId);
}
