namespace RioCharts.Docs.Layout;

/// <summary>A live example: its page and section, as a link.</summary>
public sealed record RefLink(string Href, string Title);

/// <summary>A parameter, property or enum value: its type and default (empty: none worth showing), what it does,
/// "read-only" or "static", the values of an enum type, and the examples that use it.</summary>
public sealed record RefMember(string Name, string Type, string Default, string Summary, string Note, string[] Values, RefLink[] Examples);

/// <summary>A method or constructor, as its C# signature.</summary>
public sealed record RefMethod(string Signature, string Summary);

/// <summary>A component, the parameters every series or annotation shares, or a type used by parameters.</summary>
public sealed record RefBlock(string Anchor, string Title, string Subtitle, string Summary, string Note, RefLink[] Examples, RefMember[] Members, RefMethod[] Methods);

public sealed record RefGroup(string Anchor, string Title, string Note, RefBlock[] Blocks);

/// <summary>
/// The reference page's data (<see cref="Groups"/>) is in DocsReference.g.cs, made by DocsIndexTests from the components,
/// their XML docs and the examples on the other pages.
/// </summary>
public static partial class DocsReference
{
    public const string Href = "reference";

    private static Dictionary<string, string>? _types;

    /// <summary>Type name → anchor, to link a parameter's type to its section ("AxisOptions?" → #axisoptions).</summary>
    public static Dictionary<string, string> TypeAnchors => _types ??= Groups
        .Single(g => g.Anchor == "types").Blocks
        .ToDictionary(b => b.Title.Split('<')[0], b => b.Anchor);

    public static string MemberAnchor(RefBlock block, RefMember member) => block.Anchor + "-" + member.Name.ToLowerInvariant();
}
