namespace HashForge.Mining.Notifications;

/// <summary>
/// The JSON a webhook receives. <see cref="Message"/> is a sentence ready to show in a phone notification;
/// the rest is for an automation to read. Parts that do not apply to the event are left out.
/// </summary>
/// <param name="Event"><c>block_found</c>, <c>best_share</c> (the pool's record) or <c>worker_best_share</c>.</param>
/// <param name="Worker">The machine's name, without the address.</param>
public sealed record WebhookPayload(
    string Event,
    string Sender,
    string Pool,
    DateTimeOffset Timestamp,
    string Message,
    string Address,
    string Worker,
    WebhookBlock? Block,
    WebhookShare? Share);
