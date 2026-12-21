using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>A screen's game keys and where they are said (#1029): in <see cref="Place"/>, or only while
/// <see cref="Here"/> says the player is on that screen. <see cref="TipHere"/> says it for the first-time tip as the
/// screen opens, where the last screen's state may still be read: it defaults to <see cref="Here"/>.</summary>
public sealed record ScreenKeysEntry(
    KeyPlaces Place, ScreenPrompts Prompts, Func<bool>? Here = null, Func<bool>? TipHere = null);

/// <summary>The screen keys key (#1029): F11 says the game's keys for the screen the player is on, with the player's
/// bindings (<see cref="GamePrompts"/>), then the mod's keys for that screen
/// (<see cref="KeyHelp.KeysIn(KeyPlaces)"/>). A screen
/// of its own (<see cref="ScreenKeysEntry.Here"/>) comes before its place; with none, the first place the player is in,
/// in the help's order. The mod's settings menu says only its own keys. The idea of one key saying the keys of the screen
/// the player is on, the game's then the mod's, comes from Unseen Desire 0.1.8, a Persona 5 Royal accessibility mod
/// (heavenay.com/unseenDesire, GPL-3.0 per its docs, source not published), from its release notes
/// (docs/raw-sources/unseen-desire-0.1.8-2026-11-25.md); the idea only, no code (CREDITS.md). While the feature is on,
/// its key never reaches the game. Safe to call from any of the game's threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.ScreenKeys)]
public sealed class ScreenKeys : IInputControls
{
    /// <summary>What it says where it knows no keys.</summary>
    public const string NoKeys = "No keys known here.";

    // Battle before Menu: the help reads a battle's own lists as a menu for a moment after they close (ShoulderTaps).
    private static readonly KeyPlaces[] Order =
        [KeyPlaces.Dialogue, KeyPlaces.Battle, KeyPlaces.Menu, KeyPlaces.Field];

    private const string LearnChoiceClass = "AcademiaClassDetailLearnChoice@ope@ui@app";

    private static readonly HashSet<string> SettingsClasses =
        SettingsFocus.Screens.Select(screen => screen.ScreenClass).ToHashSet(StringComparer.Ordinal);

    /// <summary>Chapter 1's screens (#1029), screens of their own first. The name entry and the travel map are found
    /// at each press, as they register after the menus; <paramref name="currentClass"/> is the menu screen now. The
    /// name entry's confirm step reads as on screen only for a second after typing ends (NameEntrySpeech), so later
    /// presses there fall back to the place. Nothing leaves the level-up points, so they count only while
    /// <paramref name="shown"/> says their cursor is still called. The Archetype Tree has no cursor to tell it, so it counts
    /// while <paramref name="onTree"/> says it takes input; its details page is told by its class while the tree does not.
    /// The camp and shop screens are told by their class, the shop's list by <paramref name="selling"/> as well.</summary>
    public static IReadOnlyList<ScreenKeysEntry> ChapterOne(
        Func<NameEntrySpeech?> nameEntry, Func<TravelMapList?> travelMap, Func<string?> currentClass,
        Func<string, bool>? shown = null, Func<bool>? onTree = null, Func<bool>? selling = null)
    {
        ArgumentNullException.ThrowIfNull(nameEntry);
        ArgumentNullException.ThrowIfNull(travelMap);
        ArgumentNullException.ThrowIfNull(currentClass);
        return
        [
            new(KeyPlaces.Menu, GamePrompts.NameEntryTyping, () => nameEntry()?.Typing() == true),
            new(KeyPlaces.Menu, GamePrompts.NameEntryConfirm,
                () => nameEntry() is { } entry && entry.OnScreen() && !entry.Typing()),
            new(KeyPlaces.Menu, GamePrompts.TravelMap, () => travelMap()?.IsUp == true),
            // The tree has no cursor, so the class stays the details page's after Back: the page counts only while the
            // tree takes no input (that it takes none behind the page is [NEEDS VERIFICATION] by ear). The tree's own overlays have cursors of their own and never get its keys. As the
            // tree is no screen that opens with a cursor, it has no first-time tip, and a page's tip can't wait on
            // the tree's last frame (#1029).
            new(KeyPlaces.Menu, GamePrompts.ArchetypeDetails,
                () => currentClass() == CursorScreens.AcademiaDetailsClass && onTree?.Invoke() != true,
                () => currentClass() == CursorScreens.AcademiaDetailsClass),
            new(KeyPlaces.Menu, GamePrompts.ArchetypeTree,
                () => onTree?.Invoke() == true && !IsTreeOverlay(currentClass()),
                () => false),
            new(KeyPlaces.Menu, GamePrompts.Settings, () => currentClass() is { } now && SettingsClasses.Contains(now)),
            new(KeyPlaces.Menu, GamePrompts.MainMenu, () => currentClass() == MainMenuFocus.Screen.ScreenClass),
            new(KeyPlaces.Menu, GamePrompts.Points,
                () => currentClass() is (LevelUpPoints.ScreenClass or LevelUpPoints.StatusScreenClass) and { } now
                    && shown?.Invoke(now) != false),
            new(KeyPlaces.Menu, CampPrompts.ShopSell,
                () => currentClass() == ShopRows.ScreenClass && selling?.Invoke() == true),
            new(KeyPlaces.Menu, CampPrompts.ShopBuy,
                () => currentClass() == ShopRows.ScreenClass && selling?.Invoke() != true),
            .. CampScreens.Select(pair => new ScreenKeysEntry(
                KeyPlaces.Menu, pair.Prompts, () => currentClass() == pair.ScreenClass)),
            new(KeyPlaces.Dialogue, GamePrompts.Dialogue),
            new(KeyPlaces.Battle, GamePrompts.Battle),
            new(KeyPlaces.Menu, GamePrompts.Menu),
            new(KeyPlaces.Field, GamePrompts.Field),
        ];
    }

