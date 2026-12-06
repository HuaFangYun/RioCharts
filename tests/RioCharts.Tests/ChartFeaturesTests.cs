using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Layout;
using RioCharts.Skia;

namespace RioCharts.Tests;

/// <summary>
/// The Gallery's "What each chart type supports" table (samples/RioCharts.Docs/Pages/Gallery.razor) is written by hand
/// and checked here against what each chart type does: every reference chart of <see cref="SnapshotTests"/> is laid out
/// once per series type in it, as it is and with a feature turned on, and the feature counts when the drawing changes
/// (or the layout says so). A type supports a feature when any of its reference charts does. A cell of "–" (or "Always",
/// for a type drawn only one way) must be a feature the type lacks, any other text one it has.
/// </summary>
public partial class ChartFeaturesTests
{
    /// <summary>The table's rows and the types each one covers.</summary>
    private static readonly Dictionary<string, SeriesType[]> Rows = new()
    {
        ["Line, area"] = [SeriesType.Line, SeriesType.Area],
        ["Range area"] = [SeriesType.RangeArea],
        ["Bar"] = [SeriesType.Bar],
        ["Pie, donut"] = [SeriesType.Pie],
        ["Radial bar"] = [SeriesType.RadialBar],
        ["Scatter"] = [SeriesType.Scatter],
        ["Bubble"] = [SeriesType.Scatter],
        ["Dumbbell"] = [SeriesType.Dumbbell],
        ["Waterfall"] = [SeriesType.Waterfall],
        ["Radar"] = [SeriesType.Radar],
        ["Treemap"] = [SeriesType.Treemap],
        ["Funnel"] = [SeriesType.Funnel],
        ["Histogram"] = [SeriesType.Histogram],
        ["Box plot"] = [SeriesType.BoxPlot],
        ["Heatmap"] = [SeriesType.Heatmap],
        ["Calendar heatmap"] = [SeriesType.Calendar],
        ["Range bar, timeline"] = [SeriesType.RangeBar],
        ["Candlestick"] = [SeriesType.Candlestick],
        ["Gauge"] = [SeriesType.Gauge],
        ["Bullet"] = [SeriesType.Bullet],
        ["World map"] = [SeriesType.Map],
        ["Map bubbles"] = [SeriesType.MapBubble],
    };

    private sealed record Features(bool Tooltips, bool Zoom, bool Annotations, bool DataLabels, bool Horizontal);

    /// <summary>The table's columns that are checked, and how to read a type's features for each.</summary>
    private static readonly Dictionary<string, Func<Features, bool>> Columns = new()
    {
        ["Data labels"] = f => f.DataLabels,
        ["Zoom"] = f => f.Zoom,
        ["Annotations"] = f => f.Annotations,
        ["Horizontal"] = f => f.Horizontal,
    };

    private static readonly Lazy<Dictionary<SeriesType, Features>> Measured = new(() => Cases()
        .Select(c => (c.Type, Features: Measure(c.Case)))
        .GroupBy(m => m.Type)
        .ToDictionary(g => g.Key, g => new Features(
            g.Any(m => m.Features.Tooltips), g.Any(m => m.Features.Zoom), g.Any(m => m.Features.Annotations),
            g.Any(m => m.Features.DataLabels), g.Any(m => m.Features.Horizontal))));

    [Fact]
    public void Every_chart_type_has_a_reference_chart_and_a_row()
    {
        var types = Enum.GetValues<SeriesType>().Where(t => t != SeriesType.Auto).ToList();
        var missing = types.Where(t => !Measured.Value.ContainsKey(t)).ToList();
        Assert.True(missing.Count == 0, "No reference chart (SnapshotTests) has a series of type: " + string.Join(", ", missing));

        var rows = Table().Rows.Select(r => r[0]).ToList();
        Assert.Equal(Rows.Keys.Order(), rows.Order());
        var uncovered = types.Where(t => !Rows.Values.Any(v => v.Contains(t))).ToList();
        Assert.True(uncovered.Count == 0, "No row in the Gallery's table covers: " + string.Join(", ", uncovered));
    }

    [Fact]
    public void Every_chart_type_has_tooltips()
    {
        // The paragraph above the table says so.
        var without = Measured.Value.Where(m => !m.Value.Tooltips).Select(m => m.Key).ToList();
        Assert.True(without.Count == 0, "These chart types show no tooltips, but the Gallery says every type does: " + string.Join(", ", without));
    }

    [Fact]
    public void The_gallery_table_matches_the_charts()
    {
        var (header, rows) = Table();
        var errors = new List<string>();
        foreach (var (column, read) in Columns)
        {
            var at = header.IndexOf(column);
            Assert.True(at >= 0, $"The Gallery's table has no column \"{column}\".");
            foreach (var row in rows)
            {
                // "Always" (horizontal): drawn that way only, so turning Horizontal on changes nothing.
                var claims = row[at] is not ("–" or "Always");
                foreach (var type in Rows[row[0]])
                {
                    var has = read(Measured.Value[type]);
                    if (claims != has)
                    {
                        errors.Add($"{row[0]} / {column}: the table says \"{row[at]}\", but {type} {(has ? "has it" : "does not have it")}.");
                    }
                }
            }
        }

        Assert.True(errors.Count == 0, "The Gallery's \"What each chart type supports\" table (Pages/Gallery.razor) is wrong:\n" + string.Join("\n", errors));
    }

