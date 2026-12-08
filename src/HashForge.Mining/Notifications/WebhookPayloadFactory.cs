using HashForge.Domain;
using HashForge.Domain.Formatting;
using HashForge.Mining.Statistics;

namespace HashForge.Mining.Notifications;

/// <summary>Lays notifications out as the JSON a webhook receives.</summary>
public static class WebhookPayloadFactory
{
    public const string BlockFoundEvent = "block_found";
    public const string BestShareEvent = "best_share";
    public const string WorkerBestShareEvent = "worker_best_share";

    public static WebhookPayload Create(PoolNotification notification, string senderName) => notification switch
    {
        BlockFoundNotification found => BlockFound(found, senderName),
        BestShareNotification best => BestShare(BestShareEvent, best.PoolName, best.Share, best.NetworkDifficulty, senderName, PoolRecord),
        WorkerBestShareNotification workerBest => BestShare(WorkerBestShareEvent, workerBest.PoolName, workerBest.Share, workerBest.NetworkDifficulty, senderName, WorkerRecord),
        _ => throw new ArgumentOutOfRangeException(nameof(notification), notification, "Unknown notification type."),
    };

    private static WebhookPayload BlockFound(BlockFoundNotification notification, string senderName)
    {
        var block = notification.Block;
        return new WebhookPayload(
            BlockFoundEvent,
            senderName,
            block.PoolName,
            block.FoundAt,
            $"Block {Display.Count(block.Height)} found on the {block.PoolName} pool by {block.Worker.FullName}.",
            block.Worker.Address,
            block.Worker.WorkerName,
            new WebhookBlock(
                block.Height,
                block.Hash,
                block.RewardSatoshis,
                block.EffortPercent,
                block.Scheme.ToString().ToLowerInvariant(),
                block.MinersPaid),
            Share: null);
    }

    private static WebhookPayload BestShare(
        string name,
        string poolName,
        BestShare share,
        double networkDifficulty,
        string senderName,
        Func<string, string, string> sentence)
    {
        var worker = WorkerOf(share.Worker);
        var percent = WorkMath.EffortPercent(share.Difficulty, networkDifficulty);
        return new WebhookPayload(
            name,
            senderName,
            poolName,
            share.Timestamp,
            $"{sentence(poolName, share.Worker)} {Display.Difficulty(share.Difficulty)}.",
            worker.Address,
            worker.WorkerName,
            Block: null,
            new WebhookShare(share.Difficulty, networkDifficulty, percent));
    }

    private static string PoolRecord(string poolName, string worker) => $"New best share on the {poolName} pool, from {worker}:";

    private static string WorkerRecord(string poolName, string worker) => $"{worker} has a new best share on the {poolName} pool:";

    /// <summary>Splits <c>address.name</c>. An address never contains a dot, so the first one ends it.</summary>
    private static WorkerIdentity WorkerOf(string fullName)
    {
        var dot = fullName.IndexOf('.', StringComparison.Ordinal);
        return dot < 0
            ? new WorkerIdentity(fullName, WorkerIdentity.DefaultWorkerName)
            : new WorkerIdentity(fullName[..dot], fullName[(dot + 1)..]);
    }
}
