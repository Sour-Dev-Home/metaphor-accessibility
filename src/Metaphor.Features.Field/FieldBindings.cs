using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Which keys and buttons the field controls (#181) use. Buttons are bits of the game's own 16-bit pad mask;
/// keys are Windows virtual-key codes.</summary>
/// <param name="NearbyKey">The key that speaks the whole nearby list.</param>
/// <param name="PlaceKey">The key that says where the player is.</param>
/// <param name="HoldButtons">The button held for the pad's field chords.</param>
/// <param name="NextButton">With <paramref name="HoldButtons"/>: the next thing on the list.</param>
/// <param name="PreviousButton">With <paramref name="HoldButtons"/>: the thing before.</param>
/// <param name="PlaceButton">With <paramref name="HoldButtons"/>: where the player is.</param>
/// <param name="GuideKey">The key that starts the beacon toward the list's current thing (#183), or stops it.</param>
/// <param name="GuideButton">With <paramref name="HoldButtons"/>: as <paramref name="GuideKey"/>.</param>
/// <param name="NextKey">As <paramref name="NextButton"/>, on the keyboard.</param>
/// <param name="PreviousKey">As <paramref name="PreviousButton"/>, on the keyboard.</param>
/// <param name="CategoryNextKey">The key that moves the list to the next category (#697).</param>
/// <param name="CategoryPreviousKey">The key that moves it to the category before.</param>
/// <param name="CategoryHoldButtons">The button held for the pad's category chord, or 0 for none.</param>
/// <param name="CategoryButton">With <paramref name="CategoryHoldButtons"/>: the next category, or 0 for none.</param>
/// <param name="IdentifyKey">In dev mode only, the key that logs the nearest thing's map, id, kind fields and position
/// (#687).</param>
/// <param name="ObjectiveKey">The key that starts the beacon toward the current objective (#652).</param>
/// <param name="ObjectiveButton">With <paramref name="HoldButtons"/>: as <paramref name="ObjectiveKey"/>, or 0 for none.
/// </param>
/// <param name="RecordKey">In dev mode only, the key that logs a waypoint entry for the current objective at the
/// player's position (#652, #1097).</param>
/// <param name="AreaKey">The key that says the map's hand-written description (#698).</param>
/// <param name="NearbyButton">With <paramref name="HoldButtons"/>: as <paramref name="NearbyKey"/>, or 0 for none.
/// </param>
/// <param name="AreaButton">With <paramref name="HoldButtons"/>: as <paramref name="AreaKey"/>, or 0 for none.</param>
/// <param name="CategoryPreviousButton">With <paramref name="CategoryHoldButtons"/>: as
/// <paramref name="CategoryPreviousKey"/>, or 0 for none.</param>
public sealed record FieldBindings(
    int NearbyKey, int PlaceKey, int HoldButtons, int NextButton, int PreviousButton, int PlaceButton, int GuideKey,
    int GuideButton, int NextKey, int PreviousKey, int CategoryNextKey = 0xDD, int CategoryPreviousKey = 0xDB,
    int CategoryHoldButtons = FieldBindings.RightShoulder, int CategoryButton = FieldBindings.DpadDown,
    int IdentifyKey = 0x49, int ObjectiveKey = 0x4F, int ObjectiveButton = FieldBindings.Menu, int RecordKey = 0x78,
    int AreaKey = 0x50, int NearbyButton = FieldBindings.LeftThumb, int AreaButton = FieldBindings.View,
    int CategoryPreviousButton = FieldBindings.DpadUp)
{
    /// <summary>The objective guide's key, or its pad chord, as the player of <paramref name="device"/> presses it
    /// (#2066): "O", or "LB with Menu"; null when it has none there or the device isn't known.</summary>
    public string? ObjectiveName(InputDevice? device) => device switch
    {
        InputDevice.Keyboard => BindingNames.SpokenKey(ObjectiveKey),
        InputDevice.Controller => BindingNames.SpokenChord(HoldButtons, ObjectiveButton),
        _ => null,
    };

    // The pad chords for the keys that had none (#1787: every action gets a pad binding), in the game's mask
    // (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95, Steam 18330018). Under LB the D-pad, X,
    // B, Y and R3 were the mod's; Menu, View and L3 were free, and A is left alone (SonarBindings: a slipped chord
    // should not confirm). LB with Menu guides to the objective, as on the travel map; LB with View describes the area;
    // LB with L3 says the nearby list. The categories take RB with the D-pad, the RB layer planned on #697 below, Down
    // for the next and Up for the one before. #2456 kept them when LB's Left and Right took the list's steps: Left and
    // Right step within the list, Up and Down change what it holds, and RB with Right is the dev-mode story jump
    // (StoryJumpControl). RB is the field's scan layer (StickScan) and held back in free roam (FieldShoulderHold), so
    // the map doesn't open; each chord's last button is hidden while held.
    private const int View = 0x0001;
    private const int LeftThumb = 0x0002;
    private const int Menu = 0x0008;
    private const int DpadUp = 0x0010;
    private const int DpadDown = 0x0040;
    private const int RightShoulder = 0x0800;

    // P (0x50) for the area description key (#698): no action the table in
    // docs/raw-sources/action-default-keys-by-log-2026-12-01c.md lists (game build 548ddc95, Steam 18330018) has P;
    // action 94 is missing from it, so that it isn't P is [NEEDS VERIFICATION]. And
    // among the mod's defaults only the dialogue's stop key, which never works in the field.
    // F9 (0x78) for the record key (#652, #1097): beside F8's mark key, free among the mod's keys, and within the
    // game's keyboard read, which lists F1 to F12 (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md). That the
    // game binds nothing to F9 is [NEEDS VERIFICATION], as for F8.
    // O (0x4F) for the objective key (#652): free among the mod's keys, and within the game's keyboard read of 8 to
    // 0xEF (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md); whether the game's keyboard map uses O is
    // [NEEDS VERIFICATION], as for J and K. The LB chord's four D-pad buttons are taken, so the pad's is LB with Menu
    // (#1787, above).
    // The category keys, the maintainer's decision of 2026-11-22 on #697: [ (VK_OEM_4, 0xDB) and ] (VK_OEM_6, 0xDD) on
    // a US layout, within the game's keyboard read of 8 to 0xEF (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).
    // The pad's chords are RB with D-pad Down and Up since #1787 (RB 0x0800, same source); #697 had planned RB + Y. I (0x49) for the dev-mode identify key:
    // whether the game's keyboard map uses I is [NEEDS VERIFICATION], as for J and K.
    /// <summary>N and L, and G for the beacon (#183): the maintainer's choices on #181 and PR #667 (2026-11-21). With LB,
    /// the D-pad's Left and Right step the list back and on, Up is where am I and Down the beacon: the maintainer's
    /// by-ear choice on #2456 (2026-12-21; they were Up, Down, Left and Right, see SupersededBindings). K and J step
    /// the list from the keyboard (by ear 2026-11-22 on PR #667: the keyboard had no step), proposed: J and K sit by L as
    /// the cycle keys of FF6ScreenReader's <c>J</c>/<c>L</c> (docs/raw-sources/field-navigation-accessibility-mods-2026-11-16.md),
    /// and keep off the number row. Whether the game's own keyboard map uses J or K is [NEEDS VERIFICATION]: no source
    /// for it is saved. The game's mask puts LB at <c>0x0400</c> and the D-pad's Up, Right, Down and Left at
    /// <c>0x0010</c>, <c>0x0020</c>, <c>0x0040</c> and <c>0x0080</c> on game build 548ddc95… (Steam build 18330018),
    /// and its keyboard read lists any held key from 8 to <c>0xEF</c>, N (<c>0x4E</c>), L (<c>0x4C</c>), G
    /// (<c>0x47</c>), K (<c>0x4B</c>) and J (<c>0x4A</c>) among them: docs/raw-sources/pad-and-keyboard-state-2026-11-16.md.
    /// </summary>
    public static FieldBindings Default { get; } =
        new(0x4E, 0x4C, 0x0400, 0x0020, 0x0080, 0x0010, 0x59, 0x0040, 0x4B, 0x4A);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names (#661), each missing or unusable one
    /// the default.</summary>
    public static FieldBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "nearbyKey", Default.NearbyKey),
            settings.Binding("field", "placeKey", Default.PlaceKey),
            settings.Binding("field", "holdButtons", Default.HoldButtons),
            settings.Binding("field", "nextButton", Default.NextButton),
            settings.Binding("field", "previousButton", Default.PreviousButton),
            settings.Binding("field", "placeButton", Default.PlaceButton),
            settings.Binding("field", "guideKey", Default.GuideKey),
            settings.Binding("field", "guideButton", Default.GuideButton),
            settings.Binding("field", "nextKey", Default.NextKey),
            settings.Binding("field", "previousKey", Default.PreviousKey),
            settings.Binding("field", "categoryNextKey", Default.CategoryNextKey),
            settings.Binding("field", "categoryPreviousKey", Default.CategoryPreviousKey),
            settings.Binding("field", "categoryHoldButtons", Default.CategoryHoldButtons),
            settings.Binding("field", "categoryButton", Default.CategoryButton),
            settings.Binding("field", "identifyKey", Default.IdentifyKey),
            settings.Binding("field", "objectiveKey", Default.ObjectiveKey),
            settings.Binding("field", "objectiveButton", Default.ObjectiveButton),
            settings.Binding("field", "recordWaypointKey", Default.RecordKey),
            settings.Binding("field", "areaKey", Default.AreaKey),
            settings.Binding("field", "nearbyButton", Default.NearbyButton),
            settings.Binding("field", "areaButton", Default.AreaButton),
            settings.Binding("field", "categoryPreviousButton", Default.CategoryPreviousButton));
    }
}
