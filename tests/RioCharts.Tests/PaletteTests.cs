using System.Globalization;
using System.Text.RegularExpressions;
using RioCharts.AI;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;
using RioCharts.Skia;

namespace RioCharts.Tests;

/// <summary><see cref="ChartDefinition.Palette"/>: the chart's own colors by position (#121).</summary>
public class PaletteTests
{
    private static readonly LayoutOptions Options = new() { Width = 640, Height = 320, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Quarters = ["Q1", "Q2"];

    private static readonly string[] Products = ["Shoes", "Clothing", "Gear"];

    private static string Svg(ChartDefinition spec, Dictionary<string, SeriesData> data) =>
        SvgExporter.Write(ChartLayout.Compute(spec, data, Options).Scene, ExportTheme.Light, "sans-serif", "#ffffff");

    private static int Count(string svg, string color) => Regex.Count(svg, Regex.Escape(color), RegexOptions.IgnoreCase);

    private static Dictionary<string, SeriesData> ThreeBars() => new()
    {
        ["a"] = SeriesData.FromCategories(Quarters, [10.0, 20]),
        ["b"] = SeriesData.FromCategories(Quarters, [30.0, 40]),
        ["c"] = SeriesData.FromCategories(Quarters, [5.0, 5]),
    };

    private static SeriesOptions Bar(string id, string? color = null) => new() { Id = id, Type = SeriesType.Bar, Color = color };

    [Fact]
    public void Series_take_the_palette_colors_in_order_and_repeat_them()
    {
        var layout = ChartLayout.Compute(
            new ChartDefinition { Palette = ["#112233", "#445566"], Series = [Bar("a"), Bar("b"), Bar("c")] }, ThreeBars(), Options);

        var colors = layout.Tooltip.Series.ToDictionary(s => s.Id, s => s.Color);
        Assert.Equal("#112233", colors["a"]);
        Assert.Equal("#445566", colors["b"]);
        Assert.Equal("#112233", colors["c"]);
    }

    [Fact]
    public void A_series_color_wins_over_the_palette_and_keeps_the_others_in_place()
    {
        var layout = ChartLayout.Compute(
            new ChartDefinition { Palette = ["#112233", "#445566"], Series = [Bar("a", "#abcdef"), Bar("b")] }, ThreeBars(), Options);

        var colors = layout.Tooltip.Series.ToDictionary(s => s.Id, s => s.Color);
        Assert.Equal("#abcdef", colors["a"]);
        Assert.Equal("#445566", colors["b"]);
    }

    [Fact]
    public void Without_a_palette_series_use_the_theme_tokens()
    {
        foreach (var palette in new IReadOnlyList<string>?[] { null, [] })
        {
            var layout = ChartLayout.Compute(new ChartDefinition { Palette = palette, Series = [Bar("a"), Bar("b")] }, ThreeBars(), Options);

            Assert.Equal(["--rio-series-1", "--rio-series-2"], layout.Tooltip.Series.Select(s => s.Color));
        }
    }

    [Fact]
    public void Theme_variables_and_blank_entries_work()
    {
        var layout = ChartLayout.Compute(
            new ChartDefinition { Palette = ["--rio-negative", " ", " #445566 "], Series = [Bar("a"), Bar("b"), Bar("c")] }, ThreeBars(), Options);

        Assert.Equal(["--rio-negative", "--rio-series-2", "#445566"], layout.Tooltip.Series.Select(s => s.Color));
    }

    [Fact]
    public void Pie_slices_take_the_palette_by_position()
    {
        var data = new Dictionary<string, SeriesData> { ["mix"] = SeriesData.FromCategories(Products, [50.0, 30, 20]) };
        var svg = Svg(new ChartDefinition { Palette = ["#112233", "#445566"], Series = [new SeriesOptions { Id = "mix", Type = SeriesType.Pie }] }, data);

        Assert.True(Count(svg, "#112233") >= 2, "slice 1 and slice 3 (the palette repeats)");
        Assert.True(Count(svg, "#445566") >= 1, "slice 2");
        Assert.DoesNotContain("#4269d0", svg, StringComparison.OrdinalIgnoreCase); // the light theme's first series color
    }

    [Fact]
    public void Funnel_stages_take_the_palette()
    {
        var data = new Dictionary<string, SeriesData> { ["f"] = SeriesData.FromCategories(Products, [100.0, 60, 30]) };
        var svg = Svg(new ChartDefinition { Palette = ["#112233", "#445566", "#778899"], Series = [new SeriesOptions { Id = "f", Type = SeriesType.Funnel }] }, data);

        Assert.Contains("#112233", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#445566", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#778899", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Json_reads_a_list_or_one_comma_separated_string()
    {
        var list = ChartDefinitionJson.Parse("""{ "palette": ["#112233", "#445566"], "series": [] }""");
        var text = ChartDefinitionJson.Parse("""{ "palette": "#112233, #445566", "series": [] }""");

        Assert.Empty(list.Errors);
        Assert.Empty(text.Errors);
        Assert.Equal(["#112233", "#445566"], list.Definition!.Palette!);
        Assert.Equal(["#112233", "#445566"], text.Definition!.Palette!);
    }

    [Fact]
    public void Json_round_trips_the_palette()
    {
        var spec = new ChartDefinition { Palette = ["#112233", "--rio-negative"] };

        var back = ChartDefinitionJson.Parse(ChartDefinitionJson.Serialize(spec)).Definition!;

        Assert.Equal(spec.Palette, back.Palette!);
    }

    [Fact]
    public void Razor_writes_the_palette_as_an_array()
    {
        var razor = ChartRazor.FromDefinition(new ChartDefinition { Palette = ["#112233", "--rio-negative"], Series = [Bar("a")] });

        Assert.Contains("Palette=\"@(new[] { \"#112233\", \"--rio-negative\" })\"", razor);
    }
}
