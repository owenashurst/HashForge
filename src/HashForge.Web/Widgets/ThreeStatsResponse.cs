namespace HashForge.Web.Widgets;

/// <summary>umbrelOS's "three-stats" widget: three figures, each under an icon.</summary>
public sealed record ThreeStatsResponse(IReadOnlyList<ThreeStatsItem> Items)
{
    public string Type { get; } = "three-stats";

    public string Refresh { get; } = WidgetRefresh.Interval;

    /// <summary>The page of the app that tapping the widget opens; empty for its front page.</summary>
    public string Link { get; } = string.Empty;
}
