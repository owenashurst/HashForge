using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HashForge.Domain;
using HashForge.Mining.Notifications;
using HashForge.Mining.Statistics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HashForge.Mining.UnitTests.Notifications;

public sealed class WebhookChannelTests
{
    private const string Url = "http://homeassistant.local:8123/api/webhook/secret-id";

    private readonly NotificationOptions _options = new() { WebhookUrl = Url };

    private sealed class CapturingHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }

        public HttpMethod? Method { get; private set; }

        public string? ContentType { get; private set; }

        public byte[]? Body { get; private set; }

        public string? Signature { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            Method = request.Method;
            ContentType = request.Content!.Headers.ContentType?.ToString();
            Body = await request.Content.ReadAsByteArrayAsync(cancellationToken);
            Signature = request.Headers.TryGetValues(WebhookChannel.SignatureHeader, out var values) ? values.Single() : null;
            return new HttpResponseMessage(status);
        }
    }

    private (WebhookChannel Channel, CapturingHandler Handler) Webhook(HttpStatusCode status = HttpStatusCode.OK)
    {
        var handler = new CapturingHandler(status);
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(WebhookChannel.HttpClientName).Returns(_ => new HttpClient(handler, disposeHandler: false));
        return (new WebhookChannel(factory, Options.Create(_options)), handler);
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_BlockFound_THEN_PostsJsonDescribingTheBlock()
    {
        var (channel, handler) = Webhook();

        await channel.SendAsync(new BlockFoundNotification(TestData.Block()), CancellationToken.None);

        Assert.Equal(new Uri(Url), handler.RequestUri);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("application/json; charset=utf-8", handler.ContentType);
        using var body = JsonDocument.Parse(handler.Body!);
        var root = body.RootElement;
        Assert.Equal("block_found", root.GetProperty("event").GetString());
        Assert.Equal("HashForge", root.GetProperty("sender").GetString());
        Assert.Equal("pplns", root.GetProperty("pool").GetString());
        Assert.Equal(TestData.Now, root.GetProperty("timestamp").GetDateTimeOffset());
        Assert.Equal("Block 850,000 found on the pplns pool by miner-address.rig1.", root.GetProperty("message").GetString());
        Assert.Equal(TestData.Worker.Address, root.GetProperty("address").GetString());
        Assert.Equal(TestData.Worker.WorkerName, root.GetProperty("worker").GetString());
        var block = root.GetProperty("block");
        Assert.Equal(850_000, block.GetProperty("height").GetInt32());
        Assert.Equal("00ab", block.GetProperty("hash").GetString());
        Assert.Equal(312_500_000, block.GetProperty("rewardSatoshis").GetInt64());
        Assert.Equal(42, block.GetProperty("effortPercent").GetDouble());
        Assert.Equal("pplns", block.GetProperty("payoutScheme").GetString());
        Assert.Equal(1, block.GetProperty("minersPaid").GetInt32());
        Assert.False(root.TryGetProperty("share", out _));
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_PoolBestShare_THEN_PostsJsonDescribingTheShare()
    {
        var (channel, handler) = Webhook();
        var notification = new BestShareNotification("solo", new BestShare(2.5e9, "bc1qexampleaddress.rig", TestData.Now), 1e10);

        await channel.SendAsync(notification, CancellationToken.None);

        using var body = JsonDocument.Parse(handler.Body!);
        var root = body.RootElement;
        Assert.Equal("best_share", root.GetProperty("event").GetString());
        Assert.Equal("solo", root.GetProperty("pool").GetString());
        Assert.Equal("New best share on the solo pool, from bc1qexampleaddress.rig: 2.5 G.", root.GetProperty("message").GetString());
        Assert.Equal("bc1qexampleaddress", root.GetProperty("address").GetString());
        Assert.Equal("rig", root.GetProperty("worker").GetString());
        var share = root.GetProperty("share");
        Assert.Equal(2.5e9, share.GetProperty("difficulty").GetDouble());
        Assert.Equal(1e10, share.GetProperty("networkDifficulty").GetDouble());
        Assert.Equal(25, share.GetProperty("percentOfBlock").GetDouble());
        Assert.False(root.TryGetProperty("block", out _));
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_WorkerBestShare_THEN_PostsItAsAWorkerEvent()
    {
        var (channel, handler) = Webhook();
        var notification = new WorkerBestShareNotification("solo", new BestShare(5e8, "bc1qexampleaddress.rig", TestData.Now), 1e10);

        await channel.SendAsync(notification, CancellationToken.None);

        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("worker_best_share", body.RootElement.GetProperty("event").GetString());
        Assert.Equal("bc1qexampleaddress.rig has a new best share on the solo pool: 500 M.", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_WorkerHasNoName_THEN_WorkerIsDefault()
    {
        var (channel, handler) = Webhook();

        await channel.SendAsync(new BestShareNotification("solo", new BestShare(1, "bc1qexampleaddress", TestData.Now), 0), CancellationToken.None);

        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("bc1qexampleaddress", body.RootElement.GetProperty("address").GetString());
        Assert.Equal(WorkerIdentity.DefaultWorkerName, body.RootElement.GetProperty("worker").GetString());
        Assert.Equal(0, body.RootElement.GetProperty("share").GetProperty("percentOfBlock").GetDouble());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_SenderNameIsSet_THEN_PayloadCarriesIt()
    {
        _options.SenderName = "Cornish Miners";
        var (channel, handler) = Webhook();

        await channel.SendAsync(new BlockFoundNotification(TestData.Block()), CancellationToken.None);

        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("Cornish Miners", body.RootElement.GetProperty("sender").GetString());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_SecretIsSet_THEN_BodyIsSignedWithIt()
    {
        _options.WebhookSecret = "shared-secret";
        var (channel, handler) = Webhook();

        await channel.SendAsync(new BlockFoundNotification(TestData.Block()), CancellationToken.None);

        var expected = "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes("shared-secret"), handler.Body!));
        Assert.Equal(expected, handler.Signature);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task GIVEN_SendAsync_WHEN_NoSecretIsSet_THEN_NoSignatureIsSent(string? secret)
    {
        _options.WebhookSecret = secret;
        var (channel, handler) = Webhook();

        await channel.SendAsync(new BlockFoundNotification(TestData.Block()), CancellationToken.None);

        Assert.Null(handler.Signature);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GIVEN_SendAsync_WHEN_NoWebhookConfigured_THEN_NothingIsSent(string? url)
    {
        _options.WebhookUrl = url;
        var (channel, handler) = Webhook();

        await channel.SendAsync(new BlockFoundNotification(TestData.Block()), CancellationToken.None);

        Assert.Null(handler.RequestUri);
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_ReceiverRejectsTheMessage_THEN_ThrowsWithoutRevealingTheUrl()
    {
        var (channel, _) = Webhook(HttpStatusCode.NotFound);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => channel.SendAsync(new BlockFoundNotification(TestData.Block()), CancellationToken.None));

        Assert.Contains("404", exception.Message);
        Assert.DoesNotContain("secret-id", exception.ToString());
    }

    [Fact]
    public async Task GIVEN_SendAsync_WHEN_PostedOverARealConnection_THEN_ReceiverGetsTheSignedJson()
    {
        var port = FreePort();
        var address = $"http://127.0.0.1:{port}/api/webhook/secret-id";
        _options.WebhookUrl = address;
        _options.WebhookSecret = "shared-secret";
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        var received = Task.Run(async () =>
        {
            var context = await listener.GetContextAsync();
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var text = await reader.ReadToEndAsync();
            context.Response.StatusCode = 200;
            context.Response.Close();
            return (context.Request.Url!.AbsolutePath, context.Request.ContentType, context.Request.Headers[WebhookChannel.SignatureHeader], text);
        });
        using var services = new ServiceCollection().AddHttpClient(WebhookChannel.HttpClientName).Services.BuildServiceProvider();
        var channel = new WebhookChannel(services.GetRequiredService<IHttpClientFactory>(), Options.Create(_options));

        await channel.SendAsync(new BlockFoundNotification(TestData.Block()), CancellationToken.None);

        var (path, contentType, signature, text) = await received.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("/api/webhook/secret-id", path);
        Assert.StartsWith("application/json", contentType);
        Assert.Equal(WebhookChannel.Sign(Encoding.UTF8.GetBytes(text), "shared-secret"), signature);
        using var body = JsonDocument.Parse(text);
        Assert.Equal("block_found", body.RootElement.GetProperty("event").GetString());
    }

    private static int FreePort()
    {
        using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    [Fact]
    public void GIVEN_Create_WHEN_NotificationTypeIsUnknown_THEN_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WebhookPayloadFactory.Create(new UnknownNotification(), "x"));
    }

    private sealed record UnknownNotification : PoolNotification;
}
