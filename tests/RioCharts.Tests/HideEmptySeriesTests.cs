using System.Globalization;
using RioCharts.AI;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;

namespace RioCharts.Tests;

public class HideEmptySeriesTests
{
    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static readonly LayoutOptions Options = new() { Width = 640, Height = 360, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Regions = ["North", "South", "East"];

    private static ChartDefinition Bars(EmptySeries hide) => new()
    {
        HideEmptySeries = hide,
        Series =
        [
            new SeriesOptions { Id = "a", Name = "Apples", Type = SeriesType.Bar },
            new SeriesOptions { Id = "b", Name = "Bananas", Type = SeriesType.Bar },
            new SeriesOptions { Id = "c", Name = "Cherries", Type = SeriesType.Bar },
            new SeriesOptions { Id = "d", Name = "Dates", Type = SeriesType.Bar },
        ],
    };

    private static readonly Dictionary<string, SeriesData> Sales = new()
    {
        ["a"] = SeriesData.FromCategories(Regions, [12, 8, 5]),
        ["b"] = SeriesData.FromCategories(Regions, [double.NaN, double.NaN, double.NaN]), // no data
        ["c"] = SeriesData.FromCategories(Regions, [0, 0, double.NaN]), // only zeros
        ["d"] = SeriesData.FromCategories(Regions, [3, 0, 7]),
    };

    private static List<RectNode> BarsOf(ChartLayoutResult r, string id) =>
        All(r.Scene.Series).Where(n => n is GroupNode g && g.Key == "series:" + id).SelectMany(All).OfType<RectNode>().ToList();

    [Fact]
    public void By_default_every_series_stays()
    {
        var layout = ChartLayout.Compute(Bars(EmptySeries.None), Sales, Options);

        Assert.Equal(["Apples", "Bananas", "Cherries", "Dates"], layout.Legend.Select(e => e.Label));
        Assert.True(layout.Legend[1].IsEmpty);
    }

    [Fact]
    public void NoData_leaves_out_series_without_values()
    {
        var layout = ChartLayout.Compute(Bars(EmptySeries.NoData), Sales, Options);

        Assert.Equal(["Apples", "Cherries", "Dates"], layout.Legend.Select(e => e.Label));
        Assert.DoesNotContain(layout.Tooltip.Series, s => s.Name == "Bananas");
    }

    [Fact]
    public void NoDataOrZero_also_leaves_out_series_of_zeros()
    {
        var layout = ChartLayout.Compute(Bars(EmptySeries.NoDataOrZero), Sales, Options);

        Assert.Equal(["Apples", "Dates"], layout.Legend.Select(e => e.Label));
        Assert.Empty(BarsOf(layout, "b"));
        Assert.Empty(BarsOf(layout, "c"));
        Assert.Equal(["Apples", "Dates"], layout.Tooltip.Series.Select(s => s.Name));
    }

    [Fact]
    public void A_series_with_some_zeros_stays()
    {
        var layout = ChartLayout.Compute(Bars(EmptySeries.NoDataOrZero), Sales, Options);

        Assert.Contains(layout.Legend, e => e.SeriesId == "d"); // 3, 0, 7
    }

    [Fact]
    public void Series_keep_the_color_of_their_place()
    {
        var all = ChartLayout.Compute(Bars(EmptySeries.None), Sales, Options);
        var hidden = ChartLayout.Compute(Bars(EmptySeries.NoDataOrZero), Sales, Options);

        Assert.Equal(all.Legend.Single(e => e.SeriesId == "d").Color, hidden.Legend.Single(e => e.SeriesId == "d").Color);
        Assert.Equal(ThemeTokens.Series(3), hidden.Legend.Single(e => e.SeriesId == "d").Color);
    }

    [Fact]
    public void Left_out_bars_free_their_slots()
    {
        var hidden = ChartLayout.Compute(Bars(EmptySeries.NoDataOrZero), Sales, Options);
        var two = ChartLayout.Compute(
            Bars(EmptySeries.None) with { Series = [.. Bars(EmptySeries.None).Series.Where(s => s.Id is "a" or "d")] }, Sales, Options);

        Assert.Equal(BarsOf(two, "a").Select(b => b.Bounds), BarsOf(hidden, "a").Select(b => b.Bounds));
        Assert.Equal(BarsOf(two, "d").Select(b => b.Bounds), BarsOf(hidden, "d").Select(b => b.Bounds));
    }

    [Fact]
    public void The_auto_legend_counts_only_the_series_left()
    {
        var spec = Bars(EmptySeries.NoData) with { Series = [.. Bars(EmptySeries.None).Series.Take(2)] }; // Apples and an empty Bananas

        var layout = ChartLayout.Compute(spec, Sales, Options);
        var kept = ChartLayout.Compute(spec with { HideEmptySeries = EmptySeries.None }, Sales, Options);

        Assert.DoesNotContain(All(layout.Scene.Static), n => n.Class == "rio-legend");
        Assert.Contains(All(kept.Scene.Static), n => n.Class == "rio-legend");
    }

    [Fact]
    public void When_every_series_is_left_out_the_chart_shows_its_empty_state()
    {
        var spec = Bars(EmptySeries.NoDataOrZero) with { Series = [.. Bars(EmptySeries.None).Series.Skip(1).Take(2)] };

        var layout = ChartLayout.Compute(spec, Sales, Options);

        Assert.False(layout.HasData);
        Assert.Empty(layout.Legend);
    }

    [Fact]
    public void Range_series_count_their_low_values()
    {
        var spec = new ChartDefinition
        {
            HideEmptySeries = EmptySeries.NoDataOrZero,
            Series = [new SeriesOptions { Id = "r", Type = SeriesType.RangeArea }, new SeriesOptions { Id = "a" }],
        };
        var data = new Dictionary<string, SeriesData>
        {
            ["r"] = SeriesData.FromCategories(Regions, [0, 0, 0]).WithLow([-2, -1, 0]),
            ["a"] = SeriesData.FromCategories(Regions, [1, 2, 3]),
        };

        var layout = ChartLayout.Compute(spec, data, Options);

        Assert.Contains(layout.Legend, e => e.SeriesId == "r");
    }

    [Theory]
    [InlineData("noData", EmptySeries.NoData)]
    [InlineData("noDataOrZero", EmptySeries.NoDataOrZero)]
    [InlineData("none", EmptySeries.None)]
    public void A_json_definition_reads_it(string word, EmptySeries expected)
    {
        var parsed = ChartDefinitionJson.Parse($$"""{ "hideEmptySeries": "{{word}}", "series": [ { "x": "t", "y": "v" } ] }""");

        Assert.Empty(parsed.Errors);
        Assert.Equal(expected, parsed.Definition!.HideEmptySeries);
    }

    [Fact]
    public void Saving_writes_it_only_when_set()
    {
        Assert.DoesNotContain("hideEmptySeries", ChartDefinitionJson.Serialize(new ChartDefinition()), StringComparison.Ordinal);
        Assert.Contains("\"hideEmptySeries\": \"noDataOrZero\"",
            ChartDefinitionJson.Serialize(new ChartDefinition { HideEmptySeries = EmptySeries.NoDataOrZero }), StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_json_value_is_an_error()
    {
        var parsed = ChartDefinitionJson.Parse("""{ "hideEmptySeries": "sometimes", "series": [ { "x": "t", "y": "v" } ] }""");

        Assert.Contains(parsed.Errors, e => e.Path == "hideEmptySeries");
    }

    [Fact]
    public void Razor_from_a_definition_sets_the_parameter()
    {
        var spec = ChartDefinitionJson.Parse("""{ "hideEmptySeries": "noData", "series": [ { "x": "t", "y": "v" } ] }""").Definition!;

        Assert.Contains(" HideEmptySeries=\"EmptySeries.NoData\"", ChartRazor.FromDefinition(spec, "Reading", "readings"), StringComparison.Ordinal);
        Assert.DoesNotContain("HideEmptySeries", ChartRazor.FromDefinition(spec with { HideEmptySeries = EmptySeries.None }, "Reading", "readings"), StringComparison.Ordinal);
    }
}
