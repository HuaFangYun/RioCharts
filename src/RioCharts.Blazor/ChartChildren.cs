using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace RioCharts.Blazor;

/// <summary>
/// Renders the chart's child content (the series and annotations) only when its version
/// changes: when the page rendered the chart with new parameters, not when the chart lays out or
/// redraws by itself. Re-running the page's markup on the chart's own renders would evaluate
/// <c>Items="GetOrders()"</c> again, hand the series a new list, and lay out forever.
/// </summary>
internal sealed class ChartChildren : IComponent
{
    internal const string ContentName = "Content";
    internal const string VersionName = "Version";

    private RenderHandle _handle;
    private RenderFragment? _content;
    private int _version;
    private bool _rendered;

    public void Attach(RenderHandle renderHandle) => _handle = renderHandle;

    public Task SetParametersAsync(ParameterView parameters)
    {
        // Read by hand: no reflection, so trimmed and AOT apps keep working.
        var content = parameters.GetValueOrDefault<RenderFragment?>(ContentName);
        var version = parameters.GetValueOrDefault<int>(VersionName);
        if (_rendered && version == _version)
        {
            return Task.CompletedTask;
        }

        (_content, _version, _rendered) = (content, version, true);
        _handle.Render(Build);
        return Task.CompletedTask;
    }

    private void Build(RenderTreeBuilder builder) => builder.AddContent(0, _content);
}
