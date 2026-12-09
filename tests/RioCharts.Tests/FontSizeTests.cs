using System.Globalization;
using RioCharts.AI;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;
using RioCharts.Skia;

namespace RioCharts.Tests;

/// <summary>
/// <see cref="AxisOptions.LabelFontSize"/>, <see cref="LegendOptions.FontSize"/> and the definition's
/// <see cref="ChartDefinition.Font"/> for export (#130).
/// </summary>
public class FontSizeTests
{
    private static readonly LayoutOptions Options = new() { Width = 720, Height = 360, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun"];

    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static List<TextNode> Texts(ChartLayoutResult r, string groupClass) =>
        All(r.Scene.Static).OfType<GroupNode>().Where(g => g.Class == groupClass).SelectMany(g => All(g).OfType<TextNode>()).ToList();

    private static float Size(ChartLayoutResult r, TextNode t) => r.Scene.Styles.Get(t.Style).FontSize;

    private static ChartLayoutResult Columns(AxisOptions? x = null, AxisOptions? y = null, LegendOptions? legend = null, IReadOnlyList<AxisOptions>? yAxes = null) =>
        ChartLayout.Compute(new ChartDefinition
        {
            X = x ?? new AxisOptions(),
            Y = y ?? new AxisOptions(),
            YAxes = yAxes ?? [],
            Legend = legend ?? new LegendOptions(),
            Series =
            [
                new SeriesOptions { Id = "visits", Name = "Visits", Type = SeriesType.Bar },
                new SeriesOptions { Id = "orders", Name = "Orders", Type = SeriesType.Line, YAxisId = yAxes is { Count: > 0 } ? "orders" : null },
            ],
        }, new Dictionary<string, SeriesData>
        {
            ["visits"] = SeriesData.FromCategories(Months, [1200.0, 1350, 980, 1600, 1720, 1510]),
            ["orders"] = SeriesData.FromCategories(Months, [32.0, 41, 28, 55, 60, 47]),
        }, Options);

    private static string Svg(ChartLayoutResult r) => SvgExporter.Write(r.Scene, ExportTheme.Light, "sans-serif", "#ffffff");

    [Fact]
    public void Leaving_the_sizes_out_draws_the_same_chart_as_12_px()
    {
        var plain = Svg(Columns());
        var twelve = Svg(Columns(new AxisOptions { LabelFontSize = 12 }, new AxisOptions { LabelFontSize = 12 }, new LegendOptions { FontSize = 12 }));

        Assert.Equal(plain, twelve);
    }

    [Fact]
    public void Y_labels_take_their_size_and_widen_the_margin()
    {
        var plain = Columns(y: new AxisOptions { Title = "Visits" });
        var large = Columns(y: new AxisOptions { Title = "Visits", LabelFontSize = 18 });

        Assert.All(Texts(large, "rio-axis-y"), t => Assert.Equal(18, Size(large, t)));
        var title = All(large.Scene.Static).OfType<TextNode>().Single(t => t.Text == "Visits" && t.Class == "rio-axis-title");
        Assert.Equal(18, Size(large, title));
        Assert.True(large.Plot.X > plain.Plot.X, "wider labels need a wider left margin");
        Assert.True(large.Plot.Y > plain.Plot.Y, "the taller title row and top label push the plot down");
        Assert.All(Texts(large, "rio-axis-x"), t => Assert.Equal(12, Size(large, t))); // the x axis keeps its own size
    }

    [Fact]
    public void X_labels_take_their_size_and_a_taller_row()
    {
        var plain = Columns();
        var large = Columns(x: new AxisOptions { LabelFontSize = 20 });

        Assert.All(Texts(large, "rio-axis-x"), t => Assert.Equal(20, Size(large, t)));
        Assert.True(large.Plot.Bottom < plain.Plot.Bottom, "a taller label row shortens the plot");
        Assert.All(Texts(large, "rio-axis-y"), t => Assert.Equal(12, Size(large, t)));
    }

    [Fact]
    public void Each_vertical_axis_has_its_own_size()
    {
        var r = Columns(y: new AxisOptions { LabelFontSize = 10 }, yAxes: [new AxisOptions { Id = "orders", LabelFontSize = 16 }]);

        var left = All(r.Scene.Static).OfType<GroupNode>().Single(g => g.Key == "axis:y");
        var right = All(r.Scene.Static).OfType<GroupNode>().Single(g => g.Key == "axis:orders");
        Assert.All(left.Children.OfType<TextNode>(), t => Assert.Equal(10, Size(r, t)));
        Assert.All(right.Children.OfType<TextNode>(), t => Assert.Equal(16, Size(r, t)));
    }

    [Fact]
    public void A_colored_axis_keeps_its_color_at_its_size()
    {
        var r = Columns(y: new AxisOptions { LabelFontSize = 15, Color = "#c0392b" });

        Assert.All(Texts(r, "rio-axis-y"), t =>
        {
            Assert.Equal(15, Size(r, t));
            Assert.Equal("#c0392b", r.Scene.Styles.Get(t.Style).Fill);
        });
    }

    [Fact]
    public void The_legend_takes_its_size_and_a_taller_row()
    {
        var plain = Columns();
        var large = Columns(legend: new LegendOptions { FontSize = 18 });

        var labels = Texts(large, "rio-legend");
        Assert.Equal(["Visits", "Orders"], labels.Select(t => t.Text));
        Assert.All(labels, t => Assert.Equal(18, Size(large, t)));
        Assert.True(large.Plot.Y > plain.Plot.Y, "a taller legend row pushes the plot down");
        Assert.All(Texts(large, "rio-axis-x"), t => Assert.Equal(12, Size(large, t))); // axes keep theirs
    }

    [Fact]
    public void Pie_legends_follow_the_legend_size()
    {
        var r = ChartLayout.Compute(new ChartDefinition
        {
            Legend = new LegendOptions { FontSize = 16 },
            Series = [new SeriesOptions { Id = "share", Type = SeriesType.Pie }],
        }, new Dictionary<string, SeriesData> { ["share"] = SeriesData.FromCategories(["Web", "Shop", "Phone"], [50.0, 30, 20]) }, Options);

        var labels = Texts(r, "rio-legend");
        Assert.NotEmpty(labels);
        Assert.All(labels, t => Assert.Equal(16, Size(r, t)));
    }

    [Fact]
    public void Horizontal_bar_rows_follow_x_and_values_follow_y()
    {
        var r = ChartLayout.Compute(new ChartDefinition
        {
            Horizontal = true,
            X = new AxisOptions { LabelFontSize = 16 },
            Y = new AxisOptions { LabelFontSize = 10 },
            Series = [new SeriesOptions { Id = "s", Type = SeriesType.Bar }],
        }, new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(Months, [3.0, 5, 2, 6, 4, 7]) }, Options);

        var rows = All(r.Scene.Static).OfType<TextNode>().Where(t => t.Class == "rio-row-label").ToList();
        Assert.Equal(Months.Length, rows.Count);
        Assert.All(rows, t => Assert.Equal(16, Size(r, t)));
        Assert.All(Texts(r, "rio-axis-x"), t => Assert.Equal(10, Size(r, t)));
    }

