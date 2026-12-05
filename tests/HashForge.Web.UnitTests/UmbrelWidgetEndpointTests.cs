using System.Net;
using System.Text.Json;
using HashForge.Mining.History;
using HashForge.Mining.Network;
using HashForge.Mining.Statistics;
using HashForge.Web.Services;
using HashForge.Web.Widgets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static HashForge.Web.UnitTests.WidgetTestData;

namespace HashForge.Web.UnitTests;

/// <summary>Asks for the widgets as umbrelOS does, so the addresses and the shape of the answers are covered.</summary>
public sealed class UmbrelWidgetEndpointTests
{
    private static async Task<WebApplication> StartAsync(string? enabled)
    {
        var overview = Substitute.For<IPoolOverview>();
        overview.GetPools().Returns([Pool("solo", 2e12, 1)]);
        var statistics = Substitute.For<IStatisticsReader>();
        statistics.GetMiners("solo").Returns([Miner("bc1qalicealicealice", new WorkerSnapshot("rig", Stats(2e12, 5e6)))]);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["UmbrelWidgets:Enabled"] = enabled });
        builder.Services
            .AddSingleton(overview)
            .AddSingleton(statistics)
            .AddSingleton(Substitute.For<IBlockRepository>())
            .AddSingleton(Substitute.For<INetworkDifficulty>())
            .AddUmbrelWidgets();
        var app = builder.Build();
        app.MapUmbrelWidgets();
        await app.StartAsync();
        return app;
    }

    [Theory]
    [InlineData("pool", "four-stats", 4)]
    [InlineData("workers", "list", 1)]
    [InlineData("chance", "three-stats", 3)]
    public async Task GIVEN_Widget_WHEN_SwitchedOn_THEN_AnswersInTheShapeUmbrelExpects(string id, string type, int items)
    {
        await using var app = await StartAsync("true");
        using var client = app.GetTestClient();

        using var document = JsonDocument.Parse(await client.GetStringAsync($"/widgets/umbrel/{id}"));

        var widget = document.RootElement;
        Assert.Equal(type, widget.GetProperty("type").GetString());
        Assert.Equal("30s", widget.GetProperty("refresh").GetString());
        Assert.Equal(string.Empty, widget.GetProperty("link").GetString());
        Assert.Equal(items, widget.GetProperty("items").GetArrayLength());
        Assert.All(widget.GetProperty("items").EnumerateArray(), item => Assert.True(item.TryGetProperty("text", out _) && item.TryGetProperty("subtext", out _)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public async Task GIVEN_Widget_WHEN_NotSwitchedOn_THEN_ThereIsNothingThere(string? enabled)
    {
        await using var app = await StartAsync(enabled);
        using var client = app.GetTestClient();

        foreach (var id in new[] { "pool", "workers", "chance" })
        {
            using var response = await client.GetAsync($"/widgets/umbrel/{id}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }
}
