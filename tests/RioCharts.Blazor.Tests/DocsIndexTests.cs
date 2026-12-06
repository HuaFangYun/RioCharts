using System.Text.RegularExpressions;

namespace RioCharts.Blazor.Tests;

/// <summary>
/// The docs site's index (contents of each page, search) matches the pages and the XML docs. After
/// adding or renaming an example or heading, accept the new file with
/// <c>RIOCHARTS_ACCEPT_SNAPSHOTS=1 dotnet test</c>.
/// </summary>
public partial class DocsIndexTests
{
    [Fact]
    public void Docs_index_matches_the_pages()
    {
        var expected = DocsIndex.Build();
        var path = DocsIndex.OutputPath;
        var current = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : null;
        if (current == expected)
        {
            return;
        }

        if (current is null || Environment.GetEnvironmentVariable("RIOCHARTS_ACCEPT_SNAPSHOTS") == "1")
        {
            File.WriteAllText(path, expected);
            return;
        }

        var received = Path.Combine(Path.GetTempPath(), "DocsIndex.received.g.cs");
        File.WriteAllText(received, expected);
        var at = Enumerable.Range(0, Math.Min(current.Length, expected.Length)).FirstOrDefault(i => current[i] != expected[i], Math.Min(current.Length, expected.Length));
        Assert.Fail($"DocsIndex.g.cs is out of date from character {at}: \"{expected.Substring(at, Math.Min(80, expected.Length - at))}\" "
            + $"(new version: {received}). If the change is intended, run with RIOCHARTS_ACCEPT_SNAPSHOTS=1.");
    }

    [Fact]
    public void Every_section_on_a_page_has_its_own_anchor()
    {
        // A repeated title makes two sections share an id: links and the contents list reach only the first.
        var index = DocsIndex.Build();
        foreach (Match page in PageLineRegex().Matches(index))
        {
            var anchors = SectionRegex().Matches(page.Groups[2].Value).Select(m => m.Groups[1].Value).ToList();
            var repeated = anchors.GroupBy(a => a).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.True(repeated.Count == 0, $"Page '{page.Groups[1].Value}' has more than one section with the anchor: {string.Join(", ", repeated)}.");
        }
    }

    [GeneratedRegex("""^        new\("([^"]*)", .*?, \[(.*)\]\),$""", RegexOptions.Multiline)]
    private static partial Regex PageLineRegex();

    [GeneratedRegex("""new\("([^"]*)", "(?:[^"\\]|\\.)*", [23]\)""")]
    private static partial Regex SectionRegex();
}
