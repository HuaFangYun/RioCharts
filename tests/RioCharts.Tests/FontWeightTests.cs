using System.Globalization;
using RioCharts.AI;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;
using RioCharts.Skia;

namespace RioCharts.Tests;

/// <summary><see cref="AxisOptions.LabelFontWeight"/> and <see cref="LegendOptions.FontWeight"/> (#130).</summary>
public class FontWeightTests
{
    private static readonly LayoutOptions Options = new() { Width = 720, Height = 360, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun"];

    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static List<TextNode> Texts(ChartLayoutResult r, string groupClass) =>
        All(r.Scene.Static).OfType<GroupNode>().Where(g => g.Class == groupClass).SelectMany(g => All(g).OfType<TextNode>()).ToList();

    private static TextNode Title(ChartLayoutResult r, string text) =>
        All(r.Scene.Static).OfType<TextNode>().Single(t => t.Text == text && t.Class == "rio-axis-title");

    private static int Weight(ChartLayoutResult r, TextNode t) => r.Scene.Styles.Get(t.Style).FontWeight;

    private static ChartLayoutResult Columns(AxisOptions? x = null, AxisOptions? y = null, LegendOptions? legend = null) =>
        ChartLayout.Compute(new ChartDefinition
        {
            X = x ?? new AxisOptions(),
            Y = y ?? new AxisOptions(),
            Legend = legend ?? new LegendOptions(),
            Series =
            [
                new SeriesOptions { Id = "visits", Name = "Visits", Type = SeriesType.Bar },
                new SeriesOptions { Id = "orders", Name = "Orders", Type = SeriesType.Line },
            ],
        }, new Dictionary<string, SeriesData>
        {
            ["visits"] = SeriesData.FromCategories(Months, [1200.0, 1350, 980, 1600, 1720, 1510]),
            ["orders"] = SeriesData.FromCategories(Months, [320.0, 410, 280, 550, 600, 470]),
        }, Options);

    private static string Svg(ChartLayoutResult r) => SvgExporter.Write(r.Scene, ExportTheme.Light, "sans-serif", "#ffffff");

    [Fact]
    public void Normal_draws_the_same_chart_as_leaving_it_out()
    {
        var plain = Svg(Columns());
        var normal = Svg(Columns(new AxisOptions { LabelFontWeight = FontWeight.Normal }, new AxisOptions { LabelFontWeight = FontWeight.Normal },
            new LegendOptions { FontWeight = FontWeight.Normal }));

        Assert.Equal(plain, normal);
    }

    [Fact]
    public void Bold_y_labels_are_bold_and_measured_wider()
    {
        var plain = Columns(y: new AxisOptions { Title = "Visits" });
        var bold = Columns(y: new AxisOptions { Title = "Visits", LabelFontWeight = FontWeight.Bold });

        Assert.All(Texts(bold, "rio-axis-y"), t => Assert.Equal(700, Weight(bold, t)));
        Assert.Equal(700, Weight(bold, Title(bold, "Visits")));
        Assert.True(bold.Plot.X > plain.Plot.X, "wider labels need a wider left margin");
        Assert.All(Texts(bold, "rio-axis-x"), t => Assert.Equal(400, Weight(bold, t))); // the x axis keeps its own weight
    }

    [Fact]
    public void An_axis_title_is_at_least_500()
    {
        var r = Columns(x: new AxisOptions { Title = "Month", LabelFontWeight = (FontWeight)300 }, y: new AxisOptions { Title = "Visits" });

        Assert.All(Texts(r, "rio-axis-x"), t => Assert.Equal(300, Weight(r, t)));
        Assert.Equal(500, Weight(r, Title(r, "Month")));
        Assert.Equal(500, Weight(r, Title(r, "Visits")));
    }

    [Fact]
    public void A_colored_axis_keeps_its_color_at_its_weight()
    {
        var r = Columns(y: new AxisOptions { Color = "#c2410c", LabelFontWeight = FontWeight.SemiBold });

        Assert.All(Texts(r, "rio-axis-y"), t =>
        {
            var style = r.Scene.Styles.Get(t.Style);
            Assert.Equal(600, style.FontWeight);
            Assert.Equal("#c2410c", style.Fill);
        });
    }

    [Fact]
    public void The_legend_takes_its_weight()
    {
        var r = Columns(legend: new LegendOptions { FontWeight = FontWeight.SemiBold });

        var labels = Texts(r, "rio-legend");
        Assert.Equal(["Visits", "Orders"], labels.Select(t => t.Text));
        Assert.All(labels, t => Assert.Equal(600, Weight(r, t)));
        Assert.All(Texts(r, "rio-axis-x"), t => Assert.Equal(400, Weight(r, t))); // axes keep theirs
    }

    [Fact]
    public void Bold_horizontal_bar_rows_get_a_wider_column()
    {
        ChartLayoutResult Bars(FontWeight weight) => ChartLayout.Compute(new ChartDefinition
        {
            Horizontal = true,
            X = new AxisOptions { LabelFontWeight = weight },
            Series = [new SeriesOptions { Id = "s", Type = SeriesType.Bar }],
        }, new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(["North region", "South region", "West"], [3.0, 5, 2]) }, Options);

        var plain = Bars(FontWeight.Normal);
        var bold = Bars(FontWeight.Bold);

        var rows = All(bold.Scene.Static).OfType<TextNode>().Where(t => t.Class == "rio-row-label").ToList();
        Assert.Equal(3, rows.Count);
        Assert.All(rows, t => Assert.Equal(700, Weight(bold, t)));
        Assert.True(bold.Plot.X > plain.Plot.X, "bold rows are measured wider");
    }

