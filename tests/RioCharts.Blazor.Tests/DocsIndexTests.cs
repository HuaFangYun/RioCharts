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
    public void Docs_index_matches_the_pages() => Matches(DocsIndex.OutputPath, DocsIndex.Build());

    [Fact]
    public void Docs_reference_matches_the_components() => Matches(DocsIndex.ReferencePath, DocsIndex.BuildReference());

    private static void Matches(string path, string expected)
    {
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

        var name = Path.GetFileName(path);
        var received = Path.Combine(Path.GetTempPath(), name.Replace(".g.cs", ".received.g.cs", StringComparison.Ordinal));
        File.WriteAllText(received, expected);
        var at = Enumerable.Range(0, Math.Min(current.Length, expected.Length)).FirstOrDefault(i => current[i] != expected[i], Math.Min(current.Length, expected.Length));
        Assert.Fail($"{name} is out of date from character {at}: \"{expected.Substring(at, Math.Min(80, expected.Length - at))}\" "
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

    [Fact]
    public void Every_reference_entry_has_its_own_anchor()
    {
        // The page gives each block an id and each member "block-member": a repeat would make links land on the wrong one.
        var model = new AgentGuide.Reference().Model();
        var anchors = model.Select(g => g.Anchor)
            .Concat(model.SelectMany(g => g.Blocks).Select(b => b.Anchor))
            .Concat(model.SelectMany(g => g.Blocks).SelectMany(b => b.Members.Select(m => b.Anchor + "-" + m.Name.ToLowerInvariant())))
            .ToList();
        var repeated = anchors.GroupBy(a => a).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(repeated.Count == 0, "Repeated anchors on the reference page: " + string.Join(", ", repeated));
    }

    [Fact]
    public void Reference_lists_every_component()
    {
        var listed = new AgentGuide.Reference().Model().SelectMany(g => g.Blocks).Select(b => b.Component).OfType<Type>().ToHashSet();
        var components = typeof(RioChart<>).Assembly.GetExportedTypes()
            .Where(t => typeof(Microsoft.AspNetCore.Components.IComponent).IsAssignableFrom(t) && !t.IsAbstract);
        Assert.All(components, c => Assert.Contains(c, listed));
    }

    [GeneratedRegex("""^        new\("([^"]*)", .*?, \[(.*)\]\),$""", RegexOptions.Multiline)]
    private static partial Regex PageLineRegex();

    [GeneratedRegex("""new\("([^"]*)", "(?:[^"\\]|\\.)*", [23]\)""")]
    private static partial Regex SectionRegex();
}
