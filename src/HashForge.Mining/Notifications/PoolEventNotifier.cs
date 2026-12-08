using System.Collections.Concurrent;
using HashForge.Domain;
using HashForge.Mining.Network;
using HashForge.Mining.Shares;
using HashForge.Mining.Statistics;
using Microsoft.Extensions.Options;

namespace HashForge.Mining.Notifications;

/// <summary>Decides which pool events deserve a notification and queues them.</summary>
public sealed class PoolEventNotifier(
    INotificationOutbox outbox,
    INetworkDifficulty networkDifficulty,
    IOptions<NotificationOptions> options) : IBestShareListener, IBlockObserver
{
    private readonly AddressFilter _addresses = AddressFilter.Parse(options.Value.NotifyAddresses);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastPoolBestSent = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastWorkerBestSent = new(StringComparer.OrdinalIgnoreCase);

    public void OnBestShare(ShareResult share, bool isPoolBest, bool isWorkerBest)
    {
        ArgumentNullException.ThrowIfNull(share);

        if (!_addresses.Includes(share.Worker.Address))
        {
            return;
        }

        // A share that is both records is announced once, as the pool's, because that says more.
        // When the pool's announcement is held back, the worker's is still given a chance.
        if (isPoolBest && TryNotifyPoolBest(share))
        {
            return;
        }

        if (isWorkerBest)
        {
            TryNotifyWorkerBest(share);
        }
    }

    public Task OnBlockFoundAsync(FoundBlock block, CancellationToken cancellationToken)
    {
        if (options.Value.NotifyBlockFound)
        {
            outbox.Enqueue(new BlockFoundNotification(block));
        }

        return Task.CompletedTask;
    }

    private bool TryNotifyPoolBest(ShareResult share)
    {
        if (!options.Value.NotifyBestShare || IsCoolingDown(_lastPoolBestSent, share.PoolName, share.Timestamp))
        {
            return false;
        }

        _lastPoolBestSent[share.PoolName] = share.Timestamp;
        outbox.Enqueue(new BestShareNotification(share.PoolName, BestShareOf(share), networkDifficulty.Current));
        return true;
    }

    private void TryNotifyWorkerBest(ShareResult share)
    {
        var settings = options.Value;
        var key = $"{share.PoolName}/{share.Worker.FullName}";
        if (!settings.NotifyWorkerBestShare
            || share.ActualDifficulty < settings.WorkerBestShareMinDifficulty
            || IsCoolingDown(_lastWorkerBestSent, key, share.Timestamp))
        {
            return;
        }

        _lastWorkerBestSent[key] = share.Timestamp;
        outbox.Enqueue(new WorkerBestShareNotification(share.PoolName, BestShareOf(share), networkDifficulty.Current));
    }

    private static BestShare BestShareOf(ShareResult share) => new(share.ActualDifficulty, share.Worker.FullName, share.Timestamp);

    private bool IsCoolingDown(ConcurrentDictionary<string, DateTimeOffset> lastSent, string key, DateTimeOffset now) =>
        lastSent.TryGetValue(key, out var lastSentAt)
        && now - lastSentAt < TimeSpan.FromSeconds(options.Value.BestShareCooldownSeconds);
}
