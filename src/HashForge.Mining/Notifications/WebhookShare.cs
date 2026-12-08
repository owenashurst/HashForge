namespace HashForge.Mining.Notifications;

/// <param name="PercentOfBlock">How close the share came to a block, as a percentage; 0 while the network difficulty is unknown.</param>
public sealed record WebhookShare(double Difficulty, double NetworkDifficulty, double PercentOfBlock);
