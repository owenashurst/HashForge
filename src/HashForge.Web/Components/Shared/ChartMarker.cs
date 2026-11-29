namespace HashForge.Web.Components.Shared;

/// <summary>A moment worth pointing out on a chart, such as a block being found.</summary>
/// <param name="Label">What happened, e.g. "Block 850,001 found".</param>
/// <param name="Href">Where to read more, relative to the site; null when there is nowhere to go.</param>
public sealed record ChartMarker(ChartMarkerKind Kind, DateTimeOffset At, string Label, string? Href = null);
