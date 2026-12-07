using System.Globalization;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Formatting;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;

namespace RioCharts.Tests;

/// <summary>Years as int x, compact tick labels that stay short, counts on whole-number ticks and null x values.</summary>
public class NumberXTests
{
    private static readonly CultureInfo Swedish = new("sv-SE");

    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static List<string> Labels(ChartLayoutResult r, string axis) =>
        [.. All(r.Scene.Static).Where(n => n.Class == axis).SelectMany(All).OfType<TextNode>().Select(t => t.Text)];

    private sealed record Delivery(int Year, string? Market);

    private static readonly Delivery[] Deliveries =
    [
        new(2019, "SE"), new(2020, "NO"), new(2020, "SE"), new(2021, null), new(2022, "DK"), new(2024, "SE"),
    ];

    private static ChartLayoutResult Layout(SeriesData data, AxisOptions? x = null, Aggregate? aggregate = null, CultureInfo? culture = null) =>
        ChartLayout.Compute(
            new ChartDefinition { X = x ?? new AxisOptions(), Series = [new SeriesOptions { Id = "s", Name = "Delivered", Type = SeriesType.Bar, Aggregate = aggregate }] },
            new Dictionary<string, SeriesData> { ["s"] = data },
            new LayoutOptions { Width = 640, Height = 320, Culture = culture ?? Swedish });

    [Fact]
    public void Int_years_are_written_as_years_in_every_culture()
    {
        foreach (var culture in new[] { Swedish, CultureInfo.InvariantCulture, new CultureInfo("de-DE") })
        {
            var layout = Layout(SeriesData.FromGroups(Deliveries, d => d.Year, g => g.Count), culture: culture);

            var labels = Labels(layout, "rio-axis-x");
            Assert.Contains("2019", labels);
            Assert.Contains("2024", labels);
            Assert.All(labels, l => Assert.Matches("^[0-9]{4}$", l)); // not 2,019k, 2 019 or 2019.5
            Assert.Contains("2020", layout.Scene.Description);
            Assert.DoesNotContain("2 020", layout.Scene.Description);
        }
    }

    [Fact]
    public void The_axis_format_wins_over_years()
    {
        var layout = Layout(SeriesData.FromGroups(Deliveries, d => d.Year, g => g.Count), new AxisOptions { Format = "'Y'0" });

        Assert.Contains("Y2019", Labels(layout, "rio-axis-x"));
    }

    [Fact]
    public void Numbers_that_are_not_years_keep_their_format()
    {
        var spec = new ChartDefinition { Series = [new SeriesOptions { Id = "s", Name = "s", Type = SeriesType.Scatter }] };
        var data = SeriesData.From([1500d, 2500.5], [1d, 2]);

        Assert.Same(spec, ChartLayout.WithYearFormat(spec, new Dictionary<string, SeriesData> { ["s"] = data }));
        Assert.Same(spec, ChartLayout.WithYearFormat(spec, new Dictionary<string, SeriesData> { ["s"] = SeriesData.From([2019d, 12000], [1d, 2]) }));
    }

    [Fact]
    public void Compact_labels_are_used_only_while_they_stay_short()
    {
        var invariant = CultureInfo.InvariantCulture;

        Assert.Equal("1,002", NumberFormatter.ForTicks([1001, 1002, 1003], 1, invariant)(1002));
        Assert.Equal("2.5k", NumberFormatter.ForTicks([0, 500, 2500], 500, invariant)(2500));
        Assert.Equal("1.25M", NumberFormatter.ForTicks([1_200_000, 1_250_000], 50_000, invariant)(1_250_000));
        Assert.Equal("1,234.5k", NumberFormatter.ForTicks([1_234_000, 1_234_500], 500, invariant)(1_234_500));
    }

    [Fact]
    public void Counts_get_whole_number_ticks()
    {
        var layout = Layout(SeriesData.FromGroups(Deliveries, d => d.Market, g => g.Count), aggregate: Aggregate.Count);

        var labels = Labels(layout, "rio-axis-y");
        Assert.NotEmpty(labels);
        Assert.All(labels, l => Assert.DoesNotContain(",", l)); // not 0,0 0,5 1,0
    }

    [Fact]
    public void Null_category_is_left_out_with_or_without_an_aggregate()
    {
        var plain = SeriesData.FromItems(Deliveries, d => d.Market, _ => 1);
        var grouped = SeriesData.FromGroups(Deliveries, d => d.Market, g => g.Count);

        Assert.Equal(["SE", "NO", "DK"], plain.Categories);
        Assert.Equal(["SE", "NO", "DK"], grouped.Categories);
        Assert.Equal(5, plain.Count);
        Assert.Equal(2, plain.ToSourceIndex(2));
        Assert.Equal(4, plain.ToSourceIndex(3)); // DK is item 4: the null at 3 is skipped
        Assert.Equal(5, plain.ToSourceIndex(4));
    }
}
