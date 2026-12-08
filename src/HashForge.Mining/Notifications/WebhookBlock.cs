namespace HashForge.Mining.Notifications;

/// <param name="PayoutScheme">The pool's scheme in lower case: <c>solo</c>, <c>prop</c>, <c>pplns</c> or <c>finderbonus</c>.</param>
public sealed record WebhookBlock(
    int Height,
    string Hash,
    long RewardSatoshis,
    double EffortPercent,
    string PayoutScheme,
    int MinersPaid);
