using System.Globalization;
using RioCharts.AI;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;

namespace RioCharts.Tests;

/// <summary><see cref="StackMode.Stacked"/>: stacking set once on the axis; <c>Stack</c> names only split stacks (#127).</summary>
public class AxisStackingTests
{
    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static readonly LayoutOptions Options = new() { Width = 640, Height = 320, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Quarters = ["Q1", "Q2"];

    private static readonly Dictionary<string, SeriesData> Data = new()
    {
        ["a"] = SeriesData.FromCategories(Quarters, [10.0, 20]),
        ["b"] = SeriesData.FromCategories(Quarters, [30.0, 40]),
        ["c"] = SeriesData.FromCategories(Quarters, [5.0, 5]),
    };

    private static SeriesOptions Bar(string id, string? stack = null) => new() { Id = id, Type = SeriesType.Bar, Stack = stack };

    private static ChartLayoutResult Layout(StackMode stacking, params SeriesOptions[] series) =>
        ChartLayout.Compute(new ChartDefinition { Y = new AxisOptions { Stacking = stacking }, Series = series },
            Data.Where(d => series.Any(s => s.Id == d.Key)).ToDictionary(), Options);

    private static List<RectNode> Bars(ChartLayoutResult r, string id) =>
        All(r.Scene.Series).Where(n => n is GroupNode g && g.Key == "series:" + id).SelectMany(All).OfType<RectNode>().ToList();

    private static bool SameSlot(ChartLayoutResult r, string a, string b) => Math.Abs(Bars(r, a)[0].Bounds.X - Bars(r, b)[0].Bounds.X) < 0.5;

    [Fact]
    public void A_stacked_axis_stacks_its_series_without_stack_names()
    {
        var layout = Layout(StackMode.Stacked, Bar("a"), Bar("b"));

        Assert.True(SameSlot(layout, "a", "b"));
        var (a, b) = (Bars(layout, "a")[0], Bars(layout, "b")[0]);
        Assert.Equal(a.Bounds.Y, b.Bounds.Y + b.Bounds.Height, 2.0); // b sits on top of a (a 1 px gap between segments)
        Assert.True(layout.YScale.DomainMax >= 60); // the axis reaches the largest total, 20 + 40
    }

    [Fact]
    public void Stack_names_split_a_stacked_axis_into_stacks_side_by_side()
    {
        var layout = Layout(StackMode.Stacked, Bar("a", "x"), Bar("b", "x"), Bar("c", "y"));

        Assert.True(SameSlot(layout, "a", "b"));
        Assert.False(SameSlot(layout, "a", "c"));
    }

    [Fact]
    public void Without_stacking_series_are_side_by_side()
    {
        var layout = Layout(StackMode.None, Bar("a"), Bar("b"));

        Assert.False(SameSlot(layout, "a", "b"));
    }

    [Fact]
    public void Series_that_share_a_stack_name_still_stack_on_an_axis_without_stacking()
    {
        // The 1.0 way (Stack names alone), kept until 2.0.
        var layout = Layout(StackMode.None, Bar("a", "s"), Bar("b", "s"));

        Assert.True(SameSlot(layout, "a", "b"));
    }

    [Fact]
    public void Normal_is_none()
    {
#pragma warning disable CS0618 // the obsolete name stays readable until 2.0
        Assert.Equal(StackMode.None, StackMode.Normal);
#pragma warning restore CS0618
        Assert.Equal(StackMode.None, new AxisOptions().Stacking);
    }

    [Theory]
    [InlineData("stacked", StackMode.Stacked)]
    [InlineData("values", StackMode.Stacked)]
    [InlineData("percent", StackMode.Percent)]
    [InlineData("none", StackMode.None)]
    [InlineData("normal", StackMode.None)]
    public void Json_reads_the_stacking_words(string word, StackMode expected)
    {
        var parsed = ChartDefinitionJson.Parse($$"""{ "y": { "stacking": "{{word}}" }, "series": [ { "type": "bar", "x": "q", "y": "v" } ] }""");

        Assert.Empty(parsed.Errors);
        Assert.Equal(expected, parsed.Definition!.Y.Stacking);
    }

    [Fact]
    public void Json_writes_stacked_and_leaves_none_out()
    {
        var stacked = ChartDefinitionJson.Serialize(new ChartDefinition { Y = new AxisOptions { Stacking = StackMode.Stacked } });
        var none = ChartDefinitionJson.Serialize(new ChartDefinition());

        Assert.Contains("\"stacking\": \"stacked\"", stacked, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stacking", none, StringComparison.Ordinal);
        Assert.DoesNotContain("normal", none, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Razor_writes_the_axis_stacking()
    {
        var spec = ChartDefinitionJson.Parse("""{ "y": { "stacking": "stacked" }, "series": [ { "type": "bar", "x": "quarter", "y": "sales" } ] }""").Definition!;

        Assert.Contains("Stacking = StackMode.Stacked", ChartRazor.FromDefinition(spec, "Sale", "sales"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_stacked_axis_warns_about_series_it_cannot_stack()
    {
        var layout = ChartLayout.Compute(
            new ChartDefinition { Y = new AxisOptions { Stacking = StackMode.Stacked }, Series = [Bar("a"), new SeriesOptions { Id = "s", Type = SeriesType.Scatter }] },
            new Dictionary<string, SeriesData> { ["a"] = Data["a"], ["s"] = SeriesData.FromCategories(Quarters, [1.0, 2]) }, Options);

        Assert.Contains(layout.Warnings, w => w.Contains("a stacked axis stacks line, area and bar series", StringComparison.Ordinal));
    }
}
