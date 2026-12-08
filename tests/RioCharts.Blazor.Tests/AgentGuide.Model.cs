using System.Reflection;
using Microsoft.AspNetCore.Components;
using RioCharts.Core;

namespace RioCharts.Blazor.Tests;

/// <summary>A component, the shared parameters of a family (every series), or a type used by parameters.</summary>
internal sealed record RefBlock(string Anchor, string Title, string Subtitle, string Summary, string Note, List<RefMember> Members, List<RefMember> Methods, Type? Component);

/// <summary>A parameter, property or enum value; for methods, Name is the signature.</summary>
internal sealed record RefMember(string Name, string Type, string Default, string Summary, string[] Values, string Note, PropertyInfo? Property);

internal sealed record RefGroup(string Anchor, string Title, string Note, List<RefBlock> Blocks);

internal static partial class AgentGuide
{
    /// <summary>
    /// The same reference as <see cref="Build"/> writes into llms-full.txt, as data for the docs site's reference page:
    /// the chart, every series and annotation with their parameters, and the types those use.
    /// </summary>
    internal sealed partial class Reference
    {
        public const string EverySeries = "every-series";
        public const string EveryAnnotation = "every-annotation";

        public List<RefGroup> Model()
        {
            var components = Blazor.GetExportedTypes()
                .Where(t => typeof(IComponent).IsAssignableFrom(t) && !t.IsAbstract)
                .ToList();
            var series = components.Where(t => IsA(t, typeof(SeriesBase<>))).OrderBy(Tag, StringComparer.Ordinal).ToList();
            var annotations = components.Where(t => IsA(t, typeof(AnnotationBase))).ToList();
            var other = components.Except(series).Except(annotations).Where(t => t != typeof(RioChart<>)).ToList();
            var annotationLike = annotations.Concat(other).OrderBy(Tag, StringComparer.Ordinal).ToList();

            var chart = ComponentBlock(typeof(RioChart<>), typeof(ComponentBase));
            chart.Methods.AddRange(MethodMembers(typeof(RioChart<>)));

            var seriesBlocks = new List<RefBlock>
            {
                new(EverySeries, "Every series", "SeriesBase<TItem>", "Every series component takes these, plus its own.", "",
                    ParameterMembers(typeof(SeriesBase<>), typeof(ComponentBase)), [], null),
            };
            seriesBlocks.AddRange(series.Select(t => ComponentBlock(t, typeof(SeriesBase<>))));

            var annotationBlocks = new List<RefBlock>
            {
                new(EveryAnnotation, "Every annotation", "AnnotationBase", "Every annotation component takes these, plus its own.", "",
                    ParameterMembers(typeof(AnnotationBase), typeof(ComponentBase)), [], null),
            };
            annotationBlocks.AddRange(annotationLike.Select(t => ComponentBlock(t, typeof(AnnotationBase))));

            Collect(typeof(RioChartDefaults));
            var typeBlocks = new List<RefBlock>();
            for (var i = 0; i < _types.Count; i++)
            {
                typeBlocks.Add(TypeBlock(_types[i]));
            }

            return
            [
                new("chart", "Chart", "", [chart]),
                new("series", "Series", "Each series is a child of <RioChart>.", seriesBlocks),
                new("annotations", "Annotations", "Lines, bands and notes drawn on the plot: children of <RioChart>.", annotationBlocks),
                new("types", "Types used by parameters", "Options records, event arguments and enums.",
                    [.. typeBlocks.OrderBy(b => b.Title, StringComparer.Ordinal)]),
            ];
        }

        private static string Tag(Type type) => type.Name.Split('`')[0];

        public static string Anchor(Type type) => Tag(type).ToLowerInvariant();

        private RefBlock ComponentBlock(Type type, Type stopAt)
        {
            var subtitle = type.IsGenericTypeDefinition ? Name(type) : "";
            var note = stopAt == typeof(SeriesBase<>) ? "Plus the parameters of every series."
                : stopAt == typeof(AnnotationBase) && IsA(type, typeof(AnnotationBase)) ? "Plus the parameters of every annotation." : "";
            return new RefBlock(Anchor(type), "<" + Tag(type) + ">", subtitle, Summary(type) ?? "", note, ParameterMembers(type, stopAt), [], type);
        }