    // Each camp screen by its choice class (docs/findings/guide-set-by-screen-class-static.md).
    private static readonly (string ScreenClass, ScreenPrompts Prompts)[] CampScreens =
    [
        (PartyFocus.Party.ScreenClass, CampPrompts.Party), (PartyFocus.Status.ScreenClass, CampPrompts.Status),
        (EquipmentFocus.Characters.ScreenClass, CampPrompts.EquipmentMembers),
        (EquipmentFocus.Slots.ScreenClass, CampPrompts.EquipmentSlots),
        (EquipArchetypeRows.ScreenClass, CampPrompts.EquipmentArchetypes),
        (ChoiceIdRows.ItemArchetypes.ScreenClass, CampPrompts.ItemArchetypes),
        (CalendarMonth.ScreenClass, CampPrompts.Calendar), (QuestFocus.Detail.ScreenClass, CampPrompts.QuestDetail),
        (ShopRows.QuantityClass, CampPrompts.ShopQuantity), (FollowerFocus.List.ScreenClass, CampPrompts.Followers),
    ];

    private static bool IsTreeOverlay(string? screenClass) =>
        screenClass is not null
        && (screenClass == LearnChoiceClass || screenClass == ArchetypeChangeFocus.Screen.ScreenClass);

    private readonly KeyHelp help;
    private readonly IReadOnlyList<ScreenKeysEntry> screens;
    private readonly BoundKeys bound;
    private readonly IAnnouncer speech;
    private readonly ScopedKey press;
    private readonly ScopedKey padPress;

    /// <param name="help">The help key, which tells where the player is and says the mod's keys there.</param>
    /// <param name="screens">Each screen's game keys, screens of their own and places alike.</param>
    /// <param name="bound">The game's bindings now.</param>
    /// <param name="speech">Where the line is said.</param>
    /// <param name="key">The key's binding, read on each read; 0 for none.</param>
    /// <param name="hold">The pad chord's held buttons, read on each read; 0 or omitted for no chord.</param>
    /// <param name="button">The chord's last button, hidden from the game while the chord is held (#1787).</param>
    /// <param name="second">The key's second binding (#2407), read on each read; 0 or omitted for none.</param>
    public ScreenKeys(
        KeyHelp help, IReadOnlyList<ScreenKeysEntry> screens, BoundKeys bound, IAnnouncer speech, Func<int> key,
        Func<int>? hold = null, Func<int>? button = null, Func<int>? second = null)
    {
        ArgumentNullException.ThrowIfNull(help);
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(bound);
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(key);
        this.help = help;
        this.screens = screens;
        this.bound = bound;
        this.speech = speech;
        var held = hold ?? (() => 0);
        var last = button ?? (() => 0);
        press = new ScopedKey(() => 0, key, () => true, Speak) { Second = second ?? (() => 0) };
        // The chord works outside the mod's settings menu only: there B is the menu's own close button (#1787).
        padPress = new ScopedKey(
            () => held() is var h && last() is var b && h != 0 && b != 0 ? h | b : 0, () => 0,
            () => !help.Where().HasFlag(KeyPlaces.SettingsMenu), Speak, hide: last);
    }

    public int Pad(int pad, int buttons, bool made) => padPress.Pad(pad, buttons, made);

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => press.Keys(keys);

    /// <summary>The line for where the player is now: the game's keys, then the mod's.</summary>
    public string Line() => Line(withModKeys: true) ?? NoKeys;

    /// <summary>The first-time tip for the screen the player is on (#2065, #1999): the game's keys, without the mod's, in
    /// the names of <paramref name="device"/>, with an id for that screen and device so each is said once; null when
    /// none are known or the device isn't.</summary>
    public (string Id, string Line)? GameTip(InputDevice? device)
    {
        if (device is null)
        {
            return null;
        }
        var where = help.Where();
        var kind = device == InputDevice.Keyboard ? "keys" : "pad";
        if (where.HasFlag(KeyPlaces.SettingsMenu))
        {
            return help.KeysIn(KeyPlaces.SettingsMenu) is { } own ? ("screen-keys:SettingsMenu", own) : null;
        }
        var screen = Current(where, forTip: true);
        return screen?.Prompts.Line(bound, device) is { } line ? ($"screen-keys:{screen.Prompts.Id}:{kind}", line) : null;
    }

    private ScreenKeysEntry? Current(KeyPlaces where, bool forTip = false) =>
        screens.FirstOrDefault(entry => (forTip ? entry.TipHere ?? entry.Here : entry.Here)?.Invoke() == true)
        ?? Order.Where(place => where.HasFlag(place))
            .Select(place => screens.FirstOrDefault(entry => entry.Here is null && entry.Place == place))
            .FirstOrDefault(entry => entry is not null);

    private string? Line(bool withModKeys)
    {
        var where = help.Where();
        if (where.HasFlag(KeyPlaces.SettingsMenu))
        {
            return help.KeysIn(KeyPlaces.SettingsMenu);
        }
        var screen = Current(where);
        var place = screen?.Place ?? Order.FirstOrDefault(each => where.HasFlag(each));
        string?[] parts =
            [screen?.Prompts.Line(bound), withModKeys && place != KeyPlaces.None ? help.KeysIn(place) : null];
        var said = string.Join(" ", parts.OfType<string>());
        return said.Length == 0 ? null : said;
    }

    private void Speak() => speech.Announce(new Announcement(Line(), Interrupt: true) { Kind = SpeechKind.Key });
}
