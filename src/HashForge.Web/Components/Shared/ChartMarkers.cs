using HashForge.Domain.Formatting;
using HashForge.Mining.Shares;
using HashForge.Mining.Statistics;

namespace HashForge.Web.Components.Shared;

/// <summary>Builds the moments a hashrate chart points out: the best share, and each block found.</summary>
public static class ChartMarkers
{
    /// <summary>
    /// Only blocks the node accepted are marked. A refused one is listed on the blocks page with its reason,
    /// and would read on a chart as a win.
    /// </summary>
    public static IReadOnlyList<ChartMarker> For(BestShare? bestShare, IEnumerable<FoundBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        List<ChartMarker> markers =
        [
            .. blocks.Where(b => b.Accepted).Select(b => new ChartMarker(
                ChartMarkerKind.Block, b.FoundAt, $"Block {Display.Count(b.Height)} found", $"block/{b.Hash}")),
        ];
        if (bestShare is not null)
        {
            markers.Add(new ChartMarker(ChartMarkerKind.BestShare, bestShare.Timestamp, $"Best share {Display.Difficulty(bestShare.Difficulty)}"));
        }

        return markers;
    }
}
