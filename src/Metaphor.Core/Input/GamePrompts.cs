namespace Metaphor.Core.Input;

/// <summary>One of a screen's game keys (#1029): what it <see cref="Does"/> and the game actions whose bound keys do it;
/// a key that is no action, such as the name entry's Enter, is <see cref="Fixed"/> instead.</summary>
public sealed record GamePrompt(string Does, params GameAction[] Actions)
{
    /// <summary>A key said as written, not read from the bindings.</summary>
    public string? Fixed { get; init; }

    /// <summary>The pad's button said as written, where the player presses another one than the action holds; else the
    /// action's.</summary>
    public string? Pad { get; init; }

    /// <summary>Whether the game holds or repeats its keys (movement, cursor cycling), so a mod key never shares them
    /// by hold or tap (#1739); false for a key the game acts on as a tap. Each mark is the action's kind (moving, a
    /// cursor, a command), not a measurement: <c>[NEEDS VERIFICATION]</c> by ear per screen, as the prompts are.
    /// </summary>
    public bool Held { get; init; }

    /// <summary>Whether the pad's stick does it and no key is known to (#1029): said on the pad only, as the stick the
    /// action is bound to now (<see cref="BoundKeys.LiveStick"/>), and left out for the keyboard.</summary>
    public bool Stick { get; init; }

    /// <summary>"Move: W, A, S and D", with the keys bound now; null for a <see cref="Stick"/> prompt, which has no key.
    /// </summary>
    public string? Said(BoundKeys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return Stick ? null : $"{Does}: {Fixed ?? GamePrompts.Joined([.. Actions.Select(keys.Name)])}";
    }

    /// <summary>"Move: W, A, S and D" or "Choose: A", as the player of <paramref name="device"/> presses it, from the
    /// live bindings (#2065); null when none of its buttons can be told, so a line never names a default the player may
    /// have changed. A key that is no action is a keyboard key and is left out for the pad.</summary>
    public string? Said(BoundKeys keys, InputDevice? device)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (Stick)
        {
            return device == InputDevice.Controller && Actions.Length == 1 && keys.LiveStick(Actions[0]) is { } stick
                ? $"{Does}: {stick}" : null;
        }
        if (Fixed is not null)
        {
            return device == InputDevice.Keyboard ? $"{Does}: {Fixed}" : null;
        }
        if (Pad is not null && device == InputDevice.Controller)
        {
            return $"{Does}: {Pad}";
        }
        var names = Actions.Select(action => keys.LiveName(action, device)).OfType<string>().ToList();
        return names.Count == 0 ? null : $"{Does}: {GamePrompts.Joined(names)}";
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
        return $"Game keys {Where}. {string.Join(". ", Prompts.Select(prompt => prompt.Said(keys)).OfType<string>())}.";
    }

    /// <summary>As <see cref="Line(BoundKeys)"/>, for the player of <paramref name="device"/> (#2065), leaving out each
    /// prompt whose button can't be told; null when none can.</summary>
    public string? Line(BoundKeys keys, InputDevice? device)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var said = Prompts.Select(prompt => prompt.Said(keys, device)).OfType<string>().ToList();
        return said.Count == 0 ? null : $"Game keys {Where}. {string.Join(". ", said)}.";
    }
}

/// <summary>Chapter 1's screens' game keys (#1029). The game's prompt bar (<c>GuideLayout</c>) is located but not read
/// live (docs/findings/button-prompt-guide-bar-static.md); its per-set prompts are read from the game's guide tables
/// (docs/findings/prompt-bar-sets-from-guide-tables.md), where a screen's set is known by its prompts. The rest are
/// derived from the recorded defaults (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md) and Key
/// Configuration's rows. All are said through the player's bindings (<see cref="BoundKeys"/>). Game build 548ddc95…
/// (Steam build 18330018). Which set each screen shows, and which of its prompts are up at a time, is
/// [NEEDS VERIFICATION] by ear per screen, as each notes.</summary>
public static class GamePrompts
{
    private static readonly GamePrompt Choose = new("Choose", GameActions.Confirm);
    private static readonly GamePrompt Back = new("Back", GameActions.Cancel);

