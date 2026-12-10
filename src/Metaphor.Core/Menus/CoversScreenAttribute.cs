namespace Metaphor.Core.Menus;

/// <summary>Names a screen class a feature speaks without a <see cref="Screen"/> of that class: one whose cursor reaches
/// the mod under another name (the details views, named <c>details:skills</c>) or one the mod speaks by a key, not a
/// cursor (the command wheel). The screen census reads it as voiced (#1917); nothing at run time reads it.</summary>
/// <param name="screenClass">The class, as the exe's type information names it (<c>BTL_ClassChange@ope@ui@app</c>).
/// </param>
/// <param name="spokenAs">How the feature reaches it, for the census's evidence column.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class CoversScreenAttribute(string screenClass, string spokenAs) : Attribute
{
    /// <summary>The class covered.</summary>
    public string ScreenClass { get; } = screenClass;

    /// <summary>How the feature reaches it.</summary>
    public string SpokenAs { get; } = spokenAs;
}
