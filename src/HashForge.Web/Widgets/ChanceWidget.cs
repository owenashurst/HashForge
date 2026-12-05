using HashForge.Domain;
using HashForge.Domain.Formatting;
using HashForge.Mining.Network;
using HashForge.Web.Services;

namespace HashForge.Web.Widgets;

/// <summary>The chance of finding a block within a day, thirty days and a year, at the hashrate of all pools together.</summary>
public sealed class ChanceWidget(IPoolOverview overview, INetworkDifficulty networkDifficulty) : IUmbrelWidget
{
    public string Id => "chance";

    public Task<object> ReadAsync(CancellationToken cancellationToken)
    {
        var hashrate = overview.GetPools().Sum(p => p.Stats.Hashrate);
        var difficulty = networkDifficulty.Current;
        string Within(int days) => Display.ShortChance(BlockOdds.ChanceWithin(hashrate, difficulty, TimeSpan.FromDays(days)));

        return Task.FromResult<object>(new ThreeStatsResponse(
        [
            new("calendar", "Per day", Within(1)),
            new("calendar-event", "30 days", Within(30)),
            new("calendar-stats", "Per year", Within(365)),
        ]));
    }
}
