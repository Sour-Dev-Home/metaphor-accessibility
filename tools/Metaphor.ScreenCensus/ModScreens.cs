using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Metaphor.Core.Menus;
using Metaphor.Features.Menus;

namespace Metaphor.ScreenCensus;

/// <summary>How far the mod speaks a screen class.</summary>
public enum ScreenStatus
{
    /// <summary>A feature speaks it: it is in the Menus feature's <c>KnownScreens.All</c>, or a feature declares it with
    /// <see cref="CoversScreenAttribute"/>.</summary>
    Voiced,

    /// <summary>The mod's code names it (a cursor read, a confirm question, a feature's own list), but no feature
    /// claims it in <c>KnownScreens.All</c>: something on it may be said, and its focus is the unknown-screen position.
    /// </summary>
    Partly,

    /// <summary>Nothing in the mod names it: if it opens, only <c>UnknownScreenFocus</c>'s "n of total" is said.</summary>
    Unhandled,
}

/// <summary>What the mod knows of each screen class (#1917): the classes <c>KnownScreens.All</c> speaks, with the
/// member that declares each, and the classes the mod's source names anywhere.</summary>
public sealed partial class ModScreens
{
    private readonly IReadOnlyDictionary<string, string> voiced;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> named;

    /// <param name="voiced">Each spoken class and the member that declares it.</param>
    /// <param name="named">Each class the source names and the files (relative to <c>src/</c>) that name it.</param>
    public ModScreens(IReadOnlyDictionary<string, string> voiced, IReadOnlyDictionary<string, IReadOnlyList<string>> named)
    {
        ArgumentNullException.ThrowIfNull(voiced);
        ArgumentNullException.ThrowIfNull(named);
        this.voiced = voiced;
        this.named = named;
    }

    /// <summary>The classes a feature speaks, real ones only (a mod-made name such as <c>slots:load</c> has no
    /// <c>@</c>).</summary>
    public IEnumerable<string> VoicedClasses => voiced.Keys;

    /// <summary>The mod as built, with the source under <paramref name="sourceRoot"/> (the repository's <c>src/</c>).
    /// </summary>
    public static ModScreens Load(string sourceRoot)
    {
        var voiced = new Dictionary<string, string>(Voiced(KnownScreens.All), StringComparer.Ordinal);
        foreach (var (screenClass, evidence) in Covered(FeatureTypes()))
        {
            voiced.TryAdd(screenClass, evidence);
        }
        return new(voiced, NamedIn(sourceRoot));
    }

    /// <summary>Each class a type in <paramref name="types"/> declares with <see cref="CoversScreenAttribute"/>, and
    /// the evidence: "&lt;type&gt; covers it (&lt;how&gt;)". The first type to declare a class wins.</summary>
    public static IReadOnlyDictionary<string, string> Covered(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        var covered = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var type in types)
        {
            foreach (var cover in type.GetCustomAttributes<CoversScreenAttribute>(inherit: false))
            {
                covered.TryAdd(cover.ScreenClass, $"{type.Name} covers it ({cover.SpokenAs})");
            }
        }
        return covered;
    }

    // The feature projects that speak screens, and Core, in a fixed order.
    private static IEnumerable<Type> FeatureTypes() =>
        new[] { typeof(KnownScreens).Assembly, typeof(Metaphor.Features.Battle.CommandWheel).Assembly, typeof(Screen).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .OrderBy(t => t.FullName, StringComparer.Ordinal);

    /// <summary>A class's status and its evidence: the declaring member, the files that name it, or <c>none</c>.
    /// </summary>
    public (ScreenStatus Status, string Evidence) Of(string screenClass)
    {
        if (voiced.TryGetValue(screenClass, out var member))
        {
            return (ScreenStatus.Voiced, member);
        }
        return named.TryGetValue(screenClass, out var files)
            ? (ScreenStatus.Partly, "named in " + string.Join(", ", files))
            : (ScreenStatus.Unhandled, "none");
    }

    /// <summary>Each real class in <paramref name="known"/> and the static member that declares its screen, found by
    /// reflection over the Menus feature and Core: a single <see cref="Screen"/> member first, else a list that holds
    /// it, else <c>KnownScreens.All</c>.</summary>
    public static IReadOnlyDictionary<string, string> Voiced(IEnumerable<Screen> known)
    {
        ArgumentNullException.ThrowIfNull(known);
        var screens = known.Where(s => s.ScreenClass.Contains('@', StringComparison.Ordinal)).ToList();
        var single = new Dictionary<string, string>(StringComparer.Ordinal);
        var lists = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (owner, value) in ScreenMembers())
        {
            foreach (var screen in value switch { Screen s => [s], IEnumerable<Screen> many => many, _ => [] })
            {
                var target = value is Screen ? single : lists;
                if (screens.Contains(screen))
                {
                    target.TryAdd(screen.ScreenClass, $"{owner} ({screen.Name})");
                }
            }
        }
        return screens.Select(s => s.ScreenClass).Distinct(StringComparer.Ordinal).ToDictionary(
            c => c,
            c => single.GetValueOrDefault(c) ?? lists.GetValueOrDefault(c) ?? "KnownScreens.All",
            StringComparer.Ordinal);
    }

    /// <summary>Each class name in a string literal ending <c>@ui@app"</c> in the <c>.cs</c> files under
    /// <paramref name="sourceRoot"/>, with the files (relative, <c>/</c>-separated, sorted) that name it.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> NamedIn(string sourceRoot)
    {
        ArgumentNullException.ThrowIfNull(sourceRoot);
        var found = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None };
        foreach (var file in Directory.EnumerateFiles(sourceRoot, "*.cs", options))
        {
            var relative = Path.GetRelativePath(sourceRoot, file).Replace('\\', '/');
            if (relative.Split('/').Any(part => part is "bin" or "obj"))
            {
                continue;
            }
            foreach (Match match in ClassLiteral().Matches(File.ReadAllText(file)))
            {
                var name = match.Groups[1].Value;
                if (!found.TryGetValue(name, out var files))
                {
                    found[name] = files = new(StringComparer.Ordinal);
                }
                files.Add(relative);
            }
        }
        return found.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)[.. p.Value], StringComparer.Ordinal);
    }

    private static IEnumerable<(string Owner, object? Value)> ScreenMembers()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var types = typeof(KnownScreens).Assembly.GetTypes().Concat(typeof(Screen).Assembly.GetTypes())
            .Where(t => !t.IsGenericTypeDefinition && !t.Name.Contains('<', StringComparison.Ordinal))
            .OrderBy(t => t.FullName, StringComparer.Ordinal);
        foreach (var type in types)
        {
            foreach (var member in type.GetMembers(flags).OrderBy(m => m.MetadataToken))
            {
                var (memberType, read) = member switch
                {
                    PropertyInfo p when p.GetIndexParameters().Length == 0 && p.GetMethod is not null =>
                        (p.PropertyType, (Func<object?>)(() => p.GetValue(null))),
                    FieldInfo f when !f.IsDefined(typeof(CompilerGeneratedAttribute)) &&
                                     !f.Name.Contains('<', StringComparison.Ordinal) =>
                        (f.FieldType, () => f.GetValue(null)),
                    _ => (null, null),
                };
                if (memberType is null || read is null || type == typeof(KnownScreens) ||
                    !(memberType == typeof(Screen) || typeof(IEnumerable<Screen>).IsAssignableFrom(memberType)))
                {
                    continue;
                }
                yield return ($"{type.Name}.{member.Name}", read());
            }
        }
    }

    [GeneratedRegex("\"([^\"\\s]+@ui@app)\"")]
    private static partial Regex ClassLiteral();
}
