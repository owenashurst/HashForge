namespace HashForge.Web.Widgets;

/// <summary>umbrelOS's "four-stats" widget: a grid of four titled figures.</summary>
public sealed record FourStatsResponse(IReadOnlyList<FourStatsItem> Items)
{
    public string Type { get; } = "four-stats";

    public string Refresh { get; } = WidgetRefresh.Interval;

    /// <summary>The page of the app that tapping the widget opens; empty for its front page.</summary>
    public string Link { get; } = string.Empty;
}
