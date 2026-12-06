namespace RioCharts.Docs.Layout;

/// <summary>What a search result is.</summary>
public enum IndexKind
{
    Page,
    Section,
    Chart,
    Component,
    Type,
    Parameter,
    Member,
}

/// <summary>A heading or example on a page: its anchor, title and level (2 or 3).</summary>
public sealed record IndexSection(string Anchor, string Title, int Level);

/// <summary>A page of the sidebar with its sections in order.</summary>
public sealed record IndexPage(string Href, string Title, string Lead, IndexSection[] Sections);

/// <summary>A chart from the Gallery, or a component or parameter and the example that shows it.</summary>
public sealed record IndexEntry(IndexKind Kind, string Title, string Href, string Context, string Text);

/// <summary>
/// The site's index: the "On this page" list and search. The data (<see cref="Pages"/>, <see cref="Entries"/>)
/// is in DocsIndex.g.cs, made by DocsIndexTests from the pages and the XML docs.
/// </summary>
public static partial class DocsIndex
{
    public static IndexPage? Page(string relativePath)
    {
        var path = relativePath.Split('?', '#')[0].Trim('/');
        return Array.Find(Pages, p => p.Href == path);
    }

    /// <summary>One thing search can find.</summary>
    public sealed record Item(IndexKind Kind, string Title, string Href, string Context, string Text)
    {
        internal readonly string TitleKey = Key(Title);
        internal readonly string ContextKey = Key(Context);
        internal readonly string TextKey = Key(Text);
    }

    private static Item[]? _items;

    public static Item[] Items => _items ??= Pages
        .SelectMany(p => p.Sections
            .Select(s => new Item(IndexKind.Section, s.Title, p.Href + "#" + s.Anchor, p.Title, ""))
            .Prepend(new Item(IndexKind.Page, p.Title, p.Href, "", p.Lead)))
        .Concat(Entries.Select(e => new Item(e.Kind, e.Title, e.Href, e.Context, e.Text)))
        .Concat(ReferenceItems())
        .ToArray();

    /// <summary>
    /// Every component, type, parameter and property of the reference page. A parameter's context names the example that
    /// shows it best, so "Curve" says where to see it.
    /// </summary>
    private static IEnumerable<Item> ReferenceItems()
    {
        foreach (var group in DocsReference.Groups)
        {
            var isType = group.Anchor == "types";
            foreach (var block in group.Blocks)
            {
                yield return new Item(isType ? IndexKind.Type : IndexKind.Component, block.Title, DocsReference.Href + "#" + block.Anchor,
                    isType ? block.Subtitle : "Reference", Plain(block.Summary));
                foreach (var member in block.Members)
                {
                    var context = block.Title + (member.Examples is [var first, ..] ? " · shown in " + first.Title : "");
                    yield return new Item(isType ? IndexKind.Member : IndexKind.Parameter, member.Name,
                        DocsReference.Href + "#" + DocsReference.MemberAnchor(block, member), context, Plain(member.Summary));
                }
            }
        }
    }

    private static string Plain(string doc) => doc.Replace("`", "", StringComparison.Ordinal);

    /// <summary>
    /// The best matches for a query: every word must appear in the title, the context or the text; titles weigh most,
    /// and pages come before sections, charts, components and parameters.
    /// </summary>
    public static List<Item> Search(string query, int max = 40)
    {
        var q = Key(query);
        var words = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return [];
        }

        var hits = new List<(Item Item, int Score)>();
        foreach (var item in Items)
        {
            var score = 0;
            foreach (var word in words)
            {
                var s = item.TitleKey.StartsWith(word, StringComparison.Ordinal) || item.TitleKey.Contains(" " + word, StringComparison.Ordinal) ? 12
                    : item.TitleKey.Contains(word, StringComparison.Ordinal) ? 8
                    : item.ContextKey.Contains(word, StringComparison.Ordinal) ? 3
                    : item.TextKey.Contains(word, StringComparison.Ordinal) ? 1
                    : 0;
                if (s == 0)
                {
                    score = 0;
                    break;
                }

                score += s;
            }

            if (score == 0)
            {
                continue;
            }

            if (item.TitleKey == q)
            {
                score += 30;
            }
            else if (item.TitleKey.StartsWith(q, StringComparison.Ordinal))
            {
                score += 15;
            }

            score += item.Kind switch
            {
                IndexKind.Page => 6,
                IndexKind.Chart => 5,
                IndexKind.Section => 4,
                IndexKind.Component => 3,
                IndexKind.Type => 2,
                IndexKind.Parameter => 1,
                _ => 0,
            };
            hits.Add((item, score));
        }

        return hits
            .OrderByDescending(h => h.Score)
            .ThenBy(h => h.Item.Title.Length)
            .Select(h => h.Item)
            .DistinctBy(i => (i.Kind, i.Title, i.Href))
            .Take(max)
            .ToList();
    }

    /// <summary>Lowercase, with "&lt;", "&gt;" and punctuation as spaces: "&lt;LineSeries&gt;" matches "lineseries".</summary>
    private static string Key(string text)
    {
        var chars = text.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
