using System.Globalization;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;

namespace RioCharts.Tests;

public class StripeTests
{
    private static readonly LayoutOptions Options = new() { Width = 600, Height = 300, Culture = CultureInfo.InvariantCulture };

    private static readonly string[] Quarters = ["Q1", "Q2", "Q3", "Q4"];

    private static List<T> All<T>(Node node) where T : Node
    {
        var found = node is T match ? new List<T> { match } : [];
        if (node is GroupNode g)
        {
            found.AddRange(g.Children.SelectMany(All<T>));
        }

        return found;
    }

    private static List<RectNode> Stripes(ChartLayoutResult layout) =>
        All<GroupNode>(layout.Scene.Static).Where(g => g.Class == "rio-stripes").SelectMany(g => g.Children.OfType<RectNode>()).ToList();

    private static ChartLayoutResult Line(AxisOptions? x = null, AxisOptions? y = null, double[]? values = null, LayoutOptions? options = null)
    {
        values ??= [3, 17, 9, 41, 28, 12];
        var data = SeriesData.From(values.Select((_, i) => (double)i).ToArray(), values);
        return ChartLayout.Compute(new ChartDefinition
        {
            X = x ?? new AxisOptions(),
            Y = y ?? new AxisOptions(),
            Series = [new SeriesOptions { Id = "s", Name = "Sales" }],
        }, new Dictionary<string, SeriesData> { ["s"] = data }, options ?? Options);
    }

    private static ChartLayoutResult Bars(AxisOptions x, AxisOptions? y = null, bool horizontal = false) =>
        ChartLayout.Compute(new ChartDefinition
        {
            X = x,
            Y = y ?? new AxisOptions(),
            Horizontal = horizontal,
            Series = [new SeriesOptions { Id = "s", Name = "Sales", Type = SeriesType.Bar }],
        }, new Dictionary<string, SeriesData> { ["s"] = SeriesData.FromCategories(Quarters, [120, 95, 60, 110]) }, Options);

    [Fact]
    public void Off_by_default()
    {
        Assert.Empty(Stripes(Line()));
        Assert.Empty(Stripes(Bars(new AxisOptions())));
    }

    [Fact]
    public void Y_stripes_fill_every_other_gap_between_ticks_in_the_theme_color()
    {
        var layout = Line(y: new AxisOptions { Stripes = true });
        var stripes = Stripes(layout);

        Assert.NotEmpty(stripes);
        Assert.All(stripes, s => Assert.Equal(ThemeTokens.Stripe, layout.Scene.Styles.Get(s.Style).Fill));
        var plot = layout.Plot;
        Assert.All(stripes, s =>
        {
            Assert.Equal(plot.X, s.Bounds.X, 2);
            Assert.Equal(plot.Width, s.Bounds.Width, 2);
            Assert.InRange(s.Bounds.Y, plot.Y - 0.01f, plot.Bottom);
            Assert.InRange(s.Bounds.Bottom, plot.Y, plot.Bottom + 0.01f);
        });

        // Stripes never touch: there is an unfilled gap between any two.
        var ordered = stripes.OrderBy(s => s.Bounds.Y).ToList();
        for (var i = 1; i < ordered.Count; i++)
        {
            Assert.True(ordered[i].Bounds.Y > ordered[i - 1].Bounds.Bottom + 1);
        }
    }

    [Fact]
    public void Y_stripes_stay_on_the_same_values_when_the_range_changes()
    {
        // Ticks 0, 10, 20, 30, 40 (step 10): the gap from 10 to 20 is filled, 0 to 10 is not.
        static List<(double, double)> Filled(ChartLayoutResult layout, double min, double max)
        {
            var plot = layout.Plot;
            double Value(double py) => Math.Round(max - (py - plot.Y) / plot.Height * (max - min), 3);
            return Stripes(layout).Select(s => (Value(s.Bounds.Bottom), Value(s.Bounds.Y))).OrderBy(v => v.Item1).ToList();
        }

        var wide = Filled(Line(y: new AxisOptions { Stripes = true, Min = 0, Max = 50 }), 0, 50);
        var narrow = Filled(Line(y: new AxisOptions { Stripes = true, Min = 10, Max = 50 }), 10, 50);

        Assert.Contains((10.0, 20.0), wide);
        Assert.Contains((30.0, 40.0), wide);
        Assert.DoesNotContain(wide, s => s.Item1 == 0);
        Assert.Contains((10.0, 20.0), narrow);
        Assert.Contains((30.0, 40.0), narrow);
    }

    [Fact]
    public void A_StripeColor_turns_stripes_on_in_that_color()
    {
        var layout = Line(y: new AxisOptions { StripeColor = "#eef3fb" });
        var stripes = Stripes(layout);

        Assert.NotEmpty(stripes);
        Assert.All(stripes, s => Assert.Equal("#eef3fb", layout.Scene.Styles.Get(s.Style).Fill));
    }

    [Fact]
    public void Category_stripes_cover_every_other_category_a_full_step_wide()
    {
        var layout = Bars(new AxisOptions { Stripes = true });
        var stripes = Stripes(layout).OrderBy(s => s.Bounds.X).ToList();
        var bars = All<RectNode>(layout.Scene.Series).Where(r => r.Bounds.Height > 0).OrderBy(r => r.Bounds.X).ToList();

        Assert.Equal(2, stripes.Count); // Q2 and Q4
        Assert.Equal(layout.Plot.Height, stripes[0].Bounds.Height, 2);
        Assert.Equal(stripes[0].Bounds.Width, stripes[1].Bounds.Width, 2);
        Assert.True(stripes[0].Bounds.X < bars[1].Bounds.X && stripes[0].Bounds.Right > bars[1].Bounds.Right);
        Assert.True(stripes[1].Bounds.X < bars[3].Bounds.X && stripes[1].Bounds.Right > bars[3].Bounds.Right);
        Assert.False(stripes[0].Bounds.X < bars[0].Bounds.Right);
    }

    [Fact]
    public void Numeric_x_stripes_run_vertically()
    {
        var layout = Line(x: new AxisOptions { Stripes = true });
        var stripes = Stripes(layout);

        Assert.NotEmpty(stripes);
        Assert.All(stripes, s => Assert.Equal(layout.Plot.Height, s.Bounds.Height, 2));
    }

    [Fact]
    public void Horizontal_bars_stripe_rows_with_X_and_value_gaps_with_Y()
    {
        var rows = Stripes(Bars(new AxisOptions { Stripes = true }, horizontal: true));
        Assert.Equal(2, rows.Count);
        Assert.All(rows, s => Assert.True(s.Bounds.Width > s.Bounds.Height));

        var layout = Bars(new AxisOptions(), new AxisOptions { Stripes = true }, horizontal: true);
        Assert.NotEmpty(Stripes(layout));
        Assert.All(Stripes(layout), s => Assert.Equal(layout.Plot.Height, s.Bounds.Height, 2));
    }

    [Theory]
    [InlineData(new double[0])]
    [InlineData(new[] { 5.0 })]
    [InlineData(new[] { 5.0, 5.0, 5.0 })]
    public void Edge_cases_render_without_throwing(double[] values)
    {
        var layout = Line(x: new AxisOptions { Stripes = true }, y: new AxisOptions { Stripes = true }, values: values);
        Assert.NotNull(layout.Scene);
    }

    [Fact]
    public void A_log_axis_stripes_every_other_decade_gap()
    {
        var layout = Line(y: new AxisOptions { Stripes = true, Scale = ScaleType.Log }, values: [1, 10, 100, 1000, 10000]);
        Assert.NotEmpty(Stripes(layout));
    }
}