    /// <summary>The field, walking: the four movement actions, guide set 75's one slot without words, then its other
    /// prompts in table order. That the wordless action (67, E) talks or checks is [NEEDS VERIFICATION], as is which
    /// prompts show in chapter 1. Dungeons use set 76, whose talk, map and menu actions (70, 73, 71) share these
    /// defaults but not a rebinding of 67, 34 or 68.</summary>
    public static ScreenPrompts Field { get; } = new("Field", "in the field",
    [
        new("Move", GameActions.MoveW, GameActions.MoveA, GameActions.MoveS, GameActions.MoveD) { Held = true },
        new("Talk or check", GameActions.FieldAction),
        new("Map", GameActions.FieldMap), new("Menu", GameActions.FieldMenu), new("Save", GameActions.FieldSave),
        new("Log", GameActions.Log), new("Royal Virtues", GameActions.RoyalVirtues),
        new("Gallica", GameActions.Gallica), new("Travellers' Voices", GameActions.TravellersVoices),
        new("Fae Sight", GameActions.FaeSight), new("Requests", GameActions.Requests),
        new("Follower", GameActions.Follower), new("Memorandum", GameActions.FieldMemorandum),
        new("Blade-riding", GameActions.BladeRiding), new("Popularity Ranking", GameActions.PopularityRanking),
    ]);

    /// <summary>A battle: the command wheel's commands in its keyboard line's order (#1504), matched to Key
    /// Configuration's Battle rows in the raw source above. Guide set 45, the battle bar, holds the same actions,
    /// Formation as 89 and 90 and Target as 87 and 88 (the guide tables' finding). Formation and Target step a cursor,
    /// so they are <see cref="GamePrompt.Held"/> (#1739), and the commands are taken as acting on a press; that the
    /// game repeats the cursor while held and acts on the commands at the press is <c>[NEEDS VERIFICATION]</c> by ear.
    /// </summary>
    public static ScreenPrompts Battle { get; } = new("Battle", "in a battle",
    [
        new("Archetype", GameActions.Archetype), new("Melee", GameActions.Melee), new("Guard", GameActions.Guard),
        new("Synthesis", GameActions.Synthesis), new("Item", GameActions.Item), new("Pass", GameActions.Pass),
        new("Retry", GameActions.Retry), new("Analyse", GameActions.Analyse), new("Assist", GameActions.Assist),
        new("Status", GameActions.Status), new("Auto Battle", GameActions.AutoBattle),
        new("Tactics", GameActions.Tactics),
        new("Formation", GameActions.FormationUp, GameActions.FormationDown) { Held = true },
        new("Target", GameActions.TargetLeft, GameActions.TargetRight) { Held = true },
    ]);

    /// <summary>A dialogue line: Confirm advances it, as the game-over screen's line takes it (GameOverScreen.cs); Auto
    /// and Log are in both message-window guide sets (40 and 123), Skip only in set 40, which also has the scene
    /// speeds. Which set a line in chapter 1 shows is [NEEDS VERIFICATION].</summary>
    public static ScreenPrompts Dialogue { get; } = new("Dialogue", "in dialogue",
    [
        new("Next line", GameActions.Confirm), new("Auto", GameActions.Auto), new("Log", GameActions.Log),
        new("Skip the scene", GameActions.SkipScene),
    ]);

    /// <summary>Any other menu: Common's Confirm and Cancel/Back, which most guide sets start with. [NEEDS
    /// VERIFICATION] per menu.</summary>
    public static ScreenPrompts Menu { get; } = new("Menu", "in menus", [Choose, Back]);

    /// <summary>The main menu: guide set 2, which its class returns, holds Confirm, Back and "Archetype Tree" on action
    /// 10 (docs/findings/camp-screens-prompt-sets-static.md). That Back closes it is [NEEDS VERIFICATION].</summary>
    public static ScreenPrompts MainMenu { get; } = new("MainMenu", "on the main menu",
        [Choose, new("Close the menu", GameActions.Cancel), new("Archetype Tree", GameActions.ArchetypeTree)]);

    /// <summary>The game's settings pages: the Menu action, Tab, opened Restore Defaults by ear on 2026-12-04 (#1565,
    /// BoundKeys.cs), and guide set 21 labels action 6 Default beside Confirm and Back; the rest [NEEDS VERIFICATION].
    /// </summary>
    public static ScreenPrompts Settings { get; } =
        new("Settings", "in the settings", [Choose, Back, new("Restore defaults", GameActions.Menu)]);

