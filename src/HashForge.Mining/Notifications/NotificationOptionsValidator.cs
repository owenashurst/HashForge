using HashForge.Domain;
using Microsoft.Extensions.Options;

namespace HashForge.Mining.Notifications;

public sealed class NotificationOptionsValidator : IValidateOptions<NotificationOptions>
{
    public ValidateOptionsResult Validate(string? name, NotificationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();
        if (!string.IsNullOrWhiteSpace(options.DiscordWebhookUrl)
            && !(Uri.TryCreate(options.DiscordWebhookUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
        {
            errors.Add("DiscordWebhookUrl must be an https:// URL, or empty to disable Discord notifications.");
        }

        if (!string.IsNullOrWhiteSpace(options.WebhookUrl)
            && !(Uri.TryCreate(options.WebhookUrl, UriKind.Absolute, out var webhook)
                 && (webhook.Scheme == Uri.UriSchemeHttps || webhook.Scheme == Uri.UriSchemeHttp)))
        {
            errors.Add("WebhookUrl must be an http:// or https:// URL, or empty to disable the webhook.");
        }

        if (options.BestShareCooldownSeconds < 0)
        {
            errors.Add("BestShareCooldownSeconds must not be negative.");
        }

        if (options.WorkerBestShareMinDifficulty < 0 || double.IsNaN(options.WorkerBestShareMinDifficulty))
        {
            errors.Add("WorkerBestShareMinDifficulty must not be negative.");
        }

        // A mistyped address would silently match nothing, so a notification the owner expects never arrives.
        var notAddresses = AddressFilter.Split(options.NotifyAddresses).Where(a => !AddressFormat.IsPlausible(a)).ToList();
        if (notAddresses.Count > 0)
        {
            errors.Add($"NotifyAddresses holds {notAddresses.Count} entr{(notAddresses.Count == 1 ? "y" : "ies")} that "
                + "do not look like Bitcoin addresses. Separate addresses with commas.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