    /// <summary>The header cells and the rows of the table after the "features" heading, as plain text.</summary>
    private static (List<string> Header, List<List<string>> Rows) Table()
    {
        var page = File.ReadAllText(Path.Combine(Root, "samples", "RioCharts.Docs", "Pages", "Gallery.razor"));
        var start = page.IndexOf("Id=\"features\"", StringComparison.Ordinal);
        Assert.True(start >= 0, "The Gallery has no \"features\" heading.");
        var table = TableRegex().Match(page, start).Value;
        var rows = RowRegex().Matches(table)
            .Select(r => CellRegex().Matches(r.Value).Select(c => Plain(c.Groups[1].Value)).ToList())
            .ToList();
        return (rows[0], rows[1..]);
    }

    private static string Plain(string html) => WebUtility.HtmlDecode(TagsRegex().Replace(html, "")).Trim();

    /// <summary>Every type in every reference chart, alone: a chart with a range area and a line gives the range area by itself.</summary>
    private static IEnumerable<(SeriesType Type, SnapshotTests.Case Case)> Cases() =>
        SnapshotTests.Cases.Values
            .SelectMany(c => c.Spec.Series.Select(s => s.Type).Distinct()
                .Select(t => (t, c with { Spec = c.Spec with { Series = [.. c.Spec.Series.Where(s => s.Type == t)] } })));

    private static Features Measure(SnapshotTests.Case c)
    {
        var plain = Layout(c, c.Spec);
        var svg = Svg(plain);

        // Tooltips: points (cartesian charts), slices (pies, radial bars), spokes (radar), or the hit-test index.
        var tip = plain.Tooltip;
        var tooltips = tip.Enabled && (tip.Series.Any(s => s.X.Length > 0) || tip.Slices.Count > 0 || tip.Radar is not null)
            || plain.HitTest.Series.Any(s => s.X.Length > 0);

        var zoom = false;
        if (plain.XScale is { } scale && plain.ZoomsX)
        {
            var w = scale.DomainMax - scale.DomainMin;
            zoom = Layout(c, c.Spec, range: (scale.DomainMin + w / 4, scale.DomainMax - w / 4)).Zoomed;
        }

        // A line across the middle of the y axis, or of the x axis (a time axis takes milliseconds, as the data stores them).
        var middle = (plain.YScale.DomainMin + plain.YScale.DomainMax) / 2;
        var annotations = Annotated(new Annotation { Axis = AnnotationAxis.Y, Value = middle });
        if (!annotations && c.Spec.Series.Count > 0 && c.Data.TryGetValue(c.Spec.Series[0].Id, out var data) && data.Count > 0)
        {
            var mid = data.X[data.Count / 2];
            object value = data.Kind == XKind.Category && data.Categories.Count > (int)mid ? data.Categories[(int)mid] : mid;
            annotations = Annotated(new Annotation { Axis = AnnotationAxis.X, Value = value });
        }

        // Labels that do not fit are left out, so small reference charts (a year of calendar days) are tried larger too.
        var dataLabels = Labels(1) || Labels(3);

        var horizontal = Svg(Layout(c, c.Spec with { Horizontal = !c.Spec.Horizontal })) != svg;

        return new Features(tooltips, zoom, annotations, dataLabels, horizontal);

        bool Annotated(Annotation a) => Svg(Layout(c, c.Spec with { Annotations = [.. c.Spec.Annotations, a] })) != svg;

        bool Labels(double size) =>
            Svg(Layout(c, c.Spec with { Series = [.. c.Spec.Series.Select(s => s with { DataLabels = true })] }, size))
            != Svg(Layout(c, c.Spec with { Series = [.. c.Spec.Series.Select(s => s with { DataLabels = false })] }, size));
    }

    private static ChartLayoutResult Layout(SnapshotTests.Case c, ChartDefinition spec, double size = 1, (double, double)? range = null) =>
        ChartLayout.Compute(spec, c.Data, new LayoutOptions
        {
            Width = c.Width * size,
            Height = c.Height * size,
            Culture = CultureInfo.GetCultureInfo(c.Culture),
            ViewerTimeZone = "Europe/Stockholm",
            XRange = range ?? c.XRange,
        });

    private static string Svg(ChartLayoutResult layout) => SvgExporter.Write(layout.Scene, ExportTheme.Light, "sans-serif", "#ffffff");

    private static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "RioCharts.sln")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException($"RioCharts.sln not found above {AppContext.BaseDirectory}.");
    }

    [GeneratedRegex("<table.*?</table>", RegexOptions.Singleline)]
    private static partial Regex TableRegex();

    [GeneratedRegex("<tr>.*?</tr>", RegexOptions.Singleline)]
    private static partial Regex RowRegex();

    [GeneratedRegex("<t[hd][^>]*>(.*?)</t[hd]>", RegexOptions.Singleline)]
    private static partial Regex CellRegex();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagsRegex();
}
