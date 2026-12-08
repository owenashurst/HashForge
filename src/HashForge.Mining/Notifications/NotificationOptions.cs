namespace HashForge.Mining.Notifications;

public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>A Discord webhook URL. Leave empty to turn Discord notifications off.</summary>
    public string? DiscordWebhookUrl { get; set; }

    /// <summary>
    /// A URL the pool posts each notification to as JSON, for an automation to act on (a Home Assistant
    /// webhook, n8n, ntfy through a bridge). Leave empty to turn it off. Plain http is allowed because such
    /// receivers often sit on the same network.
    /// </summary>
    public string? WebhookUrl { get; set; }

    /// <summary>
    /// Optional. When set, each post to <see cref="WebhookUrl"/> carries a signature of its body made with
    /// this secret, so the receiver can tell the message came from this pool.
    /// </summary>
    public string? WebhookSecret { get; set; }

    public bool NotifyBlockFound { get; set; } = true;

    public bool NotifyBestShare { get; set; } = true;

    /// <summary>Also announce a new best share for any single worker, not only for the pool as a whole.</summary>
    public bool NotifyWorkerBestShare { get; set; }

    /// <summary>Worker records below this difficulty are not announced, which keeps a newly connected machine quiet.</summary>
    public double WorkerBestShareMinDifficulty { get; set; }

    /// <summary>
    /// The addresses whose best shares are announced, separated by commas. Empty means every address. Blocks
    /// are always announced: they are rare, and every miner in the pool has a stake in them.
    /// </summary>
    public string? NotifyAddresses { get; set; }

    /// <summary>The shortest gap between two best-share messages for one pool, or for one worker, so a new one does not flood the channel.</summary>
    public double BestShareCooldownSeconds { get; set; } = 60;

    /// <summary>The name shown as the sender of each message.</summary>
    public string SenderName { get; set; } = "HashForge";
}
