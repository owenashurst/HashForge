using HashForge.Mining.History;
using HashForge.Web.Components.Shared;

namespace HashForge.Web.UnitTests;

public sealed class ChartGeometryTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(double.NaN, 1)]
    [InlineData(1, 1)]
    [InlineData(1.1, 2)]
    [InlineData(3, 5)]
    [InlineData(7, 10)]
    [InlineData(2.4e12, 5e12)]
    public void GIVEN_NiceMaximum_WHEN_ValueGiven_THEN_RoundsUpToOneTwoOrFiveTimesPowerOfTen(double maximum, double expected)
    {
        Assert.Equal(expected, ChartGeometry.NiceMaximum(maximum), precision: 3);
    }

    [Fact]
    public void GIVEN_Plot_WHEN_SamplesSpanTimeAndValue_THEN_PointsFillAreaWithZeroOnBaseline()
    {
        var area = new ChartArea(Left: 10, Top: 20, Width: 100, Height: 50);
        PoolHistorySample[] samples =
        [
            new("p", Now, 0, 1, 1),
            new("p", Now.AddMinutes(5), 50, 1, 1),
            new("p", Now.AddMinutes(10), 100, 1, 1),
        ];

        var points = ChartGeometry.Plot(samples, area, axisMaximum: 100);

        Assert.Equal([(10d, 70d), (60d, 45d), (110d, 20d)], points.Select(p => (p.X, p.Y)));
        Assert.Same(samples[1], points[1].Sample);
        Assert.Equal((110d, 70d), (area.Right, area.Bottom));
    }

    [Fact]
    public void GIVEN_Plot_WHEN_NoSamplesOrDegenerateRanges_THEN_DoesNotDivideByZero()
    {
        var area = new ChartArea(0, 0, 100, 50);

        Assert.Empty(ChartGeometry.Plot([], area, 100));
        var single = ChartGeometry.Plot([new PoolHistorySample("p", Now, 500, 1, 1)], area, axisMaximum: 0);
        Assert.Equal((0d, 50d), (single[0].X, single[0].Y));
    }

    [Theory]
    [InlineData(0, 0d)]
    [InlineData(15, 0.25)]
    [InlineData(60, 1d)]
    public void GIVEN_Along_WHEN_MomentIsWithinTheSpan_THEN_ReturnsHowFarThroughItFalls(int minutes, double expected)
    {
        Assert.Equal(expected, ChartGeometry.Along(Now.AddMinutes(minutes), Now, Now.AddHours(1))!.Value, precision: 9);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(61)]
    public void GIVEN_Along_WHEN_MomentIsOutsideTheSpan_THEN_ReturnsNull(int minutes)
    {
        Assert.Null(ChartGeometry.Along(Now.AddMinutes(minutes), Now, Now.AddHours(1)));
    }

    [Fact]
    public void GIVEN_Along_WHEN_SpanHasNoLength_THEN_ReturnsNull()
    {
        Assert.Null(ChartGeometry.Along(Now, Now, Now));
    }

    [Fact]
    public void GIVEN_Columns_WHEN_ReadingsAreUnevenlySpaced_THEN_EachStripReachesHalfwayToItsNeighboursAndTheyFillTheArea()
    {
        var area = new ChartArea(Left: 0, Top: 0, Width: 100, Height: 100);
        PoolHistorySample[] samples =
        [
            new("p", Now, 1, 1, 1), new("p", Now.AddMinutes(20), 1, 1, 1), new("p", Now.AddMinutes(100), 1, 1, 1),
        ];

        var columns = ChartGeometry.Columns(ChartGeometry.Plot(samples, area, axisMaximum: 1), area);

        Assert.Equal([0d, 10d, 60d], columns.Select(c => c.Left));
        Assert.Equal([10d, 50d, 40d], columns.Select(c => c.Width));
        Assert.Equal([0d, 20d, 100d], columns.Select(c => c.PointOffsetPercent));
    }

    [Fact]
    public void GIVEN_Columns_WHEN_NoReadings_THEN_ReturnsNone()
    {
        Assert.Empty(ChartGeometry.Columns([], new ChartArea(0, 0, 100, 100)));
    }
}
