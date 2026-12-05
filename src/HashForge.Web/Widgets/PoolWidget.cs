using HashForge.Domain.Formatting;
using HashForge.Mining.History;
using HashForge.Web.Services;

namespace HashForge.Web.Widgets;

/// <summary>Hashrate, workers, best share and blocks found, for all pools together.</summary>
public sealed class PoolWidget(IPoolOverview overview, IBlockRepository blocks) : IUmbrelWidget
{
    public string Id => "pool";

    public async Task<object> ReadAsync(CancellationToken cancellationToken)
    {
        var pools = overview.GetPools();
        var found = await blocks.CountFoundAsync(cancellationToken).ConfigureAwait(false);
        return new FourStatsResponse(
        [
            WithUnit("Hashrate", Display.ShortHashrate(pools.Sum(p => p.Stats.Hashrate))),
            new("Workers", Display.Count(pools.Sum(p => p.WorkerCount))),
            WithUnit("Best share", overview.GetBestShare() is { } best ? Display.ShortDifficulty(best.Difficulty) : Display.None),
            new("Blocks found", Display.Count(found)),
        ]);
    }

    // The widget draws a unit fainter than its number, so "109 TH/s" is handed over in two parts.
    private static FourStatsItem WithUnit(string title, string measure) =>
        measure.Split(' ', 2) is [var number, var unit] ? new(title, number, unit) : new(title, measure);
}
