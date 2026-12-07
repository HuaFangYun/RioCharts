using System.Globalization;
using RioCharts.AI;
using RioCharts.Core;
using RioCharts.Core.Data;
using RioCharts.Core.Definitions;
using RioCharts.Core.Layout;
using RioCharts.Core.Scene;

namespace RioCharts.Tests;

/// <summary><see cref="SeriesOptions.PercentFormat"/>: how pie and donut shares are written.</summary>
public class PiePercentFormatTests
{
    private static readonly LayoutOptions Options = new() { Width = 640, Height = 360, Culture = CultureInfo.InvariantCulture };

    private static readonly Dictionary<string, SeriesData> Votes = new()
    {
        ["p"] = SeriesData.FromCategories(["Yes", "No", "Blank"], [1234, 987, 3]), // 55.49 %, 44.38 %, 0.13 %
    };

    private static ChartLayoutResult Pie(string? percentFormat, string? format = null) => ChartLayout.Compute(new ChartDefinition
    {
        Series = [new SeriesOptions { Id = "p", Type = SeriesType.Pie, PercentFormat = percentFormat, Format = format }],
    }, Votes, Options);

    private static IEnumerable<Node> All(Node node) => node is GroupNode g ? g.Children.SelectMany(All).Prepend(g) : [node];

    private static List<string> Labels(ChartLayoutResult layout) =>
        [.. All(layout.Scene.Series).Concat(All(layout.Scene.Static)).OfType<TextNode>().Select(t => t.Text).Where(t => t.EndsWith('%'))];

    [Fact]
    public void By_default_shares_are_whole_percents()
    {
        var layout = Pie(null);

        Assert.Equal(["55%", "44%", "<1%"], Labels(layout));
        Assert.Equal("1,234 (55%)", layout.Tooltip.Slices[0].Value);
    }

    [Fact]
    public void A_percent_format_sets_the_decimals_in_labels_tooltips_and_the_legend()
    {
        var layout = Pie("0.0%");

        Assert.Equal(["55.5%", "44.4%", "0.1%"], Labels(layout));
        Assert.Equal("1,234 (55.5%)", layout.Tooltip.Slices[0].Value);
        Assert.Equal("Yes: 1,234 (55.5%)", layout.Legend[0].Tooltip);
    }

    [Fact]
    public void The_screen_reader_text_uses_it_too()
    {
        var layout = Pie("0.00%");

        Assert.Contains(All(layout.Scene.Series).OfType<GroupNode>(), n => n.AriaLabel?.Contains("Yes 55.49%", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void With_a_value_format_labels_show_values_and_tooltips_the_formatted_share()
    {
        var layout = Pie("0.0%", "0 votes");

        Assert.Empty(Labels(layout));
        Assert.Equal("1234 votes (55.5%)", layout.Tooltip.Slices[0].Value);
    }

    [Fact]
    public void An_invalid_format_falls_back_instead_of_throwing()
    {
        var layout = Pie("0.0%;;;;");

        Assert.Equal(3, layout.Tooltip.Slices.Count);
    }

    [Fact]
    public void Json_and_razor_carry_it()
    {
        var parsed = ChartDefinitionJson.Parse("""{ "series": [ { "type": "pie", "x": "answer", "y": "votes", "percentFormat": "0.0%" } ] }""");

        Assert.Empty(parsed.Errors);
        Assert.Equal("0.0%", parsed.Definition!.Series.Single().PercentFormat);
        Assert.Contains("\"percentFormat\": \"0.0%\"", ChartDefinitionJson.Serialize(parsed.Definition), StringComparison.Ordinal);
        Assert.Contains(" PercentFormat=\"0.0%\"", ChartRazor.FromDefinition(parsed.Definition, "Vote", "votes"), StringComparison.Ordinal);
    }

    [Fact]
    public void Razor_writes_Sort_as_a_parameter_on_pies()
    {
        var parsed = ChartDefinitionJson.Parse("""{ "series": [ { "type": "pie", "x": "answer", "y": "votes", "sort": "descending" } ] }""");

        var razor = ChartRazor.FromDefinition(parsed.Definition!, "Vote", "votes");

        Assert.Contains(" Sort=\"ChartSort.Descending\"", razor, StringComparison.Ordinal);
        Assert.DoesNotContain("do this in the query", razor, StringComparison.Ordinal);
    }
}