        /// <summary>The same parameters, order and defaults as the guide's list: settings first, then events.</summary>
        private List<RefMember> ParameterMembers(Type type, Type stopAt)
        {
            var defaults = Instance(type);
            static int First(string name) => Array.IndexOf<string>(["Items", "ChildContent", "Title", "Height", "Width"], name) is var i and >= 0 ? i : 99;
            var list = new List<(bool Event, int Order, RefMember Member)>();
            for (var t = type; t is not null && t != stopAt && !(t.IsGenericType && t.GetGenericTypeDefinition() == stopAt); t = t.BaseType)
            {
                var declaring = t.IsGenericType ? t.GetGenericTypeDefinition() : t;
                foreach (var p in declaring.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (p.GetCustomAttribute<ParameterAttribute>() is null)
                    {
                        continue;
                    }

                    Collect(p.PropertyType);
                    var member = new RefMember(p.Name, Name(p.PropertyType, _nullability.Create(p)), DefaultText(defaults, p.Name) ?? EnumDefault(defaults, p),
                        Summary(p) ?? "", EnumValues(p.PropertyType), "", p);
                    list.Add((p.PropertyType.Name.StartsWith("EventCallback", StringComparison.Ordinal), First(p.Name), member));
                }
            }

            return [.. list.OrderBy(l => l.Event).ThenBy(l => l.Order).Select(l => l.Member)];
        }

        private IEnumerable<RefMember> MethodMembers(Type type) =>
            type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && !Hidden(m) && m.GetBaseDefinition().DeclaringType == m.DeclaringType)
                .Select(m =>
                {
                    foreach (var p in m.GetParameters())
                    {
                        Collect(p.ParameterType);
                    }

                    return new RefMember(Signature(m), "", "", Summary(m) ?? "", [], "", null);
                })
                .ToList();

        private RefBlock TypeBlock(Type type)
        {
            var kind = type.IsEnum ? "enum" : type.IsValueType ? "struct" : type.GetMethod("<Clone>$") is not null ? "record" : type.IsInterface ? "interface" : "class";
            var subtitle = $"{kind}, {type.Namespace}";
            var title = Name(type);
            var members = new List<RefMember>();
            var methods = new List<RefMember>();
            var note = "";

            if (type.IsEnum)
            {
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.GetCustomAttribute<ObsoleteAttribute>() is null))
                {
                    members.Add(new RefMember(field.Name, "", "", Summary(field) ?? "", [], "", null));
                }

                if (type.GetCustomAttribute<FlagsAttribute>() is not null)
                {
                    note = "Flags: combine values with |.";
                }

                return new RefBlock(Tag(type).ToLowerInvariant(), title, subtitle, Summary(type) ?? "", note, members, methods, null);
            }

            var defaults = Instance(type);
            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .Where(p => p.GetIndexParameters().Length == 0 && p.Name != "EqualityContract")
                .ToList();
            if (properties.Count > 60)
            {
                // E.g. ChartTexts: one string per text. The names say enough.
                note = $"{properties.Count} properties, one per text: " + string.Join(", ", properties.Select(p => p.Name)) + ".";
            }
            else
            {
                foreach (var p in properties)
                {
                    Collect(p.PropertyType);
                    var settable = p.SetMethod?.IsPublic == true;
                    var isStatic = p.GetMethod?.IsStatic == true;
                    members.Add(new RefMember(p.Name, Name(p.PropertyType, _nullability.Create(p)),
                        settable ? DefaultText(defaults, p.Name) ?? EnumDefault(defaults, p) : "", Summary(p) ?? "", EnumValues(p.PropertyType),
                        isStatic ? "static" : settable ? "" : "read-only", p));
                }
            }

            foreach (var c in type.GetConstructors().Where(c => c.GetParameters().Length > 0 && !(c.GetParameters() is [var only] && only.ParameterType == type)))
            {
                methods.Add(new RefMember("new " + Name(type).Split('<')[0] + "(" + Parameters(c) + ")", "", "", Summary(c) ?? "", [], "", null));
            }

            foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Where(m => !m.IsSpecialName && !Hidden(m)))
            {
                methods.Add(new RefMember(Signature(m), "", "", Summary(m) ?? "", [], "", null));
            }

            return new RefBlock(Tag(type).ToLowerInvariant(), title, subtitle, Summary(type) ?? "", note, members, methods, null);
        }

        private static string[] EnumValues(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            return type.IsEnum ? [.. type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.GetCustomAttribute<ObsoleteAttribute>() is null).Select(f => f.Name)] : [];
        }

        /// <summary>
        /// An enum's default even when it is the first value, which the guide leaves out: on the reference page the values
        /// are listed, so the default says which one applies.
        /// </summary>
        private static string EnumDefault(object? instance, PropertyInfo property)
        {
            if (instance is null || !property.PropertyType.IsEnum || property.GetMethod is null)
            {
                return "";
            }

            try
            {
                var p = instance.GetType().GetProperty(property.Name, BindingFlags.Public | BindingFlags.Instance);
                return p?.GetValue(instance) is Enum e && Enum.IsDefined(e.GetType(), e) ? $"{e.GetType().Name}.{e}" : "";
            }
            catch (TargetInvocationException)
            {
                return "";
            }
        }
    }
}
