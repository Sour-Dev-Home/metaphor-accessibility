using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>A screen's game keys and where they are said (#1029): in <see cref="Place"/>, or only while
/// <see cref="Here"/> says the player is on that screen.</summary>
public sealed record ScreenKeysEntry(KeyPlaces Place, ScreenPrompts Prompts, Func<bool>? Here = null);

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

    private static readonly HashSet<string> SettingsClasses =
        SettingsFocus.Screens.Select(screen => screen.ScreenClass).ToHashSet(StringComparer.Ordinal);

    /// <summary>Chapter 1's screens (#1029), screens of their own first. The name entry and the travel map are found
    /// at each press, as they register after the menus; <paramref name="currentClass"/> is the menu screen now. The
    /// name entry's confirm step reads as on screen only for a second after typing ends (NameEntrySpeech), so later
    /// presses there fall back to the place.</summary>
    public static IReadOnlyList<ScreenKeysEntry> ChapterOne(
        Func<NameEntrySpeech?> nameEntry, Func<TravelMapList?> travelMap, Func<string?> currentClass)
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
            new(KeyPlaces.Menu, GamePrompts.Settings, () => currentClass() is { } now && SettingsClasses.Contains(now)),
            new(KeyPlaces.Menu, GamePrompts.MainMenu, () => currentClass() == MainMenuFocus.Screen.ScreenClass),
            new(KeyPlaces.Dialogue, GamePrompts.Dialogue),
            new(KeyPlaces.Battle, GamePrompts.Battle),
            new(KeyPlaces.Menu, GamePrompts.Menu),
            new(KeyPlaces.Field, GamePrompts.Field),
        ];
    }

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
    public ScreenKeys(
        KeyHelp help, IReadOnlyList<ScreenKeysEntry> screens, BoundKeys bound, IAnnouncer speech, Func<int> key,
        Func<int>? hold = null, Func<int>? button = null)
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
        press = new ScopedKey(() => 0, key, () => true, Speak);
        // The chord works outside the mod's settings menu only: there B is the menu's own close button (#1787).
        padPress = new ScopedKey(
            () => held() is var h && last() is var b && h != 0 && b != 0 ? h | b : 0, () => 0,
            () => !help.Where().HasFlag(KeyPlaces.SettingsMenu), Speak, hide: last);
    }

    public int Pad(int pad, int buttons, bool made) => padPress.Pad(pad, buttons, made);

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => press.Keys(keys);

    /// <summary>The line for where the player is now: the game's keys, then the mod's.</summary>
    public string Line() => Line(withModKeys: true) ?? NoKeys;

    /// <summary>The game's keys for where the player is, without the mod's, or null when none are known; said as a
    /// screen opens, since the mod's keys are a first-time tip (#1999).</summary>
    public string? GameLine() => Line(withModKeys: false);

    private string? Line(bool withModKeys)
    {
        var where = help.Where();
        if (where.HasFlag(KeyPlaces.SettingsMenu))
        {
            return help.KeysIn(KeyPlaces.SettingsMenu);
        }
        var screen = screens.FirstOrDefault(entry => entry.Here?.Invoke() == true)
            ?? Order.Where(place => where.HasFlag(place))
                .Select(place => screens.FirstOrDefault(entry => entry.Here is null && entry.Place == place))
                .FirstOrDefault(entry => entry is not null);
        var place = screen?.Place ?? Order.FirstOrDefault(each => where.HasFlag(each));
        string?[] parts =
            [screen?.Prompts.Line(bound), withModKeys && place != KeyPlaces.None ? help.KeysIn(place) : null];
        var said = string.Join(" ", parts.OfType<string>());
        return said.Length == 0 ? null : said;
    }

    private void Speak() => speech.Announce(new Announcement(Line(), Interrupt: true) { Kind = SpeechKind.Key });
}
