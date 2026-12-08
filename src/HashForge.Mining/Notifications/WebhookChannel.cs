using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace HashForge.Mining.Notifications;

/// <summary>
/// Posts notifications as JSON to a webhook, for an automation such as Home Assistant to act on. Does
/// nothing when no webhook is configured.
/// </summary>
public sealed class WebhookChannel(IHttpClientFactory httpClientFactory, IOptions<NotificationOptions> options) : INotificationChannel
{
    public const string HttpClientName = "Webhook";

    /// <summary>Holds <c>sha256=</c> and the hex HMAC-SHA256 of the request body, made with the configured secret.</summary>
    public const string SignatureHeader = "X-HashForge-Signature";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task SendAsync(PoolNotification notification, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.WebhookUrl))
        {
            return;
        }

        var body = JsonSerializer.SerializeToUtf8Bytes(WebhookPayloadFactory.Create(notification, settings.SenderName), Json);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(settings.WebhookUrl))
        {
            Content = new ByteArrayContent(body),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        if (!string.IsNullOrEmpty(settings.WebhookSecret))
        {
            request.Headers.Add(SignatureHeader, Sign(body, settings.WebhookSecret));
        }

        using var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

        // The URL is often a secret (a Home Assistant webhook id), so failures report only the status code.
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"The webhook answered {(int)response.StatusCode}.", null, response.StatusCode);
        }
    }

    /// <summary>The value of <see cref="SignatureHeader"/> for a request body.</summary>
    public static string Sign(byte[] body, string secret) =>
        "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body));
}
