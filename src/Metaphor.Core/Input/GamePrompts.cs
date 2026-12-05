namespace Metaphor.Core.Input;

/// <summary>One of a screen's game keys (#1029): what it <see cref="Does"/> and the game actions whose bound keys do it;
/// a key that is no action, such as the name entry's Enter, is <see cref="Fixed"/> instead.</summary>
public sealed record GamePrompt(string Does, params GameAction[] Actions)
{
    /// <summary>A key said as written, not read from the bindings.</summary>
    public string? Fixed { get; init; }

    /// <summary>"Move: W, A, S and D", with the keys bound now.</summary>
    public string Said(BoundKeys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return $"{Does}: {Fixed ?? GamePrompts.Joined([.. Actions.Select(keys.Name)])}";
    }
}

/// <summary>A screen's game keys in the order its prompt bar would show them (#1029): <see cref="Where"/> names the
/// screen as said, <see cref="Id"/> as the code knows it.</summary>
public sealed record ScreenPrompts(string Id, string Where, IReadOnlyList<GamePrompt> Prompts)
{
    /// <summary>"Game keys in the field. Move: W, A, S and D. ...", with the player's bindings now.</summary>
    public string Line(BoundKeys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return $"Game keys {Where}. {string.Join(". ", Prompts.Select(prompt => prompt.Said(keys)))}.";
    }
}

/// <summary>Chapter 1's screens' game keys (#1029). The game's prompt bar (<c>GuideLayout</c>) is located but not read
/// live (docs/findings/button-prompt-guide-bar-static.md), so each screen's keys are derived: the actions from the
/// recorded defaults (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md) and Key Configuration's rows, said
/// through the player's bindings (<see cref="BoundKeys"/>). Game build 548ddc95… (Steam build 18330018). That each
/// screen's prompt bar shows these, in this order, is [NEEDS VERIFICATION] by ear per screen, as each notes.</summary>
public static class GamePrompts
{
    private static readonly GamePrompt Choose = new("Choose", GameActions.Confirm);
    private static readonly GamePrompt Back = new("Back", GameActions.Cancel);

    /// <summary>The field, walking: the four movement actions, Confirm and Menu. That Confirm talks or checks in the
    /// field is [NEEDS VERIFICATION]; Tab opening the menu is the Menu action's (BoundKeys.cs).</summary>
    public static ScreenPrompts Field { get; } = new("Field", "in the field",
    [
        new("Move", GameActions.MoveW, GameActions.MoveA, GameActions.MoveS, GameActions.MoveD),
        new("Talk or check", GameActions.Confirm),
        new("Open the menu", GameActions.Menu),
    ]);

    /// <summary>A battle: the command wheel's commands in its keyboard line's order (#1504), matched to Key
    /// Configuration's Battle rows in the raw source above; Formation and Target are [NEEDS VERIFICATION] there.</summary>
    public static ScreenPrompts Battle { get; } = new("Battle", "in a battle",
    [
        new("Archetype", GameActions.Archetype), new("Melee", GameActions.Melee), new("Guard", GameActions.Guard),
        new("Synthesis", GameActions.Synthesis), new("Item", GameActions.Item), new("Pass", GameActions.Pass),
        new("Retry", GameActions.Retry), new("Analyse", GameActions.Analyse), new("Assist", GameActions.Assist),
        new("Status", GameActions.Status), new("Auto Battle", GameActions.AutoBattle),
        new("Tactics", GameActions.Tactics),
        new("Formation", GameActions.FormationUp, GameActions.FormationDown),
        new("Target", GameActions.TargetLeft, GameActions.TargetRight),
    ]);

    /// <summary>A dialogue line: Confirm advances it. [NEEDS VERIFICATION] by ear; the game-over screen's line takes
    /// Confirm the same way (GameOverScreen.cs).</summary>
    public static ScreenPrompts Dialogue { get; } = new("Dialogue", "in dialogue", [new("Next line", GameActions.Confirm)]);

    /// <summary>Any other menu: Common's Confirm and Cancel/Back. [NEEDS VERIFICATION] per menu.</summary>
    public static ScreenPrompts Menu { get; } = new("Menu", "in menus", [Choose, Back]);

    /// <summary>The main menu. That Back closes it is [NEEDS VERIFICATION].</summary>
    public static ScreenPrompts MainMenu { get; } =
        new("MainMenu", "on the main menu", [Choose, new("Close the menu", GameActions.Cancel)]);

    /// <summary>The game's settings pages: the Menu action, Tab, opened Restore Defaults by ear on 2026-12-04 (#1565,
    /// BoundKeys.cs); the rest [NEEDS VERIFICATION].</summary>
    public static ScreenPrompts Settings { get; } =
        new("Settings", "in the settings", [Choose, Back, new("Restore defaults", GameActions.Menu)]);

    /// <summary>The travel map. [NEEDS VERIFICATION]: its route and day prompts aren't matched to actions yet.</summary>
    public static ScreenPrompts TravelMap { get; } = new("TravelMap", "on the travel map",
        [new("Travel to the place", GameActions.Confirm), Back]);

    /// <summary>The name entry while typing: Enter ends it as a window character, no action
    /// (docs/findings/name-entry-enter-is-a-window-character.md).</summary>
    public static ScreenPrompts NameEntryTyping { get; } = new("NameEntryTyping", "on the name entry screen",
        [new("Finish typing the name") { Fixed = "Enter" }]);

    /// <summary>The name entry's confirm step: change-name and Menu (the same finding, #1566).</summary>
    public static ScreenPrompts NameEntryConfirm { get; } = new("NameEntryConfirm", "on the name entry screen",
        [new("Change the name", GameActions.ChangeName), new("Confirm the name", GameActions.Menu)]);

    /// <summary>Every screen above, places before the menus within them.</summary>
    public static IReadOnlyList<ScreenPrompts> ChapterOne { get; } =
        [Field, Battle, Dialogue, Menu, MainMenu, Settings, TravelMap, NameEntryTyping, NameEntryConfirm];

    /// <summary>"W", "W and A", "W, A and S".</summary>
    internal static string Joined(IReadOnlyList<string> names) => names.Count switch
    {
        0 => KeyWords.Unassigned,
        1 => names[0],
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
    };
}
