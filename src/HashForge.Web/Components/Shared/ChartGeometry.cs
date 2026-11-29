using HashForge.Mining.History;

namespace HashForge.Web.Components.Shared;

/// <summary>Maps hashrate samples onto a chart area.</summary>
public static class ChartGeometry
{
    private static readonly double[] NiceSteps = [1, 2, 5, 10];

    /// <summary>Rounds a maximum up to 1, 2 or 5 times a power of ten so the axis ends on a clean number.</summary>
    public static double NiceMaximum(double maximum)
    {
        if (!double.IsFinite(maximum) || maximum <= 0)
        {
            return 1;
        }

        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(maximum)));
        return NiceSteps.Select(step => step * magnitude).First(candidate => candidate >= maximum);
    }

    /// <summary>
    /// How far along a span of time a moment falls, from 0 at its start to 1 at its end. Null when the moment
    /// is outside the span, or the span has no length to be part-way along.
    /// </summary>
    public static double? Along(DateTimeOffset moment, DateTimeOffset start, DateTimeOffset end)
    {
        var span = (end - start).TotalSeconds;
        if (span <= 0 || moment < start || moment > end)
        {
            return null;
        }

        return (moment - start).TotalSeconds / span;
    }

    /// <summary>Places samples left to right by time and bottom to top by hashrate, with zero on the baseline.</summary>
    public static IReadOnlyList<ChartPoint> Plot(IReadOnlyList<PoolHistorySample> samples, ChartArea area, double axisMaximum)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(area);
        if (samples.Count == 0)
        {
            return [];
        }

        var start = samples[0].Timestamp;
        var span = (samples[^1].Timestamp - start).TotalSeconds;
        return
        [
            .. samples.Select(sample =>
            {
                var along = span <= 0 ? 0 : (sample.Timestamp - start).TotalSeconds / span;
                var up = axisMaximum <= 0 ? 0 : Math.Clamp(sample.Hashrate / axisMaximum, 0, 1);
                return new ChartPoint(area.Left + (along * area.Width), area.Bottom - (up * area.Height), sample);
            }),
        ];
    }

    /// <summary>
    /// Divides a chart into one strip per reading, each reaching halfway to its neighbours, so that the
    /// reading nearest the pointer can be shown without the pointer having to land on a small dot.
    /// </summary>
    public static IReadOnlyList<ChartColumn> Columns(IReadOnlyList<ChartPoint> points, ChartArea area)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(area);
        return
        [
            .. points.Select((point, index) =>
            {
                var left = index == 0 ? area.Left : (points[index - 1].X + point.X) / 2;
                var right = index == points.Count - 1 ? area.Right : (point.X + points[index + 1].X) / 2;
                var width = right - left;
                return new ChartColumn(left, width, width <= 0 ? 0 : (point.X - left) / width * 100, point);
            }),
        ];
    }
}
