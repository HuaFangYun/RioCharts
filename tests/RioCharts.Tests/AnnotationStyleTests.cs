using System.Globalization;
using RioCharts.AI;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;
using RioCharts.Core.Series;
using RioCharts.Skia;

namespace RioCharts.Tests;

/// <summary>Color, <see cref="Annotation.Dash"/> and <see cref="Annotation.StrokeWidth"/> of reference lines (#134).</summary>
public class AnnotationStyleTests
{
    private static readonly LayoutOptions Options = new() { Width = 720, Height = 360, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun"];

    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static IEnumerable<Node> Nodes(ChartLayoutResult r) => All(r.Scene.Static).Concat(All(r.Scene.Series));

    private static Style Line(ChartLayoutResult r) =>
        r.Scene.Styles.Get(Nodes(r).OfType<PathNode>().Single(p => p.Class == "rio-annotation-line" || p.Class == "rio-annotation rio-annotation-line").Style);

    private static ChartLayoutResult Chart(Annotation annotation, bool horizontal = false) =>
        ChartLayout.Compute(new ChartDefinition
        {
            Horizontal = horizontal,
            Series = [new SeriesOptions { Id = "s", Type = SeriesType.Bar }],
            Annotations = [annotation],
        }, new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(Months, [3.0, 5, 2, 6, 4, 7]) }, Options);

    private static string Svg(ChartLayoutResult r) => SvgExporter.Write(r.Scene, ExportTheme.Light, "sans-serif", "#ffffff");

    [Fact]
    public void Dashed_at_1_25_px_draws_the_same_chart_as_leaving_them_out()
    {
        var plain = Svg(Chart(new Annotation { Value = 4, Label = "Target" }));
        var same = Svg(Chart(new Annotation { Value = 4, Label = "Target", Dash = LineDash.Dashed, StrokeWidth = 1.25 }));

        Assert.Equal(plain, same);
    }

    [Fact]
    public void A_solid_line_has_no_dashes_and_its_own_width()
    {
        var line = Line(Chart(new Annotation { Value = 4, Dash = LineDash.Solid, StrokeWidth = 3 }));

        Assert.Null(line.DashArray);
        Assert.Equal(3, line.StrokeWidth);
        Assert.Equal(ThemeTokens.Annotation, line.Stroke); // no color: still the annotation color
    }

    [Theory]
    [InlineData(LineDash.Dotted, 2, "0 5")]
    [InlineData(LineDash.Dashed, 2, "6.4 4.8")]
    [InlineData(null, 2.5, "8 6")]
    public void Dashes_and_dots_grow_with_the_width(LineDash? dash, double width, string expected)
    {
        var line = Line(Chart(new Annotation { Value = 4, Dash = dash, StrokeWidth = width }));

        Assert.Equal(expected, line.DashArray);
    }

    [Fact]
    public void Horizontal_bars_draw_lines_bands_and_labels_in_their_color()
    {
        var line = Chart(new Annotation { Value = 4, Label = "Target", Color = "#dc2626", Dash = LineDash.Solid, StrokeWidth = 2 }, horizontal: true);
        var band = Chart(new Annotation { Type = AnnotationType.Band, From = 2, To = 4, Label = "Normal", Color = "#16a34a" }, horizontal: true);

        var style = Line(line);
        Assert.Equal("#dc2626", style.Stroke);
        Assert.Equal(2, style.StrokeWidth);
        Assert.Null(style.DashArray);
        Assert.Equal("#dc2626", line.Scene.Styles.Get(Nodes(line).OfType<TextNode>().Single(t => t.Text == "Target").Style).Fill);
        var rect = Nodes(band).OfType<RectNode>().Single(n => n.Class is { } c && c.Contains("rio-annotation-band", StringComparison.Ordinal));
        Assert.Equal("#16a34a", band.Scene.Styles.Get(rect.Style).Fill);
        Assert.Equal("#16a34a", band.Scene.Styles.Get(Nodes(band).OfType<TextNode>().Single(t => t.Text == "Normal").Style).Fill);
    }

    [Fact]
    public void Range_bars_draw_lines_in_their_color()
    {
        var r = ChartLayout.Compute(new ChartDefinition
        {
            Series = [new SeriesOptions { Id = "s", Type = SeriesType.RangeBar }],
            Annotations = [new Annotation { Axis = AnnotationAxis.X, Value = 5, Color = "#2563eb", Dash = LineDash.Dotted }],
        }, new Dictionary<string, SeriesData>
        {
            ["s"] = SeriesData.FromRanges([("Design", 1.0, 4.0), ("Build", 3.0, 6.0), ("Test", 6.0, 9.0)], p => p.Item1, p => p.Item2, p => p.Item3),
        }, Options);

        var line = Line(r);
        Assert.Equal("#2563eb", line.Stroke);
        Assert.Equal(SeriesBuildContext.DashArray(LineDash.Dotted, 1.25), line.DashArray);
    }

    [Theory]
    [InlineData(20, 8)]
    [InlineData(0.1, 0.5)]
    public void Widths_stay_within_half_a_pixel_and_8_px_with_a_warning(double asked, double used)
    {
        var r = Chart(new Annotation { Value = 4, StrokeWidth = asked });

        Assert.Equal((float)used, Line(r).StrokeWidth);
        Assert.Contains(r.Warnings, w => w.StartsWith("annotations[0].strokeWidth:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    public void A_width_that_is_not_above_0_is_left_out(double asked)
    {
        var r = Chart(new Annotation { Value = 4, StrokeWidth = asked });

        Assert.Equal(1.25f, Line(r).StrokeWidth);
        Assert.Contains(r.Warnings, w => w.StartsWith("annotations[0].strokeWidth:", StringComparison.Ordinal));
    }

    [Fact]
    public void Json_definitions_read_the_style_and_razor_writes_it()
    {
        var parsed = ChartDefinitionJson.Parse("""
            { "type": "bar", "series": [ { "x": "month", "y": "visits" } ],
              "annotations": [ { "value": 40, "label": "Goal", "color": "#dc2626", "dash": "dots", "strokeWidth": 2 } ] }
            """);

        Assert.True(parsed.Success, string.Join("; ", parsed.Errors));
        var a = Assert.Single(parsed.Definition!.Annotations);
        Assert.Equal(LineDash.Dotted, a.Dash);
        Assert.Equal(2, a.StrokeWidth);

        var razor = ChartRazor.FromDefinition(parsed.Definition);
        Assert.Contains("<ReferenceLine Value=\"40\" Label=\"Goal\" Color=\"#dc2626\" Dash=\"LineDash.Dotted\" StrokeWidth=\"2\" />", razor, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_dash_is_an_error()
    {
        var parsed = ChartDefinitionJson.Parse("""{ "series": [ { "x": "month", "y": "visits" } ], "annotations": [ { "value": 4, "dash": "wavy" } ] }""");

        Assert.Single(parsed.Errors, e => e.Path == "annotations[0].dash");
    }
}
