using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Where the key list (#2074) is opened, each with an order of its own.</summary>
public enum KeyListContext
{
    /// <summary>Walking about, outside a dungeon.</summary>
    Field,

    /// <summary>Walking in a dungeon.</summary>
    Dungeon,

    /// <summary>In a battle.</summary>
    Battle,

    /// <summary>A dialogue line or choice is up.</summary>
    Dialogue,

    /// <summary>In the game's menus, on no screen below.</summary>
    Menus,

    /// <summary>On the travel map.</summary>
    TravelMap,

    /// <summary>On the Archetype Tree.</summary>
    ArchetypeTree,

    /// <summary>On the name entry screen.</summary>
    NameEntry,

    /// <summary>In the mod's settings menu.</summary>
    SettingsMenu,
}

/// <summary>The one home of the key list's order (#2074): for each place, its actions from the one a new player needs
/// most to the one they need least. An action is named by its first binding in the settings file, the keyboard's or, with
/// none, the pad's (<see cref="Id"/>), as the modules' lists (<see cref="KeyEntry"/>) hold every action and the
/// projects can't see each other's. An action missing here still comes, after the rest; a test fails for one.</summary>
public static class KeyListOrder
{
    // What works anywhere, last in every place. The help key closes the list too, so it is worth little in it.
    private static readonly string[] Anywhere =
    [
        "menus.screenKeysKey", "menus.screenKeysButton", "menus.settingsMenuKey", "dialogue.flagKey", "menus.helpKey",
        "report.markKey",
    ];

    // Where to go, what is near and how to get there; then where you are; then the finer tools.
    private static readonly string[] Field =
    [
        "field.objectiveKey", "field.nextKey", "field.guideKey", "field.walkKey", "field.placeKey", "field.previousKey",
        "field.nearbyKey", "field.categoryNextKey", "field.categoryPreviousKey", "field.scanKey", "field.areaKey",
        "field.overviewKey", "field.overviewDetailsKey", "field.collectablesGuideKey", "field.collectablesListKey",
        "field.enemyWeaknessesKey", "field.scanPulseKey", "field.sonarToggleKey", "field.sonarKey", "field.cursorKey",
        "field.bookmarkKey",
    ];

    // As the field, but what is around you and the walls come before the list of things, as enemies roam here.
    private static readonly string[] Dungeon =
    [
        "field.objectiveKey", "field.scanKey", "field.scanPulseKey", "field.sonarToggleKey", "field.sonarKey", "field.nextKey",
        "field.guideKey", "field.walkKey", "field.placeKey", "field.previousKey", "field.nearbyKey",
        "field.categoryNextKey", "field.categoryPreviousKey", "field.areaKey", "field.overviewKey",
        "field.overviewDetailsKey", "field.collectablesGuideKey", "field.collectablesListKey", "field.enemyWeaknessesKey",
        "field.cursorKey", "field.bookmarkKey",
    ];

    // What you can do, whom to do it to, how the party stands; then the details.
    private static readonly string[] Battle =
    [
        "battle.commandWheelKey", "battle.commandWheelHoldButton", "battle.enemyNextKey", "battle.enemyNextButton",
        "battle.hpMpKey", "battle.statusKey", "battle.enemyHpKey", "battle.enemyHpButton", "battle.enemyPreviousKey",
        "battle.enemyPreviousButton", "battle.partySlot1Key", "battle.partySlot2Key", "battle.partySlot3Key",
        "battle.partySlot4Key", "battle.partyDetailNextKey", "battle.partyDetailPreviousKey", "battle.enemyLookKey",
        "battle.detailsKey",
    ];

    // Hear it again, who says it, what is on screen; then the speech itself. The reader's switch comes after
    // them, with the menus' keys, as it silences the lines.
    private static readonly string[] Dialogue =
    [
        "dialogue.repeatKey", "dialogue.lineKey", "dialogue.speakerKey", "dialogue.detailsKey", "dialogue.stopKey",
    ];

    private static readonly string[] Menus = ["menus.detailsKey", "dialogue.readerKey"];

    private static readonly string[] MapKeys =
        ["menus.travelMapObjectiveKey", "menus.travelMapNextKey", "menus.travelMapPreviousKey"];

    private static readonly string[] SettingsMenu =
        ["Move", "Change the setting and save it", "menus.detailsKey", "Next or previous section", "Close the settings menu"];

    /// <summary>The actions of <paramref name="context"/>, the most useful first.</summary>
    public static IReadOnlyList<string> Of(KeyListContext context) => context switch
    {
        KeyListContext.Field => [.. Field, .. Anywhere],
        KeyListContext.Dungeon => [.. Dungeon, .. Anywhere],
        KeyListContext.Battle => [.. Battle, .. Menus, .. Anywhere],
        KeyListContext.Dialogue => [.. Dialogue, .. Menus, .. Anywhere],
        // The quest list's follow key (#2240) works on that menu only.
        KeyListContext.Menus => [.. Menus, "field.followQuestKey", .. Anywhere],
        KeyListContext.TravelMap => [.. MapKeys, .. Menus, .. Anywhere],
        KeyListContext.ArchetypeTree => [.. MapKeys, .. Menus, .. Anywhere],
        KeyListContext.NameEntry => ["menus.nameReadBackKey", .. Menus, .. Anywhere],
        KeyListContext.SettingsMenu => [.. SettingsMenu, .. Anywhere],
        _ => throw new ArgumentOutOfRangeException(nameof(context)),
    };

    /// <summary>The name <paramref name="key"/> goes by here: its first binding's place in the settings file, or what it
    /// does for a fixed key.</summary>
    public static string Id(ModKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return (key.Key ?? key.Button) is { } binding ? $"{binding.Group}.{binding.Name}" : key.Does;
    }
}
