using RioCharts.Core.Data;

namespace RioCharts.Core.Layout;

internal static partial class ChartLayout
{
    /// <summary>Lowest and highest whole number read as a year on a numeric x axis.</summary>
    private const double FirstYear = 1800, LastYear = 2200;

    /// <summary>
    /// Years as numbers (an int <c>Year</c> as x): when the x axis has no format of its own and every x value is a whole
    /// number from 1800 to 2200, it is written as a year everywhere (axis, tooltips, screen reader text): 2024, not
    /// 2,024 or 2.024k. Otherwise the spec is returned as it is.
    /// </summary>
    internal static ChartDefinition WithYearFormat(ChartDefinition spec, IReadOnlyDictionary<string, SeriesData> data)
    {
        if (!string.IsNullOrEmpty(spec.X.Format) || spec.X.LabelFormatter is not null || spec.X.Scale == ScaleType.Log)
        {
            return spec;
        }

        var any = false;
        foreach (var s in spec.Series)
        {
            if (!data.TryGetValue(s.Id, out var d) || d.Count == 0)
            {
                continue;
            }

            if (d.Kind != XKind.Numeric)
            {
                return spec;
            }

            foreach (var x in d.X)
            {
                if (!double.IsFinite(x))
                {
                    continue;
                }

                if (x != Math.Floor(x) || x < FirstYear || x > LastYear)
                {
                    return spec;
                }

                any = true;
            }
        }

        return any ? spec with { X = spec.X with { Format = "0" } } : spec;
    }

    /// <summary>
    /// The smallest tick step for values that are counts: 1 when every series has <see cref="Aggregate.Count"/>
    /// (no half items), else 0.
    /// </summary>
    private static double CountStep(IEnumerable<SeriesOptions> series)
    {
        var any = false;
        foreach (var s in series)
        {
            if (s.Aggregate != Aggregate.Count)
            {
                return 0;
            }

            any = true;
        }

        return any ? 1 : 0;
    }
}
