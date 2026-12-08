using System.Globalization;
using RioCharts.AI;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;
using RioCharts.Core.Text;

namespace RioCharts.Tests;

/// <summary><see cref="AxisOptions.LabelMaxWidth"/>: long category labels shortened with "…", in full on hover (#126).</summary>
public class AxisLabelMaxWidthTests
{
    private static readonly LayoutOptions Options = new() { Width = 720, Height = 320, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Clients = ["Northwind Traders International Holdings", "Contoso", "Fabrikam Industrial Supplies and Services"];

    private static readonly SeriesData Revenue = SeriesData.FromCategories(Clients, [120.0, 80, 95]);

    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static List<TextNode> RowLabels(ChartLayoutResult r) =>
        All(r.Scene.Static).OfType<TextNode>().Where(t => t.Class == "rio-row-label").ToList();

    private static List<TextNode> XLabels(ChartLayoutResult r) =>
        All(r.Scene.Static).OfType<GroupNode>().Where(g => g.Class == "rio-axis-x")
            .SelectMany(g => g.Children.OfType<TextNode>()).ToList();

    private static double Width(TextNode t) => ApproximateTextMeasurer.Instance.Measure(t.Text, 12);

    private static ChartLayoutResult Bars(bool horizontal, AxisOptions? x = null) => ChartLayout.Compute(
        new ChartDefinition { Horizontal = horizontal, X = x ?? new AxisOptions(), Series = [new SeriesOptions { Id = "s", Type = SeriesType.Bar }] },
        new Dictionary<string, SeriesData> { ["s"] = Revenue }, Options);

    [Fact]
    public void Horizontal_bar_rows_are_shortened_to_the_max_width_and_show_in_full_on_hover()
    {
        var labels = RowLabels(Bars(horizontal: true, new AxisOptions { LabelMaxWidth = 100 }));

        Assert.Equal(3, labels.Count);
        Assert.All(labels, l => Assert.True(Width(l) <= 100, $"{l.Text} is wider than 100 px"));
        Assert.EndsWith("…", labels[0].Text, StringComparison.Ordinal);
        Assert.Equal(Clients[0], labels[0].Title);
        Assert.Equal("Contoso", labels[1].Text); // short labels stay as they are, without hover text
        Assert.Null(labels[1].Title);
    }

    [Fact]
    public void Without_a_max_width_horizontal_bar_rows_keep_the_default_limit()
    {
        var labels = RowLabels(Bars(horizontal: true));

        Assert.Equal(Clients, labels.Select(l => l.Text)); // 45 % of 720 px fits them all
        Assert.All(labels, l => Assert.Null(l.Title));
    }

    [Fact]
    public void Column_labels_are_shortened_too()
    {
        var labels = XLabels(Bars(horizontal: false, new AxisOptions { LabelMaxWidth = 80 }));

        Assert.Equal(3, labels.Count);
        Assert.All(labels, l => Assert.True(Width(l) <= 80, $"{l.Text} is wider than 80 px"));
        Assert.Equal(Clients[2], labels[2].Title);
        Assert.Null(labels[1].Title);
    }

    [Fact]
    public void Row_labels_never_take_more_than_most_of_the_chart()
    {
        var labels = RowLabels(Bars(horizontal: true, new AxisOptions { LabelMaxWidth = 5000 }));

        Assert.All(labels, l => Assert.True(Width(l) <= Options.Width * 0.6));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(double.NaN)]
    public void A_max_width_that_is_not_positive_is_ignored(double maxWidth)
    {
        var labels = RowLabels(Bars(horizontal: true, new AxisOptions { LabelMaxWidth = maxWidth }));

        Assert.Equal(Clients, labels.Select(l => l.Text));
    }

    [Fact]
    public void Svg_has_the_full_label_as_title()
    {
        var svg = RioCharts.Skia.SvgExporter.Write(Bars(horizontal: true, new AxisOptions { LabelMaxWidth = 100 }).Scene, RioCharts.Skia.ExportTheme.Light, "sans-serif", "#ffffff");

        Assert.Contains("<title>Northwind Traders International Holdings</title></text>", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_definitions_read_it_and_razor_writes_it()
    {
        var parsed = ChartDefinitionJson.Parse("""{ "type": "bar", "horizontal": true, "x": { "labelMaxWidth": 120 }, "series": [ { "x": "client", "y": "revenue" } ] }""");

        Assert.Equal(120, parsed.Definition!.X.LabelMaxWidth);
        Assert.Contains("LabelMaxWidth = 120", ChartRazor.FromDefinition(parsed.Definition), StringComparison.Ordinal);
    }
}
