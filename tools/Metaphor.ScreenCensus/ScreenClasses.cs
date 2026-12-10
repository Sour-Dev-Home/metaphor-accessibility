namespace Metaphor.ScreenCensus;

/// <summary>A screen class the census lists: its type information and whether it is a choice screen
/// (<see cref="ScreenClasses.ChoiceBase"/>'s descendant that no class derives from) or a class the mod speaks that is
/// not one.</summary>
public sealed record ScreenClass(TypeInfoClass Type, bool Choice);

/// <summary>Picks the screen classes out of the exe's type information (#1917).</summary>
public static class ScreenClasses
{
    /// <summary>The base every cursor owner the cursor log names derives from, on build 548ddc95: each <c>screen=</c>
    /// class the mod knows has it among its bases in the exe's class hierarchy descriptors (this tool's reading,
    /// checked against <c>CursorScreens</c>' classes in docs/contributors/reference/screen-census.md).</summary>
    public const string ChoiceBase = "SingleChoiceBase@ope@ui@app";

    /// <summary>The namespace the cursor log's screen classes are in.</summary>
    public const string ChoiceNamespace = "@ope@ui@app";

    /// <summary>The choice screens in <paramref name="classes"/> (each derives from <see cref="ChoiceBase"/> and is no
    /// listed class's base, so it is the class an object on screen has, not a layer under one), then each class in
    /// <paramref name="alsoSpoken"/> that is in <paramref name="classes"/> and not a choice screen; sorted by name.
    /// </summary>
    public static IReadOnlyList<ScreenClass> Of(IReadOnlyList<TypeInfoClass> classes, IEnumerable<string> alsoSpoken)
    {
        ArgumentNullException.ThrowIfNull(classes);
        ArgumentNullException.ThrowIfNull(alsoSpoken);
        var bases = classes.SelectMany(c => c.Bases).ToHashSet(StringComparer.Ordinal);
        var choices = classes
            .Where(c => c.VtableRva is not null && c.Bases.Contains(ChoiceBase, StringComparer.Ordinal) && !bases.Contains(c.Name))
            .Select(c => new ScreenClass(c, true))
            .ToList();
        var chosen = choices.Select(c => c.Type.Name).ToHashSet(StringComparer.Ordinal);
        var byName = classes.GroupBy(c => c.Name, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var others = alsoSpoken.Distinct(StringComparer.Ordinal)
            .Where(name => !chosen.Contains(name) && byName.ContainsKey(name))
            .Select(name => new ScreenClass(byName[name], false));
        return choices.Concat(others).OrderBy(c => c.Type.Name, StringComparer.Ordinal).ToList();
    }
}
