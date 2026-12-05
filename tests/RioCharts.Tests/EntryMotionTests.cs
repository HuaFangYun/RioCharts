using System.Globalization;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;

namespace RioCharts.Tests;

/// <summary>Entry animations: series groups say how they move in, and from where.</summary>
public class EntryMotionTests
{
    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static readonly LayoutOptions Options = new() { Width = 640, Height = 320, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Products = ["Trail shoe", "Rain jacket", "Headlamp"];

    private static GroupNode Series(ChartLayoutResult layout, string id) =>
        All(layout.Scene.Series).OfType<GroupNode>().Single(g => g.Key == "series:" + id);

    private static float Zero(ChartLayoutResult layout, int coord) =>
        All(layout.Scene.Static).OfType<PathNode>().Single(n => n.Class == "rio-baseline").Path.Coords[coord];

    private static ChartLayoutResult Layout(bool horizontal, SeriesType type, params double[] values) => ChartLayout.Compute(
        new ChartDefinition { Horizontal = horizontal, Series = [new SeriesOptions { Id = "s", Type = type }] },
        new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(Products, values) },
        Options);

    [Fact]
    public void Columns_grow_from_the_zero_line_also_with_negative_values()
    {
        var layout = Layout(false, SeriesType.Bar, 30, -10, 20);

        var entry = Series(layout, "s").Entry;
        Assert.Equal(EntryKind.GrowY, entry?.Kind);
        Assert.Equal(Zero(layout, 1), entry!.Origin.Y, 0.5);
        Assert.True(entry.Origin.Y > layout.Plot.Y && entry.Origin.Y < layout.Plot.Bottom); // not the bottom edge
    }

    [Fact]
    public void Horizontal_bars_grow_from_the_zero_line()
    {
        var layout = Layout(true, SeriesType.Bar, 30, -10, 20);

        var entry = Series(layout, "s").Entry;
        Assert.Equal(EntryKind.GrowX, entry?.Kind);
        Assert.Equal(Zero(layout, 0), entry!.Origin.X, 0.5);
    }

    [Theory]
    [InlineData(SeriesType.Line)]
    [InlineData(SeriesType.Area)]
    [InlineData(SeriesType.Scatter)]
    public void Other_cartesian_series_are_revealed(SeriesType type)
    {
        Assert.Equal(EntryKind.Reveal, Series(Layout(false, type, 3, 1, 2), "s").Entry?.Kind);
    }

    [Fact]
    public void Pies_turn_in_around_their_center()
    {
        var layout = Layout(false, SeriesType.Pie, 3, 1, 2);

        var entry = Series(layout, "s").Entry;
        Assert.Equal(EntryKind.Spin, entry?.Kind);
        Assert.Equal(layout.Plot.CenterX, entry!.Origin.X, 1);
    }

    [Fact]
    public void Charts_without_a_motion_of_their_own_fade()
    {
        var heatmap = All(Layout(false, SeriesType.Heatmap, 3, 1, 2).Scene.Series).OfType<GroupNode>().Single(g => g.Key == "series:heatmap");
        Assert.Null(heatmap.Entry);
    }
}
