using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Settings category list and names its pages (#559, parent #96): on opening the list, "Settings"
/// and the focused category, then each category's text from the game's message file and "n of 5"; on opening the System, Sound, Graphics or Display page, that page's
/// category text and the focused row, then on each move the row: its name when <see cref="SettingsPageRows"/> knows it,
/// then its value where <see cref="SettingsPageRows"/> knows its setting, then its position (#560, #96), or "OK, button"
/// on the button after the last row, and when the focused row's value changes, only the new value; on the Brightness
/// screen Graphics opens, its name and level while tested, then each new level once it has been still (#1087); on Key Configuration, its category text
/// on opening, then each grid cell's action where <see cref="KeyConfigTab"/> knows it, its column and row (#563), the
/// sub-tab's name when it changes, and "OK, button" on its OK button (#589); with <see cref="KeyBindings"/> on, each cell
/// as its action, its binding and its position, the device tab's name when it changes, and only a new binding (#564). Each
/// announcement cuts off the last. The text is looked up at run time (<see cref="MessageLibrary"/>), so nothing here is
/// game content. Safe to call from several threads.</summary>
/// <remarks>Labels, classes and which row opens which page on build 548ddc95:
/// docs/raw-sources/settings-category-labels-session1-2026-11-20.md. The page rows and values are
/// <see cref="SettingsRowSpeech"/>'s, Key Configuration's cells <see cref="KeyConfigSpeech"/>'s.</remarks>
[FeatureSetting<MenusFeature>(
    MenusFeature.Menus, MenusFeature.LearnedSettingValues, MenusFeature.SettingsValues, MenusFeature.KeyConfigBindings,
    MenusFeature.SettingsSubLists)]
public sealed class SettingsFocus : IScreenObserver
{
    /// <summary>Whether the rows pinned for #1087 (<see cref="SettingsPageRows.TestedIds"/>) say their value on focus
    /// (<see cref="MenusFeature.SettingsValues"/>); without it they say it only once learned, as before. Off unless set.
    /// </summary>
    public Func<bool> TestedRowIds { get; init; } = () => false;

    /// <summary>Whether a row with no pinned setting ID says a value by the ID learned at run time
    /// (<see cref="MenusFeature.LearnedSettingValues"/>, #770). On unless set.</summary>
    public Func<bool> LearnRowIds { get; init; } = () => true;

    /// <summary>Whether Key Configuration says each cell as "action, binding, n of total", the device tab on a switch
    /// and only a new binding on a rebind (<see cref="MenusFeature.KeyConfigBindings"/>, #589, #564), in place of the
    /// action with its column and row. Off unless set.</summary>
    public Func<bool> KeyBindings { get; init; } = () => false;

    /// <summary>A key's name for the player's layout by its virtual-key code, or null (<see cref="KeyBindingNames"/>).
    /// </summary>
    public Func<int, string?> KeyName { get; init; } = _ => null;

    /// <summary>The game's display mode at an index of its list (#2464, <see cref="Core.Menus.DisplayMode"/>), which
    /// Resolution says; null when unread, and then the index is said.</summary>
    public Func<int, DisplayMode?> DisplayMode { get; init; } = _ => null;

    /// <summary>The game's live bindings, for the key the first-launch brightness screen's hint names.</summary>
    public BoundKeys BoundKeys { get; init; } = BoundKeys.Defaults;

    // The category list, opened from the title or the field's quick menu, and from the main menu in play: one list.
    private static readonly Screen List = new("Settings", "?$ConfigTopChoicePc@VConfigTopChoicePcLayoutInit@ui@app@@@ope@ui@app");
    private static readonly Screen ListInPlay = new("Settings", "?$ConfigTopChoicePc@VConfigTopChoicePcLayout@ui@app@@@ope@ui@app");

    // The list's rows in cursor order, and the message labels that name them; a page is named by its row's label.
    private const int CategoryCount = 5;
    private const string CategoryLabel = "System_category_name_PC_0";

    // The list's name, said when it opens. The game draws no heading from its message files there, so the word is ours,
    // English only: the game's own word for the item that opens the list. Approved by the maintainer on 2026-11-20 (#559).
    private const string ListName = "Settings";

    // The button after a page's last row, which closes the page; the cursor is off the list there (ScreenEvent.OffList,
    // docs/raw-sources/settings-ok-and-rows-by-ear-2026-11-21.md). The word is ours, English only, as for ListName:
    // which message names it (System_Option_88 is a candidate) is [NEEDS VERIFICATION].
    internal const string OkButton = "OK, button";

    // Key Configuration, the list's fifth row, on the grid cursor (#563): docs/findings/settings-screens-inventory-static.md.
    private static readonly Screen KeyConfig = new("Key Configuration", SettingsPages.KeyConfigClass);
    private const int KeyConfigCategory = 4;

    // The Brightness screen Graphics row 0 opens, one row on the shared cursor (#1087,
    // docs/raw-sources/settings-values-sessions-2026-11-22-to-29.md).
    private static readonly Screen Brightness = new("Screen brightness", CursorScreens.BrightnessClass);

    // The first-launch brightness screen (TitleConfigBrightnessChoice, vtable 0x21d5968): it shares ConfigBrightnessChoice's
    // base, whose vf72 reads the level at +0x3e0 (docs/findings/settings-brightness-level-static.md), so it is read like
    // it; that its level and instruction match by ear is [NEEDS VERIFICATION].
    private static readonly Screen TitleBrightness = new("Screen brightness", CursorScreens.TitleBrightnessClass);

    // The Brightness screen's instruction, resolved as it opens (#561,
    // docs/raw-sources/settings-page-names-sessions-2026-11-24-to-30.md).
    private const string BrightnessInstruction = "System_Option_85";

    // The text-language and audio-device lists the System and Sound pages open (#561), named by their own update's
    // owner hooks, and the headings each resolves as it opens (docs/findings/settings-language-and-audio-lists-static.md).
    private static readonly Screen LanguageList = new("Text language", "UUIC_Common_CampLanguageSelect@ui@app");
    private static readonly Screen AudioList = new("Audio device", "UUIC_Common_CampAudioSelectPc@ui@app");
    private const string LanguageHeading = "System_Option_95";
    private const string AudioHeading = "System_message_PC_32";

    /// <summary>The category list (both its classes), the four pages, Key Configuration, the Brightness screen and the
    /// text-language and audio-device lists, for the menu-screens module.</summary>
    public static IReadOnlyList<Screen> Screens { get; } =
        [List, ListInPlay, .. SettingsPages.All.Select(page => page.Screen), KeyConfig, Brightness, TitleBrightness, LanguageList, AudioList];

    /// <summary>The text-language and audio-device lists, said by position alone while
    /// <see cref="SubLists"/> is off (spec #211's fallback).</summary>
    public static IReadOnlyList<Screen> SubListScreens { get; } = [LanguageList, AudioList];

    /// <summary>Whether the text-language and audio-device lists say their heading and each position, and the Brightness
    /// screen its instruction (<see cref="MenusFeature.SettingsSubLists"/>, #561). Off unless set.</summary>
    public Func<bool> SubLists { get; init; } = () => false;

    private readonly IAnnouncer announcer;
    private readonly SettingsText text;
    private readonly SettingsRowSpeech pageRows;
    private readonly KeyConfigSpeech keyConfig;

    // A changed value waits until it has been still for this long, then is said once: a held key repeats about 100 ms
    // apart and would otherwise say every step (#735, the maintainer's decision of 2026-11-22). Any other event drops it.
    private static readonly TimeSpan SettleWait = TimeSpan.FromMilliseconds(200);
    private readonly ITimer settle;

    /// <summary>Speaks the pages' rows and Key Configuration's actions known on game build 548ddc95
    /// (<see cref="SettingsPageRows.Steam18330018"/>, <see cref="KeyConfigTab.Steam18330018"/>), with
    /// <paramref name="clock"/>, the mod's (#1872), timing the wait for a changed value to be still (#735).</summary>
    public SettingsFocus(IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, TimeProvider clock)
        : this(messages, announcer, cleaner, SettingsPageRows.Steam18330018, KeyConfigTab.Steam18330018, clock)
    {
    }

    /// <summary>Speaks the pages' rows as <paramref name="rows"/> names them and Key Configuration's cells as
    /// <paramref name="tabs"/> names them, any other row or cell by its position, with <paramref name="clock"/> timing
    /// the wait for a changed value to be still (#735).</summary>
    public SettingsFocus(
        IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, IReadOnlyList<SettingsPageRows> rows,
        IReadOnlyList<KeyConfigTab> tabs, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(tabs);
        this.announcer = announcer;
        text = new SettingsText(messages, cleaner);
        pageRows = new SettingsRowSpeech(messages, cleaner, rows, () => TestedRowIds(), () => LearnRowIds())
        {
            DisplayMode = index => DisplayMode(index),
        };
        keyConfig = new KeyConfigSpeech(text, tabs, () => KeyBindings(), key => KeyName(key));
        settle = clock.CreateTimer(_ => SaySettled(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Speaks the focus when the list or a page is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change != ScreenChange.ValueChanged)
        {
            pageRows.DropHeld();
        }
        var said = change.Change == ScreenChange.Left || change.Index < 0 ? null : Said(change);
        if (change.Values is not null)
        {
            pageRows.Remember(change.Values);
        }
        if (said is not null)
        {
            announcer.Announce(new Announcement(said, Interrupt: true));
        }
    }

    private string? Said(ScreenEvent change)
    {
        if (change.Screen == List || change.Screen == ListInPlay)
        {
            if (change.Index >= CategoryCount)
            {
                return null;
            }
            var item = change.SayPositions
                ? SettingsText.Join(CategoryText(change.Index), $"{change.Index + 1} of {CategoryCount}")
                : CategoryText(change.Index) ?? $"{change.Index + 1}";
            return change.Change == ScreenChange.Entered ? $"{ListName}, {item}" : item;
        }
        if (change.Screen == Brightness || change.Screen == TitleBrightness)
        {
            // Its name and level while tested (#1087), then each new level once it settles; else its position, as an
            // unknown screen would (spec #211).
            if (change.Change == ScreenChange.ValueChanged)
            {
                if (TestedRowIds() && change.Shown is { } level)
                {
                    pageRows.HoldBrightness(level);
                    settle.Change(SettleWait, Timeout.InfiniteTimeSpan);
                }
                return null;
            }
            var focus = TestedRowIds() ? pageRows.Brightness(change.Shown) ?? change.Position() : change.Position();
            // Its instruction after the level, on opening only, while tested (#561).
            if (change.Change != ScreenChange.Entered || !SubLists())
            {
                return focus;
            }
            var said = text.Of(BrightnessInstruction) is { } instruction ? $"{focus.TrimEnd('.')}. {instruction}" : focus;
            // A new player meets the first-launch screen before anything else: say the default is fine and what finishes.
            return change.Screen == TitleBrightness ? $"{said.TrimEnd('.')}. {FinishHint()}" : said;
        }
        if (change.Screen == LanguageList || change.Screen == AudioList)
        {
            // Each item's name isn't read: their order and text are [NEEDS VERIFICATION], so the position alone.
            if (!SubLists() || change.Change == ScreenChange.ValueChanged)
            {
                return null;
            }
            var heading = text.Of(change.Screen == LanguageList ? LanguageHeading : AudioHeading);
            return change.Change == ScreenChange.Entered
                ? ListFocus.Headed(heading, change.Position())
                : change.Position();
        }
        if (change.Screen == KeyConfig)
        {
            var said = keyConfig.Said(change);
            return said is not null && change.Change == ScreenChange.Entered
                ? SettingsText.Join(CategoryText(KeyConfigCategory), said)
                : said;
        }
        if (SettingsPages.Of(change.Screen)?.Row is not { } page)
        {
            return null;
        }
        if (change.Change == ScreenChange.ValueChanged)
        {
            return change.OffList ? null : ChangedValue(page, change);
        }
        var row = change.OffList ? OkButton : pageRows.Row(page, change);
        return change.Change == ScreenChange.Entered ? SettingsText.Join(CategoryText(page), row) : row;
    }

    // Cancel finishes the settings brightness screen (B opens its yes/no, docs/raw-sources/settings-confirm-dialogs-session-2026-11-21.md);
    // that it finishes the first-launch one the same way is [NEEDS VERIFICATION]. Its key and pad button, as bound now.
    private string FinishHint()
    {
        var key = BoundKeys.Name(GameActions.Cancel);
        var pad = BoundKeys.PadName(GameActions.Cancel);
        string[] names = [.. new[] { key, pad }.Where(name => name.Length > 0 && name != KeyWords.Unassigned)];
        return names.Length == 0
            ? "The default is fine to keep."
            : $"Press {string.Join(" or ", names)} to finish, then answer Yes. The default is fine to keep.";
    }

    // Only the focused row's new value (#96's "on change"), said once it has been still (#735), so always null here; a
    // change to another setting's value, or none, leaves the row's.
    private string? ChangedValue(int page, ScreenEvent change)
    {
        if (pageRows.Hold(page, change))
        {
            settle.Change(SettleWait, Timeout.InfiniteTimeSpan);
        }
        return null;
    }

    private void SaySettled()
    {
        if (pageRows.TakeHeld() is { } value)
        {
            announcer.Announce(new Announcement(value, Interrupt: true));
        }
    }

    // The category's text, cleaned, or null when the message is missing or empty.
    private string? CategoryText(int index) => text.Of(CategoryLabel + (index + 1));
}