    [Theory]
    [InlineData(40, 24)]
    [InlineData(2, 8)]
    public void Sizes_stay_within_8_to_24_px_with_a_warning(double asked, double used)
    {
        var r = Columns(x: new AxisOptions { LabelFontSize = asked }, legend: new LegendOptions { FontSize = asked });

        Assert.All(Texts(r, "rio-axis-x"), t => Assert.Equal(used, Size(r, t)));
        Assert.All(Texts(r, "rio-legend"), t => Assert.Equal(used, Size(r, t)));
        Assert.Contains(r.Warnings, w => w.StartsWith("x.labelFontSize:", StringComparison.Ordinal));
        Assert.Contains(r.Warnings, w => w.StartsWith("legend.fontSize:", StringComparison.Ordinal));
    }

    [Fact]
    public void A_size_that_is_not_a_number_is_left_out()
    {
        var r = Columns(y: new AxisOptions { LabelFontSize = double.NaN });

        Assert.All(Texts(r, "rio-axis-y"), t => Assert.Equal(12, Size(r, t)));
        Assert.Contains(r.Warnings, w => w.StartsWith("y.labelFontSize:", StringComparison.Ordinal));
    }

    [Fact]
    public void Json_definitions_read_the_sizes_and_razor_writes_them()
    {
        var parsed = ChartDefinitionJson.Parse("""
            { "type": "bar", "x": { "labelFontSize": 14 }, "y": { "labelFontSize": "13" }, "legend": { "fontSize": 15 },
              "series": [ { "x": "month", "y": "visits" } ] }
            """);

        Assert.True(parsed.Success, string.Join("; ", parsed.Errors));
        var definition = parsed.Definition!;
        Assert.Equal(14, definition.X.LabelFontSize);
        Assert.Equal(13, definition.Y.LabelFontSize);
        Assert.Equal(15, definition.Legend.FontSize);

        var razor = ChartRazor.FromDefinition(definition);
        Assert.Contains("XAxis=\"@(new AxisOptions { LabelFontSize = 14 })\"", razor, StringComparison.Ordinal);
        Assert.Contains("YAxis=\"@(new AxisOptions { LabelFontSize = 13 })\"", razor, StringComparison.Ordinal);
        Assert.Contains("Legend=\"@(new LegendOptions { FontSize = 15 })\"", razor, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sans-serif", ChartFont.SansSerif)]
    [InlineData("serif", ChartFont.Serif)]
    [InlineData("Monospace", ChartFont.Monospace)]
    public void Json_definitions_read_the_font(string word, ChartFont font)
    {
        var parsed = ChartDefinitionJson.Parse($$"""{ "font": "{{word}}", "series": [ { "x": "month", "y": "visits" } ] }""");

        Assert.True(parsed.Success, string.Join("; ", parsed.Errors));
        Assert.Equal(font, parsed.Definition!.Font);
    }

    [Fact]
    public void An_unknown_font_is_an_error_that_lists_the_kinds()
    {
        var parsed = ChartDefinitionJson.Parse("""{ "font": "comic", "series": [ { "x": "month", "y": "visits" } ] }""");

        var error = Assert.Single(parsed.Errors, e => e.Path == "font");
        Assert.Contains("sansSerif, serif, monospace", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_uses_the_definitions_font()
    {
        var data = new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(Months, [3.0, 5, 2, 6, 4, 7]) };
        var spec = new ChartDefinition { Series = [new SeriesOptions { Id = "s", Type = SeriesType.Bar }] };

        var mono = ChartExport.ToSvg(spec with { Font = ChartFont.Monospace }, data);
        var serif = ChartExport.ToSvg(spec with { Font = ChartFont.Serif }, data);
        var own = ChartExport.ToSvg(spec, data, new ExportOptions { FontFamily = "Verdana, sans-serif" });

        Assert.Contains("font-family=\"Consolas, Cascadia Mono, Menlo, DejaVu Sans Mono, Liberation Mono, Courier New, monospace\"", mono, StringComparison.Ordinal);
        Assert.Contains("font-family=\"Georgia, Cambria, Times New Roman, DejaVu Serif, Liberation Serif, serif\"", serif, StringComparison.Ordinal);
        Assert.Contains("font-family=\"Verdana, sans-serif\"", own, StringComparison.Ordinal); // no font in the definition: the export's own
    }

    [Fact]
    public void Export_measures_with_the_sizes()
    {
        var data = new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(Months, [3.0, 5, 2, 6, 4, 7]) };
        var spec = new ChartDefinition { Y = new AxisOptions { LabelFontSize = 16 }, Series = [new SeriesOptions { Id = "s", Type = SeriesType.Bar }] };

        var svg = ChartExport.ToSvg(spec, data);

        Assert.Contains("font-size=\"16\"", svg, StringComparison.Ordinal);
        Assert.NotEmpty(ChartExport.ToPng(spec with { Font = ChartFont.Serif }, data));
    }
}
