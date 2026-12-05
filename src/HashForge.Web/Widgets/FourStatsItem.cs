namespace HashForge.Web.Widgets;

/// <summary>One figure: what it is, its value and, where it has one, its unit.</summary>
public sealed record FourStatsItem(string Title, string Text, string Subtext = "");
