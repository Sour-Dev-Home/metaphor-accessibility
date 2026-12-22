namespace Metaphor.Core.Settings;

/// <summary>A setting in the settings file that is one of a few words, where on or off is too coarse (#664): the key
/// <see cref="Name"/> inside the object <see cref="Group"/>, one of <see cref="Names"/> as the file writes them (said
/// as <see cref="SaidAs"/>), <see cref="Default"/> when the file has none. A feature module lists its choices
/// (<see cref="Features.IFeatureModule.Choices"/>), so the settings reference and the settings menu both come from them.
/// </summary>
public sealed record SettingChoice(
    string Group, string Name, IReadOnlyList<string> Names, IReadOnlyList<string> SaidAs, int Default)
{
    /// <summary>What the settings menu calls it.</summary>
    public string Spoken { get; init; } = "";

    /// <summary>What it does, for players: its row in <c>docs/players/reference/settings.md</c>.</summary>
    public string Description { get; init; } = "";

    /// <summary>Said once in the settings menu to a player whose file saves a level other than the new default (#1662),
    /// <c>{saved}</c> and <c>{default}</c> standing for the levels saved and recommended; null for a default that hasn't changed. It never changes their
    /// choice, and is remembered in <c>tipsHeard</c> as <c>default-changed-group.name</c>. A choice made through the mod
    /// itself (<see cref="SettingsEditor"/>) marks it heard in the same write (#2487): the note is for a level saved before
    /// the default changed, not for one the player has just picked.</summary>
    public string? DefaultChangedNote { get; init; }

    /// <summary>The tip id its <see cref="DefaultChangedNote"/> is remembered under in <c>tipsHeard</c>.</summary>
    public string DefaultChangedId => $"default-changed-{Path}";

    /// <summary>Where its row sits among the choices, smallest first.</summary>
    public int Order { get; init; }

    /// <summary>The level an older file's <c>true</c> means, when the key was once on or off (null for none).</summary>
    public int? TrueIs { get; init; }

    /// <summary>The level an older file's <c>false</c> means (null for none).</summary>
    public int? FalseIs { get; init; }

    /// <summary>A feature whose being on unlocks the levels from <see cref="GatedFrom"/> on (null for none): while it
    /// is off, those levels in the file act as the default and the settings menu doesn't offer them.</summary>
    public Enum? Gate { get; init; }

    /// <summary>The first index in <see cref="Names"/> that needs <see cref="Gate"/> on.</summary>
    public int GatedFrom { get; init; }

    /// <summary><c>group.name</c>, as the settings reference names it.</summary>
    public string Path => $"{Group}.{Name}";

    /// <summary>How many of <see cref="Names"/>, from the first, <paramref name="settings"/> allow.</summary>
    public int Available(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Gate is null || settings.IsOn(Gate) ? Names.Count : GatedFrom;
    }

    /// <summary>The index in <see cref="Names"/> that <paramref name="settings"/> give it; the default when they give
    /// none, or a level its <see cref="Gate"/> hasn't unlocked.</summary>
    public int From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var level = settings.Choice(this);
        return level < Available(settings) ? level : Default;
    }
}

/// <summary>How much of an item's position is spoken (#664, <see cref="SpokenChoices.Positions"/>).</summary>
public enum PositionLevel
{
    /// <summary>"Tonic, 3 of 37" on every focus: today's.</summary>
    Always,

    /// <summary>The "of total" on the first focus of a list only; then the item alone.</summary>
    FirstFocus,

    /// <summary>The item alone, or its number when it has no name.</summary>
    Never,
}

/// <summary>Choices several features speak, declared in the core because no feature may depend on another (ADR 0022);
/// the menus' module lists them with its own settings.</summary>
public static class SpokenChoices
{
    /// <summary>The "of total" after an item's position, in lists, menus and choices.</summary>
    public static SettingChoice Positions { get; } = new(
        "speech", "positions", ["always", "firstFocus", "never"], ["always", "first focus only", "never"],
        (int)PositionLevel.Always)
    {
        Spoken = "Positions",
        Description = "How much of an item's place is said, in lists, menus and choices: always, \"Tonic, 3 of 37\"; " +
            "first focus only, the \"of 37\" on the first item of a list; never, the name alone. In the file: " +
            "always, `firstFocus` or never. An older file's true and false mean always and never.",
        Order = 900,
        TrueIs = (int)PositionLevel.Always,
        FalseIs = (int)PositionLevel.Never,
    };
}
