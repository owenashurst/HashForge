using HashForge.Domain.Formatting;
using HashForge.Mining.Statistics;
using HashForge.Web.Services;

namespace HashForge.Web.Widgets;

/// <summary>The fastest workers on any pool, each with its hashrate and best share.</summary>
public sealed class WorkersWidget(IPoolOverview overview, IStatisticsReader statistics) : IUmbrelWidget
{
    /// <summary>All that umbrelOS's list widget has room for.</summary>
    private const int Shown = 3;

    private const int AddressEndLength = 6;

    public string Id => "workers";

    public Task<object> ReadAsync(CancellationToken cancellationToken)
    {
        // One machine may be on more than one pool; it is listed once, with its hashrate added up. Idle
        // workers follow the busy ones, the most recently heard from first, so one that has just dropped
        // off is the first of them.
        var fastest = overview.GetPools()
            .SelectMany(pool => statistics.GetMiners(pool.Name))
            .SelectMany(miner => miner.Workers.Select(worker => (miner.Address, worker.Name, worker.Stats)))
            .GroupBy(worker => (worker.Address, worker.Name))
            .Select(group => new
            {
                group.Key.Address,
                group.Key.Name,
                Hashrate = group.Sum(w => w.Stats.Hashrate),
                Best = group.Max(w => w.Stats.BestShare?.Difficulty),
                LastShareAt = group.Max(w => w.Stats.LastShareAt),
            })
            .OrderByDescending(w => w.Hashrate)
            .ThenByDescending(w => w.LastShareAt)
            .ThenBy(w => w.Name, StringComparer.Ordinal)
            .Take(Shown)
            .ToList();

        // Two people may both call a machine "rig1"; the end of the address then tells them apart.
        //
        // umbrelOS 2.0 draws an entry's subtext small and above its text, so the name goes there and the
        // figures in the text: it reads as a label over its value, like the other widgets.
        var shared = fastest.GroupBy(w => w.Name, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
        var items = fastest.Select(w => new ListItem(
            Text: w.Best is { } best ? $"{Display.ShortHashrate(w.Hashrate)} · best {Display.ShortDifficulty(best)}" : Display.ShortHashrate(w.Hashrate),
            Subtext: shared.Contains(w.Name) ? $"{w.Name} ({w.Address[^Math.Min(AddressEndLength, w.Address.Length)..]})" : w.Name));

        return Task.FromResult<object>(new ListResponse([.. items]));
    }
}
