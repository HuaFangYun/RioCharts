using System.Globalization;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;

namespace RioCharts.Tests;

/// <summary><see cref="SeriesOptions.Sort"/> on series types without a category axis, and where it does not apply.</summary>
public class SortTests
{
    private static readonly LayoutOptions Options = new() { Width = 640, Height = 360, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Fruit = ["Apples", "Bananas", "Cherries", "Dates"];

    private static Dictionary<string, SeriesData> Data(params double[] y) => new() { ["s"] = SeriesData.FromCategories(Fruit, y) };

    private static ChartLayoutResult Layout(SeriesType type, ChartSort? sort, params double[] y) =>
        ChartLayout.Compute(new ChartDefinition { Series = [new SeriesOptions { Id = "s", Type = type, Sort = sort }] }, Data(y), Options);

    [Theory]
    [InlineData(SeriesType.Pie)]
    [InlineData(SeriesType.RadialBar)]
    public void Slices_follow_the_sort(SeriesType type)
    {
        var none = Layout(type, null, 20, 50, 10, 30);
        var descending = Layout(type, ChartSort.Descending, 20, 50, 10, 30);
        var ascending = Layout(type, ChartSort.Ascending, 20, 50, 10, 30);

        Assert.Equal(["Apples", "Bananas", "Cherries", "Dates"], none.Legend.Select(e => e.Label));
        Assert.Equal(["Bananas", "Dates", "Apples", "Cherries"], descending.Legend.Select(e => e.Label));
        Assert.Equal(["Cherries", "Apples", "Dates", "Bananas"], ascending.Legend.Select(e => e.Label));
        Assert.Equal(["Bananas", "Dates", "Apples", "Cherries"], descending.Tooltip.Slices.Select(s => s.Label));
    }

    [Fact]
    public void Sorted_slices_take_the_palette_in_their_new_order()
    {
        var layout = Layout(SeriesType.Pie, ChartSort.Descending, 20, 50, 10, 30);

        Assert.Equal(ThemeTokens.Series(0), layout.Legend[0].Color); // the largest slice, Bananas
    }

    [Fact]
    public void Radar_spokes_follow_the_sort()
    {
        var layout = Layout(SeriesType.Radar, ChartSort.Descending, 20, 50, 10, 30);

        Assert.Equal(["Bananas", "Dates", "Apples", "Cherries"], layout.Tooltip.Series.Single().XLabels);
    }

    [Fact]
    public void Funnel_stages_follow_the_sort()
    {
        var layout = Layout(SeriesType.Funnel, ChartSort.Descending, 20, 50, 10, 30);

        Assert.Equal(["Bananas", "Dates", "Apples", "Cherries"], layout.Tooltip.Series.Single().XLabels);
    }

    [Fact]
    public void Bullets_follow_the_sort()
    {
        var layout = Layout(SeriesType.Bullet, ChartSort.Ascending, 20, 50, 10, 30);

        Assert.Equal(["Cherries", "Apples", "Dates", "Bananas"], layout.Tooltip.Series.Single().XLabels);
    }

    [Fact]
    public void Box_plots_order_their_categories_by_median()
    {
        var spec = new ChartDefinition { Series = [new SeriesOptions { Id = "s", Type = SeriesType.BoxPlot, Sort = ChartSort.Descending }] };
        var boxes = new[] { (1, 2, 3, 4, 5), (5, 6, 7, 8, 9), (0, 1, 2, 3, 4), (3, 4, 5, 6, 7) }
            .Select(b => BoxSummary.FromFiveNumbers(b.Item1, b.Item2, b.Item3, b.Item4, b.Item5, null, 0)).ToArray();
        var data = new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(Fruit, [3, 7, 2, 5]).WithBox(boxes) };

        var layout = ChartLayout.Compute(spec, data, Options);

        Assert.Equal(["Bananas", "Dates", "Apples", "Cherries"], layout.Tooltip.Series.Single().XLabels);
    }

    [Fact]
    public void Ties_and_missing_values_keep_their_order_missing_last()
    {
        var layout = Layout(SeriesType.Funnel, ChartSort.Descending, 30, double.NaN, 30, 50);

        Assert.Equal(["Dates", "Apples", "Cherries"], layout.Tooltip.Series.Single().XLabels);

        var pie = Layout(SeriesType.Pie, ChartSort.Ascending, 30, double.NaN, 30, 10);
        Assert.Equal(["Dates", "Apples", "Cherries"], pie.Tooltip.Slices.Select(s => s.Label));
    }

    [Fact]
    public void A_waterfall_ignores_sort_and_says_so()
    {
        var sorted = Layout(SeriesType.Waterfall, ChartSort.Descending, 20, -5, 10, 30);
        var plain = Layout(SeriesType.Waterfall, null, 20, -5, 10, 30);

        Assert.Equal(plain.Tooltip.Series.Single().XLabels, sorted.Tooltip.Series.Single().XLabels);
        Assert.Contains(sorted.Warnings, w => w.Contains("sort is ignored", StringComparison.Ordinal));
        Assert.DoesNotContain(plain.Warnings, w => w.Contains("sort", StringComparison.Ordinal));
    }

    private static readonly Dictionary<string, ChartDataset> Sales = new()
    {
        ["d"] = ChartDataset.FromCsv("d", "fruit,amount\nApples,20\nBananas,50\nCherries,10\nDates,30"),
    };

    [Fact]
    public void A_json_pie_sorts()
    {
        var bound = ChartDefinitionBinder.Bind(
            ChartDefinitionJson.Parse("""{ "dataset": "d", "series": [ { "type": "pie", "x": "fruit", "y": "amount", "sort": "descending" } ] }""").Definition!, Sales);

        var layout = ChartLayout.Compute(bound.Definition, bound.Data, Options);

        Assert.Equal(["Bananas", "Dates", "Apples", "Cherries"], layout.Legend.Select(e => e.Label));
    }

    [Fact]
    public void A_json_waterfall_keeps_its_steps()
    {
        var bound = ChartDefinitionBinder.Bind(
            ChartDefinitionJson.Parse("""{ "dataset": "d", "series": [ { "type": "waterfall", "x": "fruit", "y": "amount", "sort": "descending" } ] }""").Definition!, Sales);

        var layout = ChartLayout.Compute(bound.Definition, bound.Data, Options);

        Assert.Equal(["Apples", "Bananas", "Cherries", "Dates"], layout.Tooltip.Series.Single().XLabels.Take(4));
        Assert.Contains(layout.Warnings, w => w.Contains("sort is ignored", StringComparison.Ordinal));
    }
}