    /// <summary>The level-up and Status point screens (#2101): guide set 31, the only one with "Allocate Points" (actions
    /// 2 and 3, the pad's D-pad right and left) and "Reset Stats", which is on Back's action
    /// (docs/findings/prompt-bar-sets-from-guide-tables.md). D-pad right put a point in on 2026-12-15 (the level-up
    /// finding); that D does, and that the other way takes one out, is [NEEDS VERIFICATION] by ear.</summary>
    public static ScreenPrompts Points { get; } = new("Points", "on the points screen",
    [
        new("Put a point in", GameActions.MoveD) { Pad = "D-pad right", Held = true },
        new("Take one out", GameActions.MoveA) { Pad = "D-pad left", Held = true },
        new("Reset stats", GameActions.Cancel), new("Confirm", GameActions.Confirm),
    ]);

    /// <summary>The Archetype Tree (#1029): guide set 82, the only one with "Study Archetype", "Channel Archetype" and
    /// "Skill Inheritance" (docs/findings/archetype-screens-prompt-sets-static.md). The game draws Study on an archetype
    /// not yet studied and Channel on a studied one, both on Confirm's action (the 2026-12-15 evening recordings, as the
    /// issue's triage read them); Details is action 11 and Skill Inheritance action 16, which the tree draws only in a
    /// late save. That Skill Inheritance and Details show in chapter 1 is [NEEDS VERIFICATION] by ear. Set 82's "Quick
    /// Study" (also action 16) was not seen in the recordings and is left out.</summary>
    public static ScreenPrompts ArchetypeTree { get; } = new("ArchetypeTree", "on the Archetype Tree",
    [
        new("Study Archetype, or Channel Archetype once studied", GameActions.Confirm), Back,
        new("Details", GameActions.Details), new("Skill Inheritance", GameActions.SkillInheritance),
    ]);

    /// <summary>The Archetype Tree's details page (#1029): guide set 142 is the only set with all three of the labels the
    /// page draws beside Back: "Archetype Explanation" on action 11, "Skill Description" (a <c>System_Academy_</c>
    /// label) on action 16 and "Rotate" on action 98, whose default is the right stick, said on the pad only
    /// (docs/findings/camp-screens-prompt-sets-static.md, docs/findings/archetype-screens-prompt-sets-static.md). That
    /// the page shows set 142 is [NEEDS VERIFICATION] by ear, as is which label action 16 has in each of the page's
    /// states: set 142 also has "Swap Skills" on it. Its Switch Character, Swap Skills, Cancel and Confirm rows were not
    /// drawn in the recordings, so they are left out. "Study", also drawn there, is in no guide set, so it is left out.
    /// </summary>
    public static ScreenPrompts ArchetypeDetails { get; } = new("ArchetypeDetails", "on the archetype details page",
    [
        new("Archetype Explanation", GameActions.Details), new("Skill Description", GameActions.ScreenAction),
        new("Rotate", GameActions.Rotate) { Stick = true }, Back,
    ]);

    /// <summary>The travel map. [NEEDS VERIFICATION]: its route and day prompts aren't matched to actions yet.</summary>
    public static ScreenPrompts TravelMap { get; } = new("TravelMap", "on the travel map",
        [new("Travel to the place", GameActions.Confirm), Back]);

    /// <summary>The name entry while typing: Enter ends it as a window character, no action
    /// (docs/findings/name-entry-enter-is-a-window-character.md).</summary>
    public static ScreenPrompts NameEntryTyping { get; } = new("NameEntryTyping", "on the name entry screen",
        [new("Finish typing the name") { Fixed = "Enter" }]);

    /// <summary>The name entry's confirm step: change-name and Menu (the same finding, #1566).</summary>
    public static ScreenPrompts NameEntryConfirm { get; } = new("NameEntryConfirm", "on the name entry screen",
        [new("Change the name", GameActions.Details), new("Confirm the name", GameActions.Menu)]);

    /// <summary>Every screen above, places before the menus within them, then the camp and shop screens
    /// (<see cref="CampPrompts"/>).</summary>
    public static IReadOnlyList<ScreenPrompts> ChapterOne { get; } =
    [
        Field, Battle, Dialogue, Menu, MainMenu, Settings, Points, ArchetypeTree, ArchetypeDetails, TravelMap,
        NameEntryTyping, NameEntryConfirm, .. CampPrompts.All,
    ];

    /// <summary>"W", "W and A", "W, A and S".</summary>
    internal static string Joined(IReadOnlyList<string> names) => names.Count switch
    {
        0 => KeyWords.Unassigned,
        1 => names[0],
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
    };
}
