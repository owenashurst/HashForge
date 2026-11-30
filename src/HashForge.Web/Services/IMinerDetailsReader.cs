using HashForge.Web.Api;

namespace HashForge.Web.Services;

/// <summary>A miner's statistics joined to what its workers are connected with right now.</summary>
public interface IMinerDetailsReader
{
    /// <summary>The miner, or null when that address has not submitted a share to the pool.</summary>
    MinerDetails? Find(string poolName, string address);
}