    [Theory]
    [InlineData(1200, 900)]
    [InlineData(20, 100)]
    public void Weights_stay_within_100_to_900(int asked, int used)
    {
        var r = Columns(x: new AxisOptions { LabelFontWeight = (FontWeight)asked });

        Assert.All(Texts(r, "rio-axis-x"), t => Assert.Equal(used, Weight(r, t)));
    }

    [Fact]
    public void Json_definitions_read_words_and_numbers_and_razor_writes_them()
    {
        var parsed = ChartDefinitionJson.Parse("""
            { "type": "bar", "x": { "labelFontWeight": "semi-bold" }, "y": { "labelFontWeight": 650 }, "legend": { "fontWeight": "Bold" },
              "series": [ { "x": "month", "y": "visits" } ] }
            """);

        Assert.True(parsed.Success, string.Join("; ", parsed.Errors));
        var definition = parsed.Definition!;
        Assert.Equal(FontWeight.SemiBold, definition.X.LabelFontWeight);
        Assert.Equal((FontWeight)650, definition.Y.LabelFontWeight);
        Assert.Equal(FontWeight.Bold, definition.Legend.FontWeight);

        var razor = ChartRazor.FromDefinition(definition);
        Assert.Contains("XAxis=\"@(new AxisOptions { LabelFontWeight = FontWeight.SemiBold })\"", razor, StringComparison.Ordinal);
        Assert.Contains("YAxis=\"@(new AxisOptions { LabelFontWeight = (FontWeight)650 })\"", razor, StringComparison.Ordinal);
        Assert.Contains("Legend=\"@(new LegendOptions { FontWeight = FontWeight.Bold })\"", razor, StringComparison.Ordinal);
    }

    [Fact]
    public void Razor_writes_legend_size_and_weight_together()
    {
        var razor = ChartRazor.FromDefinition(new ChartDefinition
        {
            Legend = new LegendOptions { FontSize = 11, FontWeight = FontWeight.Medium },
            Series = [new SeriesOptions { Id = "s", Type = SeriesType.Bar }],
        });

        Assert.Contains("Legend=\"@(new LegendOptions { FontSize = 11, FontWeight = FontWeight.Medium })\"", razor, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_weight_is_an_error_that_lists_the_words()
    {
        var parsed = ChartDefinitionJson.Parse("""{ "x": { "labelFontWeight": "heavy" }, "series": [ { "x": "month", "y": "visits" } ] }""");

        var error = Assert.Single(parsed.Errors, e => e.Path == "x.labelFontWeight");
        Assert.Contains("normal, medium, semiBold, bold", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_writes_the_weight()
    {
        var data = new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(Months, [3.0, 5, 2, 6, 4, 7]) };
        var spec = new ChartDefinition { Y = new AxisOptions { LabelFontWeight = FontWeight.Bold }, Series = [new SeriesOptions { Id = "s", Type = SeriesType.Bar }] };

        Assert.Contains("font-weight=\"700\"", ChartExport.ToSvg(spec, data), StringComparison.Ordinal);
        Assert.NotEmpty(ChartExport.ToPng(spec, data));
    }
}
