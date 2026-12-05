namespace HashForge.Web.Widgets;

/// <summary>umbrelOS's "list" widget: up to three entries of two lines each.</summary>
public sealed record ListResponse(IReadOnlyList<ListItem> Items)
{
    public string Type { get; } = "list";

    public string Refresh { get; } = WidgetRefresh.Interval;

    /// <summary>The page of the app that tapping the widget opens; empty for its front page.</summary>
    public string Link { get; } = string.Empty;

    /// <summary>Shown in place of the list while it is empty.</summary>
    public string NoItemsText { get; } = "No miners yet";
}
