namespace HashForge.Web.Components.Shared;

/// <summary>
/// The strip of a chart nearest one reading, edge to edge, so pointing anywhere in the chart lands on a reading.
/// </summary>
/// <param name="Left">Where the strip starts, in the same units as the points.</param>
/// <param name="PointOffsetPercent">How far across the strip its reading sits, from 0 to 100.</param>
public sealed record ChartColumn(double Left, double Width, double PointOffsetPercent, ChartPoint Point);
