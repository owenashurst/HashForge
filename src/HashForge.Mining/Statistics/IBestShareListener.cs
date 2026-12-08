using HashForge.Domain;

namespace HashForge.Mining.Statistics;

/// <summary>Told when a share sets a new best for its pool, for its worker, or for both.</summary>
public interface IBestShareListener
{
    void OnBestShare(ShareResult share, bool isPoolBest, bool isWorkerBest);
}
