using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field project's keys, for the help key and the settings menu's key list (#868, #754). Every binding
/// <see cref="FieldBindings.From"/>, <see cref="StickBindings.From"/>, <see cref="CursorBindings.From"/> and
/// <see cref="SonarBindings.From"/> and <see cref="OverviewBindings.From"/> and <see cref="CollectableBindings.From"/> and <see cref="EnemyWeaknessBindings.From"/> and <see cref="ScanPulseBindings.From"/> read is here, with its default; a test fails when one isn't.</summary>
public static class FieldKeys
{
    private static readonly FieldBindings Defaults = FieldBindings.Default;

    private static readonly StickBindings Sticks = StickBindings.Default;

    private static readonly CursorBindings Cursor = CursorBindings.Default;

    private static readonly SonarBindings SonarKeys = SonarBindings.Default;

    private static readonly OverviewBindings Overview = OverviewBindings.Default;

    private static readonly CollectableBindings Collect = CollectableBindings.Default;

    private static readonly EnemyWeaknessBindings Weakness = EnemyWeaknessBindings.Default;

    private static readonly ScanPulseBindings Scan = ScanPulseBindings.Default;

    private static readonly BoundKey Hold = new("field", "holdButtons", Defaults.HoldButtons);

    private static readonly BoundKey CategoryHold = new("field", "categoryHoldButtons", Defaults.CategoryHoldButtons);

    /// <summary><c>keys.field.followQuestKey</c> (#2240): P, beside O, the key it changes; in no game default
    /// (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, build 548ddc95) and no other mod key in a menu.
    /// </summary>
    public static BoundKey FollowQuestKey { get; } = new("field", "followQuestKey", QuestFollowKey.DefaultKey);

    /// <summary><c>keys.field.followQuestButton</c> (#2240): X, with the field's hold buttons (LB) held.</summary>
    public static BoundKey FollowQuestButton { get; } = new("field", "followQuestButton", QuestFollowKey.DefaultButton);

    /// <summary>The field's hold buttons, LB by default, which the follow key's chord shares.</summary>
    public static BoundKey HoldButtons => Hold;

    /// <summary>Every key the project lists, each behind the feature whose keys it is: all in the field but the quest
    /// list's follow key (#2240).</summary>
    public static IReadOnlyList<KeyEntry> All { get; } = KeyEntry.WithSecondKeys(
    [
        new(KeyPlaces.Field, FieldFeature.Nearby, new(
            "Say the whole nearby list", new("field", "nearbyKey", Defaults.NearbyKey),
            new("field", "nearbyButton", Defaults.NearbyButton), Hold)),
        new(KeyPlaces.Field, FieldFeature.Nearby, new(
            "Next thing nearby", new("field", "nextKey", Defaults.NextKey),
            new("field", "nextButton", Defaults.NextButton), Hold)),
        new(KeyPlaces.Field, FieldFeature.Nearby, new(
            "Thing before", new("field", "previousKey", Defaults.PreviousKey),
            new("field", "previousButton", Defaults.PreviousButton), Hold)),
        new(KeyPlaces.Field, FieldFeature.NearbyCategories, new(
            "Next nearby category", new("field", "categoryNextKey", Defaults.CategoryNextKey),
            new("field", "categoryButton", Defaults.CategoryButton), CategoryHold)),
        new(KeyPlaces.Field, FieldFeature.NearbyCategories, new(
            "Category before", new("field", "categoryPreviousKey", Defaults.CategoryPreviousKey),
            new("field", "categoryPreviousButton", Defaults.CategoryPreviousButton), CategoryHold)),
        new(KeyPlaces.Field, FieldFeature.WhereAmI, new(
            "Where am I", new("field", "placeKey", Defaults.PlaceKey),
            new("field", "placeButton", Defaults.PlaceButton), Hold)),
        new(KeyPlaces.Field, FieldFeature.AreaDescription, new(
            "Describe the area", new("field", "areaKey", Defaults.AreaKey),
            new("field", "areaButton", Defaults.AreaButton), Hold)),
        new(KeyPlaces.Field, FieldFeature.AreaOverview, new(
            "Say an overview of the whole area", new("field", "overviewKey", Overview.Key),
            new("field", "overviewButtons", Overview.Buttons))),
        // #1037: the field's "tell me more" key, the area's description then its doors (FieldMoreKey).
        new(KeyPlaces.Field, FieldFeature.AreaDescription, new(
            "Tell me more: describe the area, then its doors and exits",
            new("field", "overviewDetailsKey", Overview.DetailsKey),
            new("field", "overviewDetailsButtons", Overview.DetailsButtons))
        {
            KeySecond = new("field", "overviewDetailsSecondKey", Overview.DetailsSecondKey),
        }),
        new(KeyPlaces.Field, FieldFeature.Collectables, new(
            "Guide me to the nearest unopened chest or item in the area",
            new("field", "collectablesGuideKey", Collect.GuideKey),
            new("field", "collectablesGuideButtons", Collect.GuideButtons))
        {
            KeySecond = new("field", "collectablesGuideSecondKey", Collect.GuideSecondKey),
        }),
        new(KeyPlaces.Field, FieldFeature.Collectables, new(
            "Say the chests and items left in the area", new("field", "collectablesListKey", Collect.ListKey),
            new("field", "collectablesListButtons", Collect.ListButtons))
        {
            KeySecond = new("field", "collectablesListSecondKey", Collect.ListSecondKey),
        }),
        new(KeyPlaces.Field, FieldFeature.EnemyWeaknesses, new(
            "Say the nearest enemy's level and weaknesses", new("field", "enemyWeaknessesKey", Weakness.Key),
            new("field", "enemyWeaknessesButtons", Weakness.Buttons))),
        new(KeyPlaces.Field, FieldFeature.Guidance, new(
            "Start or stop the guidance beep", new("field", "guideKey", Defaults.GuideKey),
            new("field", "guideButton", Defaults.GuideButton), Hold)),
        new(KeyPlaces.Field, FieldFeature.ObjectiveGuidance, new(
            "Guide me to the objective", new("field", "objectiveKey", Defaults.ObjectiveKey),
            new("field", "objectiveButton", Defaults.ObjectiveButton), Hold)),
        new(KeyPlaces.Menu, FieldFeature.FollowQuest, new(
            "On the quest list, follow the highlighted quest with the objective key, or go back to the story",
            FollowQuestKey, FollowQuestButton, Hold)),
        new(KeyPlaces.Field, SoundFeature.Sonar, new(
            "Hold to hear the sonar in held mode", new("field", "sonarKey", SonarKeys.SonarKey),
            new("field", "sonarButton", SonarKeys.SonarButton), Hold)),
        new(KeyPlaces.Field, SoundFeature.SonarToggle, new(
            "Turn the sonar on or off", new("field", "sonarToggleKey", SonarKeys.ToggleKey),
            new("field", "sonarToggleButton", SonarKeys.ToggleButton), Hold)),
        new(KeyPlaces.Field, SoundFeature.ScanPulse, new(
            "Send a scan pulse: what is around pings in turn, nearest first", new("field", "scanPulseKey", Scan.Key),
            new("field", "scanPulseButtons", Scan.Buttons))),
        new(KeyPlaces.Field, SoundFeature.SoundFiles, new(
            "Reload the navigation sound files", new("field", "reloadSoundsKey", SonarKeys.ReloadSoundsKey))
        {
            ForDevelopers = true,
        }),
        new(KeyPlaces.Field, WalkFeature.StickScan, new(
            "Say the nearest thing ahead, left, right and behind", new("field", "scanKey", Sticks.ScanKey),
            new("field", "scanButtons", Sticks.ScanButtons))),
        new(KeyPlaces.Field, WalkFeature.AutoWalk, new(
            "Start or stop auto-walk toward the guidance beep", new("field", "walkKey", Sticks.WalkKey),
            new("field", "walkButton", Sticks.WalkButton), Hold)),
        new(KeyPlaces.Field, WalkFeature.MapCursor, new(
            "Hold to move the map cursor with the arrows or the right stick",
            new("field", "cursorKey", Cursor.CursorKey))),
        new(KeyPlaces.Field, WalkFeature.MapCursor, new(
            "With the map cursor out, bookmark its spot", new("field", "bookmarkKey", Cursor.BookmarkKey),
            new("field", "bookmarkButton", Cursor.BookmarkButton), Hold)),
        new(KeyPlaces.Field, FieldFeature.Nearby, new(
            "Log the nearest thing for the names table", new("field", "identifyKey", Defaults.IdentifyKey))
        {
            Hidden = true,
        }),
        new(KeyPlaces.Field, FieldFeature.ObjectiveGuidance, new(
            "Log a waypoint for the objective here", new("field", "recordWaypointKey", Defaults.RecordKey))
        {
            Hidden = true,
        }),
    ]);
}
