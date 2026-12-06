namespace RioCharts.Docs.Layout;

/// <summary>The site's pages in reading order: the sidebar, and the previous/next links under each page.</summary>
public static class DocsNav
{
    public sealed record Page(string Href, string Title);

    public sealed record Group(string Name, Page[] Pages);

    public static readonly Group[] Groups =
    [
        new("Start", [new("", "Overview"), new("getting-started", "Getting started"), new("from-apexcharts", "Coming from ApexCharts"), new("component-libraries", "Component libraries"), new("versions", "Versions and support"), new("about", "About")]),
        // Most used first, then by family: comparing and changes, part of a whole, distributions, grids,
        // time spans and finance, single values, geography. The Gallery tiles and its table follow this order.
        new("Charts",
        [
            new("gallery", "Gallery"), new("lines-and-areas", "Lines and areas"), new("bars", "Bars and stacking"), new("pies", "Pie, donut and radial"),
            new("scatter", "Scatter and bubbles"), new("dumbbells", "Dumbbell charts"), new("waterfall", "Waterfall"), new("radar", "Radar"),
            new("treemap", "Treemap"), new("funnels", "Funnels"), new("histogram", "Histogram"), new("box-plots", "Box plots"),
            new("heatmap", "Heatmap"), new("calendar", "Calendar heatmap"), new("range-bars", "Range bars and timelines"),
            new("candlesticks", "Candlesticks"), new("gauges", "Gauges"), new("bullets", "Bullet charts"), new("maps", "World maps"),
        ]),
        // Features, by what they are for: the data, working with the chart, and how it looks and leaves the app.
        new("Data and axes", [new("axes", "Axes and time"), new("annotations", "Annotations"), new("error-bars", "Error bars"), new("live-data", "Live data"), new("large-data", "Large data")]),
        new("Interaction", [new("tooltips", "Tooltips"), new("clicks-and-selection", "Clicks and selection"), new("zoom", "Zoom and pan"), new("keyboard", "Keyboard access")]),
        new("Look and output", [new("compact", "Compact charts"), new("theming", "Theming"), new("animations", "Animations"), new("languages", "Languages and texts"), new("export", "Export and download")]),
        new("Beyond Blazor", [new("definitions", "Chart definitions"), new("dashboards", "Dashboards and the editor"), new("server-export", "Server-side export"), new("ai", "AI agents and MCP")]),
        new("Reference", [new("reference", "Components and parameters")]),
    ];

    public static readonly Page[] All = Groups.SelectMany(g => g.Pages).ToArray();

    public static int IndexOf(string relativePath)
    {
        var path = relativePath.Split('?', '#')[0].Trim('/');
        return Array.FindIndex(All, p => p.Href == path);
    }
}
