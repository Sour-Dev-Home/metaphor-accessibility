using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Settings category list and names its pages (#559, parent #96): on opening the list, "Settings"
/// and the focused category, then each category's text from the game's message file and "n of 5"; on opening the System, Sound, Graphics or Display page, that page's
/// category text and the focused row, then on each move the row: its name when <see cref="SettingsPageRows"/> knows it,
/// then its value where <see cref="SettingsPageRows"/> knows its setting, then its position (#560, #96), or "OK, button"
/// on the button after the last row, and when the focused row's value changes, only the new value; on Key Configuration, its category text
/// on opening, then each grid cell's action where <see cref="KeyConfigTab"/> knows it, its column and row (#563), the
/// sub-tab's name when it changes, and "OK, button" on its OK button (#589); with <see cref="KeyBindings"/> on, each cell
/// as its action, its binding and its position, the device tab's name when it changes, and only a new binding (#564). Each
/// announcement cuts off the last. The text is looked up at run time (<see cref="MessageLibrary"/>), so nothing here is
/// game content. Safe to call from several threads.</summary>
/// <remarks>Labels, classes and which row opens which page on build 548ddc95:
/// docs/raw-sources/settings-category-labels-session1-2026-11-20.md.</remarks>
[FeatureSetting<MenusFeature>(
    MenusFeature.Menus, MenusFeature.LearnedSettingValues, MenusFeature.SettingsValues, MenusFeature.KeyConfigBindings)]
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

    // The category list, opened from the title or the field's quick menu, and from the main menu in play: one list.
    private static readonly Screen List = new("Settings", "?$ConfigTopChoicePc@VConfigTopChoicePcLayoutInit@ui@app@@@ope@ui@app");
    private static readonly Screen ListInPlay = new("Settings", "?$ConfigTopChoicePc@VConfigTopChoicePcLayout@ui@app@@@ope@ui@app");

    // The pages the list's first four rows open, in row order.
    private static readonly Screen[] Pages =
    [
        new("System settings", SettingsPages.Classes[0]),
        new("Sound settings", SettingsPages.Classes[1]),
        new("Graphics settings", SettingsPages.Classes[2]),
        new("Display settings", SettingsPages.Classes[3]),
    ];

    // The list's rows in cursor order, and the message labels that name them; a page is named by its row's label.
    private const int CategoryCount = 5;
    private const string CategoryLabel = "System_category_name_PC_0";

    // The list's name, said when it opens. The game draws no heading from its message files there, so the word is ours,
    // English only: the game's own word for the item that opens the list. Approved by the maintainer on 2026-11-20 (#559).
    private const string ListName = "Settings";

    // The button after a page's last row, which closes the page; the cursor is off the list there (ScreenEvent.OffList,
    // docs/raw-sources/settings-ok-and-rows-by-ear-2026-11-21.md). The word is ours, English only, as for ListName:
    // which message names it (System_Option_88 is a candidate) is [NEEDS VERIFICATION].
    private const string OkButton = "OK, button";

    // Key Configuration, the list's fifth row, on the grid cursor (#563): docs/findings/settings-screens-inventory-static.md.
    private static readonly Screen KeyConfig = new("Key Configuration", SettingsPages.KeyConfigClass);
    private const int KeyConfigCategory = 4;

    /// <summary>The category list (both its classes), the four pages and Key Configuration, for the menu-screens
    /// module.</summary>
    public static IReadOnlyList<Screen> Screens { get; } = [List, ListInPlay, .. Pages, KeyConfig];

    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly IReadOnlyList<SettingsPageRows> rows;
    private readonly IReadOnlyList<KeyConfigTab> tabs;

    // Key Configuration's count at its last change, so a sub-tab is said when it changes (#589).
    private readonly Lock gate = new();
    private int? keyConfigCount;
    private KeyConfigCell? keyConfigCell;
    private (int Index, int? Count, bool OffList)? lastKeyFocus;

    // The focused row's value as last said, so a change says only a new value (#96).
    private int? lastValue;

    // The page's values at the last event, and the IDs learned for rows with none pinned, by (page, count, row) (#770).
    private SettingValues? previousValues;
    private readonly Dictionary<(int Page, int Total, int Index), int> learned = [];

    // A changed value waits until it has been still for this long, then is said once: a held key repeats about 100 ms
    // apart and would otherwise say every step (#735, the maintainer's decision of 2026-11-22). Any other event drops it.
    private static readonly TimeSpan SettleWait = TimeSpan.FromMilliseconds(200);
    private readonly ITimer settle;
    private string? pendingValue;

    /// <summary>Speaks the pages' rows and Key Configuration's actions known on game build 548ddc95
    /// (<see cref="SettingsPageRows.Steam18330018"/>, <see cref="KeyConfigTab.Steam18330018"/>).</summary>
    public SettingsFocus(IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner)
        : this(messages, announcer, cleaner, SettingsPageRows.Steam18330018)
    {
    }

    /// <summary>Speaks the pages' rows as <paramref name="rows"/> names them; any other row by its position.</summary>
    public SettingsFocus(
        IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, IReadOnlyList<SettingsPageRows> rows)
        : this(messages, announcer, cleaner, rows, KeyConfigTab.Steam18330018)
    {
    }

    /// <summary>Speaks the pages' rows as <paramref name="rows"/> names them and Key Configuration's cells as
    /// <paramref name="tabs"/> names them; any other row or cell by its position.</summary>
    public SettingsFocus(
        IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, IReadOnlyList<SettingsPageRows> rows,
        IReadOnlyList<KeyConfigTab> tabs)
        : this(messages, announcer, cleaner, rows, tabs, TimeProvider.System)
    {
    }

    /// <summary>As above, with <paramref name="clock"/> timing the wait for a changed value to be still (#735).</summary>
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
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.rows = rows;
        this.tabs = tabs;
        settle = clock.CreateTimer(_ => SaySettled(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Speaks the focus when the list or a page is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change != ScreenChange.ValueChanged)
        {
            lock (gate)
            {
                pendingValue = null;
            }
        }
        var text = change.Change == ScreenChange.Left || change.Index < 0 ? null : Said(change);
        if (change.Values is not null)
        {
            lock (gate)
            {
                previousValues = change.Values;
            }
        }
        if (text is not null)
        {
            announcer.Announce(new Announcement(text, Interrupt: true));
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
                ? Join(CategoryText(change.Index), $"{change.Index + 1} of {CategoryCount}")
                : CategoryText(change.Index) ?? $"{change.Index + 1}";
            return change.Change == ScreenChange.Entered ? $"{ListName}, {item}" : item;
        }
        if (change.Screen == KeyConfig)
        {
            var said = KeyBindings() ? KeyConfigBindings(change)
                : change.Change == ScreenChange.ValueChanged || OnlyTheCellsTabMoved(change) ? null
                : KeyConfigFocus(change);
            return said is not null && change.Change == ScreenChange.Entered
                ? Join(CategoryText(KeyConfigCategory), said)
                : said;
        }
        var page = Array.IndexOf(Pages, change.Screen);
        if (page < 0)
        {
            return null;
        }
        if (change.Change == ScreenChange.ValueChanged)
        {
            return change.OffList ? null : ChangedValue(page, change);
        }
        var row = change.OffList ? OkButton : Row(page, change);
        return change.Change == ScreenChange.Entered ? Join(CategoryText(page), row) : row;
    }

    // Key Configuration's focus (#589): "OK, button" on its OK button, else the cell's action when its sub-tab is known
    // and the cell's position; the sub-tab's name first on opening and when the grid's count changes, as it does with
    // the sub-tab. The sub-tab is told by the count (KeyConfigTab), so only on the grid, not Field or Dungeon.
    private string KeyConfigFocus(ScreenEvent change)
    {
        bool tabChanged;
        lock (gate)
        {
            tabChanged = change.Change == ScreenChange.Entered || change.Count != keyConfigCount;
            keyConfigCount = change.Count;
        }
        if (change.OffList)
        {
            return OkButton;
        }
        var tab = change.Grid is null ? null : KeyConfigTab.Of(tabs, change.Count);
        var cell = Join(Text(tab?.ActionLabel(change.Index)), Cell(change));
        return tabChanged ? Join(Text(tab?.NameLabel), cell) : cell;
    }

    // With KeyBindings off, a focus move with the same index, count and button as the last Key Configuration event: only
    // the cell's device tab or sub-tab changed (MenuScreens, #589), which this speech didn't hear before; kept silent.
    private bool OnlyTheCellsTabMoved(ScreenEvent change)
    {
        lock (gate)
        {
            var same = change.Change == ScreenChange.FocusMoved && lastKeyFocus == (change.Index, change.Count, change.OffList);
            lastKeyFocus = (change.Index, change.Count, change.OffList);
            return same;
        }
    }

    // Key Configuration with its bindings (#589, #564), after #96's decisions: a cell as "<action>, <binding>, n of
    // total"; the device tab's name first on opening and when it changes, then the sub-tab's as KeyConfigFocus says it;
    // and on a rebind (a value change) only the new binding. Each part is left out when it isn't known.
    private string? KeyConfigBindings(ScreenEvent change)
    {
        var cell = change.KeyCell;
        bool tabChanged;
        bool deviceChanged;
        lock (gate)
        {
            var entered = change.Change == ScreenChange.Entered;
            tabChanged = entered || change.Count != keyConfigCount
                || (cell is not null && keyConfigCell is { } before && cell.SubTab != before.SubTab);
            deviceChanged = entered || (cell is not null && keyConfigCell is { } last && cell.Device != last.Device);
            keyConfigCount = change.Count;
            keyConfigCell = cell ?? keyConfigCell;
        }
        var binding = cell is null ? null : KeyBindingNames.Of(cell.Device, cell.Binding, KeyName);
        if (change.Change == ScreenChange.ValueChanged)
        {
            return change.OffList ? null : binding;
        }
        var device = deviceChanged && cell is not null ? Text(KeyConfigTab.DeviceLabel(cell.Device)) : null;
        if (change.OffList)
        {
            return Join(device, OkButton);
        }
        var tab = change.Grid is null ? null : KeyConfigTab.Of(tabs, cell, change.Count);
        var said = change.Positioned(Text(tab?.ActionLabel(change.Index)), binding);
        return Join(device, Join(tabChanged ? Text(tab?.NameLabel) : null, said));
    }

    // "<name>, <value>, n of total" (#96), each part left out when it isn't known.
    private string Row(int page, ScreenEvent change)
    {
        var pageRows = PageRows(page, change.Total);
        lock (gate)
        {
            lastValue = Value(pageRows, change);
        }
        return change.Positioned(RowText(pageRows, change.Index), ValueText(pageRows, change.Index, lastValue));
    }

    // Only the focused row's new value (#96's "on change"), said once it has been still (#735), so always null here; a
    // change to another setting's value, or none, leaves the row's.
    private string? ChangedValue(int page, ScreenEvent change)
    {
        SettingValues? before;
        lock (gate)
        {
            before = previousValues;
        }
        var pageRows = PageRows(page, change.Total);
        Learn(pageRows, change, before);
        var value = Value(pageRows, change);
        lock (gate)
        {
            if (value is null || value == lastValue)
            {
                return null;
            }
            lastValue = value;
            pendingValue = ValueText(PageRows(page, change.Total), change.Index, value);
        }
        settle.Change(SettleWait, Timeout.InfiniteTimeSpan);
        return null;
    }

    private void SaySettled()
    {
        string? value;
        lock (gate)
        {
            value = pendingValue;
            pendingValue = null;
        }
        if (value is not null)
        {
            announcer.Announce(new Announcement(value, Interrupt: true));
        }
    }

    // The page's rows at this count, or null when they aren't known.
    private SettingsPageRows? PageRows(int page, int? total) =>
        total is { } count ? rows.FirstOrDefault(known => known.Page == page && known.Total == count) : null;

    // The value as said (#734): the row's choice name where the page names the row's choices, else the number; null when
    // there is no value. A name is the game's message text, or the table's fixed text, and the number when neither is
    // found (docs/findings/settings-value-names.md).
    private string? ValueText(SettingsPageRows? pageRows, int index, int? value)
    {
        if (value is not { } number)
        {
            return null;
        }
        if (pageRows?.Choice(index, number) is { } choice)
        {
            if (choice.Label is { } label && messages.Find(label) is { } message
                && cleaner.Clean(message.Text) is { Length: > 0 } text)
            {
                return text;
            }
            if (choice.Text is { Length: > 0 } fixedText)
            {
                return fixedText;
            }
        }
        return number.ToString(CultureInfo.InvariantCulture);
    }

    // The focused row's value as a number, or null when its setting ID or the page's values aren't known.
    private int? Value(SettingsPageRows? pageRows, ScreenEvent change) =>
        RowId(pageRows, change.Index) is { } id ? change.Values?.Value(id) : null;

    // The row's setting ID: the table's where pinned, else the one learned this session (#770).
    private int? RowId(SettingsPageRows? pageRows, int index)
    {
        if (pageRows is null)
        {
            return null;
        }
        if (pageRows.ValueId(index, TestedRowIds()) is { } pinned)
        {
            return pinned;
        }
        if (!LearnRowIds() || !pageRows.LearnsRowIds)
        {
            return null;
        }
        lock (gate)
        {
            return learned.TryGetValue((pageRows.Page, pageRows.Total, index), out var id) ? id : null;
        }
    }

    // A row with no pinned ID learns it from the one setting, not pinned to another row, whose value moved with this
    // change, the way the IDs were pinned (docs/raw-sources/settings-values-sessions-2026-11-21.md). Two or none
    // moving teach nothing, so the row stays silent.
    private void Learn(SettingsPageRows? pageRows, ScreenEvent change, SettingValues? before)
    {
        if (pageRows is null || before is null || change.Values is null || !LearnRowIds() || !pageRows.LearnsRowIds
            || RowId(pageRows, change.Index) is not null)
        {
            return;
        }
        var tested = TestedRowIds();
        var moved = before.ChangedIds(change.Values).Where(id => !pageRows.Pins(id, tested)).ToList();
        if (moved.Count == 1)
        {
            lock (gate)
            {
                learned[(pageRows.Page, pageRows.Total, change.Index)] = moved[0];
            }
        }
    }

    // The row's name, cleaned, or null when the page's rows aren't known, the row's label isn't, or its message is
    // missing or empty.
    private string? RowText(SettingsPageRows? pageRows, int index) =>
        pageRows?.NameLabel(index) is { } label && messages.Find(label) is { } message
            && cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;

    // A Key Configuration cell by its column and its row from the top of the list, with the rows' total when the
    // grid's count is known and it is on the first page (how a later page's cells number against the count isn't
    // known). The words are ours, English only, approved by the maintainer on 2026-11-21 until the game's own column
    // headings are pinned; each cell is one action, two to a row
    // (docs/raw-sources/key-config-actions-session-2026-11-21.md). Without the grid's fields, its position as any
    // page's row.
    private static string Cell(ScreenEvent change)
    {
        if (change.Grid is not { } grid)
        {
            return change.Position();
        }
        var row = $"row {grid.Row + 1}";
        if (change.SayPositions && grid.Page == 0 && change.Total is { } cells)
        {
            row += $" of {(cells + grid.Columns - 1) / grid.Columns}";
        }
        return $"column {grid.Column + 1}, {row}";
    }

    private static string Join(string? name, string position) => name is null ? position : $"{name}, {position}";

    // The message's text, cleaned, or null when the label is null or its message is missing or empty.
    private string? Text(string? label) =>
        label is not null && messages.Find(label) is { } message && cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;

    // The category's text, cleaned, or null when the message is missing or empty.
    private string? CategoryText(int index) =>
        messages.Find(CategoryLabel + (index + 1)) is { } message && cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;
}
