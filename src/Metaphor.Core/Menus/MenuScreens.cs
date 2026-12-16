using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Menus;

/// <summary>A screen the mod knows (spec #211): its name, and the screen class that identifies it, as the game's
/// run-time type information names it (such as <c>TitleChoice@ope@ui@app</c>). Each screen's feature declares its
/// own. <paramref name="OutsideMenus"/> marks a screen the game also shows while its menus read closed, such as a
/// yes/no dialog in a conversation or New Game's difficulty list (#540): it is told then too, and each new manager
/// enters it afresh, since nothing leaves it there.</summary>
public sealed record Screen(string Name, string ScreenClass, bool OutsideMenus = false);

/// <summary>What happened to a screen.</summary>
public enum ScreenChange
{
    /// <summary>Its cursor settled after another screen's: <see cref="ScreenEvent.Index"/> is the focus.</summary>
    Entered,

    /// <summary>Another screen's cursor settled: <see cref="ScreenEvent.Index"/> is this screen's last focus.</summary>
    Left,

    /// <summary>Its cursor settled on another item: <see cref="ScreenEvent.Index"/> is the new focus.</summary>
    FocusMoved,

    /// <summary>A settings page's values changed with its focus where it was (#96): <see cref="ScreenEvent.Values"/> are
    /// the new ones.</summary>
    ValueChanged,
}

/// <summary>One change to a screen: which (<paramref name="Screen"/>, null for one the mod doesn't know), its screen
/// class, the focus's position from 0, and the list's item count the game keeps (<see cref="CursorInput.Count"/>), null
/// when unreadable. <paramref name="Mode"/> is which list a choice that serves more than one shows
/// (<see cref="CursorInput.Mode"/>), null when it has none or it is unreadable. <paramref name="OffList"/> is whether
/// the focus is off the list's items (<see cref="CursorInput.OffList"/>), as on a settings page's OK button, where
/// <paramref name="Index"/> reads 0. <paramref name="Grid"/> is the focus's cell on a grid cursor
/// (<see cref="CursorInput.Grid"/>, #563), null on any other. <paramref name="Values"/> is a settings page's values
/// (<see cref="CursorInput.Values"/>, #96), null on any other screen. <paramref name="SayPositions"/> is whether
/// the "of total" is spoken after an item (#664); on unless the player turned it off. <paramref name="RowId"/> is the
/// game's own number for the focused row (<see cref="CursorInput.RowId"/>, #806), null on a list that keeps none.
/// <paramref name="KeyCell"/> is Key Configuration's focused cell (<see cref="CursorInput.KeyCell"/>, #589), null on any
/// other screen or when unreadable. <paramref name="LevelUp"/> is the level-up point screen's fields
/// (<see cref="CursorInput.LevelUp"/>, #624), null on any other screen. <paramref name="RowItemId"/> is battle's item
/// list's focused item ID (<see cref="CursorInput.RowItemId"/>, #1272), null elsewhere. <paramref name="ShopRow"/> is
/// a shop list's focused row (<see cref="CursorInput.ShopRow"/>, #197), null elsewhere. <paramref name="Month"/> is the
/// month the Calendar shows (<see cref="CursorInput.Month"/>, #193), null elsewhere; its change alone is a focus move.
/// <paramref name="TabMask"/> is the Memorandum list's shown tabs (<see cref="CursorInput.TabMask"/>, #1726), null
/// elsewhere; its change alone is no focus move. <paramref name="Shown"/> is the value the screen shows of its own
/// (<see cref="CursorInput.Shown"/>, #1087), null elsewhere; its change alone is a value change.
/// </summary>
public sealed record ScreenEvent(
    ScreenChange Change, Screen? Screen, string ScreenClass, int Index, int? Count = null, int? Mode = null,
    bool OffList = false, GridCursor? Grid = null, SettingValues? Values = null, bool SayPositions = true,
    int? RowId = null, KeyConfigCell? KeyCell = null, LevelUpPoints? LevelUp = null, int? RowItemId = null,
    ShopRow? ShopRow = null, int? Month = null, int? TabMask = null, int? Shown = null)
{
    /// <summary>The focus's position as a screen says it: "n of total", or "n" when the game's count can't be read or
    /// <see cref="SayPositions"/> is off (#664: the "of total" is left out).</summary>
    public string Position() => SayPositions && Total is { } total ? $"{Index + 1} of {total}" : $"{Index + 1}";

    /// <summary>The <paramref name="names"/> that are known, then the position: "Tonic, 3 of 37". With
    /// <see cref="SayPositions"/> off the names alone (#664); with none known, the position alone, never silence.
    /// </summary>
    public string Positioned(params string?[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var said = names.OfType<string>().ToList();
        if (said.Count == 0 || SayPositions)
        {
            said.Add(Position());
        }
        return SpeechJoin.Parts(said);
    }

    /// <summary>The longest list taken as a count (#289). The longest seen in session 6 had 145 items
    /// (docs/raw-sources/list-count-session6-2026-11-17.md); a larger value is a screen whose field isn't the count, as
    /// far as we know (<c>[NEEDS VERIFICATION]</c>: whether any list is longer).</summary>
    public const int LongestList = 999;

    /// <summary>The list's total when it is known, holds the focus and is no longer than <see cref="LongestList"/>,
    /// else null.</summary>
    public int? Total => Count is { } count && Index >= 0 && Index < count && count <= LongestList ? count : null;
}

/// <summary>Told of each screen entered, left, and focus moved.</summary>
public interface IScreenObserver
{
    void Observe(ScreenEvent change);
}

/// <summary>A screen's feature that answers the details key (#214).</summary>
public interface IScreenDetails
{
    /// <summary>The rest of the focused item's panel when <paramref name="focus"/> is on this feature's screen, or null
    /// when the screen isn't its own.</summary>
    string? Details(ScreenEvent focus);
}

/// <summary>Turns menu cursor inputs into screen entered, screen left and focus moved (spec #211). The screen is the
/// input's screen class, never its manager: managers are made per visit and one cursor class serves nearly every list
/// (docs/raw-sources/screen-class-session-2026-11-17.md). Only inputs where the cursor settled count (a move can be put
/// back, <see cref="CursorInput.IsMove"/>); an input without a screen class is skipped. Observers hear each change in
/// the order they were added, and one that throws never stops the rest. Add observers before the hooks go live. It also
/// knows whether the game has its menus open (#268), from the reads the input hooks hand it: only while they are open
/// does a cursor count, except on a screen shown outside the menus (<see cref="Screen.OutsideMenus"/>, #540), and when
/// they close, the current screen is left. A screen's mode (<see cref="CursorInput.Mode"/>)
/// changing on the same item is a focus move, so a choice's other list is heard even where the index stays; so is the
/// focus moving on or off the list's items (<see cref="CursorInput.OffList"/>), as from a settings page's OK button to
/// its first row, both at index 0 (#560); and on a grid cursor, its count changing on the same cell, as when Key
/// Configuration's sub-tab changes (#589); and the focused row's own number (<see cref="CursorInput.RowId"/>)
/// changing on the same item, as when the tutorial list's tab changes (#806). A settings page's values (<see cref="CursorInput.Values"/>) changing with
/// nothing else is a value change (#96); values that stop being read keep the last ones read. Key Configuration's cell
/// (<see cref="CursorInput.KeyCell"/>) on another device tab or sub-tab is a focus move, and its binding changing with
/// nothing else a value change (#589, #564); a cell that stops being read keeps the last one read. The level-up point
/// screen's fields (<see cref="CursorInput.LevelUp"/>) changing with nothing else are a value change too (#624), kept as
/// values are when they stop being read, and so is the screen's shown value (<see cref="CursorInput.Shown"/>, #1087).
/// A screen outside the
/// menus told its manager's same input twice running (so shown again after going quiet) is entered afresh.
/// </summary>
public sealed class MenuScreens : ICursorObserver
{
    private readonly Dictionary<string, Screen> known;
    private readonly Lock gate = new();
    private IScreenObserver[] observers = [];
    private string? currentClass;
    private long currentManager;
    private CursorInput? currentManagerLast;
    private int currentIndex;
    private int? currentCount;
    private int? currentMode;
    private bool currentOffList;
    private GridCursor? currentGrid;
    private int? currentRowId;
    private int? currentRowItemId;
    private ShopRow? currentShopRow;
    private int? currentMonth;
    private int? currentTabMask;
    private int? currentShown;
    private SettingValues? currentValues;
    private KeyConfigCell? currentKeyCell;
    private LevelUpPoints? currentLevelUp;
    private bool menusOpen;
    private bool interlude;

    private readonly Func<bool, bool> sayPositions;

    /// <summary>A module that tags each screen whose class is one of <paramref name="knownScreens"/>' with it.
    /// <paramref name="sayPositions"/> says whether each event speaks "of total" (#664), asked at each event with
    /// whether it is a screen's first focus (<see cref="ScreenChange.Entered"/>); null is always.</summary>
    public MenuScreens(IEnumerable<Screen> knownScreens, Func<bool, bool>? sayPositions = null)
    {
        ArgumentNullException.ThrowIfNull(knownScreens);
        known = knownScreens.ToDictionary(screen => screen.ScreenClass, StringComparer.Ordinal);
        this.sayPositions = sayPositions ?? (_ => true);
    }

    /// <summary>Adds an observer of screen changes, after those already added.</summary>
    public void Observe(IScreenObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        lock (gate)
        {
            observers = [.. observers, observer];
        }
    }

    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var outside = input.ScreenClass is { } named && known.GetValueOrDefault(named)?.OutsideMenus == true;
        ScreenEvent[] changes;
        lock (gate)
        {
            // CursorEvents tells a manager the same input twice running only after it went quiet (#557), as the game
            // calls a shown screen's handler every frame: the screen was closed and shown again.
            var shownAgain = input.Manager == currentManager && input == currentManagerLast;
            if (input.Manager == currentManager)
            {
                currentManagerLast = input;
            }
            if (input.IsMove || input.ScreenClass is not { } screenClass || (!menusOpen && !outside))
            {
                return;
            }
            currentManagerLast = input;
            if (screenClass == currentClass && (!outside || input.Manager == currentManager))
            {
                var values = input.Values ?? currentValues;
                var cell = input.KeyCell ?? currentKeyCell;
                var levelUp = input.LevelUp ?? currentLevelUp;
                var shown = input.Shown ?? currentShown;
                var focusMoved = input.Index != currentIndex || input.Mode != currentMode
                    || input.OffList != currentOffList || (input.Grid is not null && input.Count != currentCount)
                    || input.RowId != currentRowId || input.RowItemId != currentRowItemId
                    || (input.Month is not null && input.Month != currentMonth)
                    || (cell is not null && currentKeyCell is { } before
                        && (cell.Device != before.Device || cell.SubTab != before.SubTab));
                if (interlude)
                {
                    // A visit the screen's own manager doesn't tell (#2026) came between: back on the screen, at the
                    // same focus or another, it is entered afresh, once.
                    changes = [Change(ScreenChange.Entered, screenClass, input, values, levelUp: levelUp, shown: shown)];
                }
                else if (focusMoved)
                {
                    // The cell as read now: a moved focus whose cell is unread carries none, not the last one's.
                    changes = [Change(ScreenChange.FocusMoved, screenClass, input, values, levelUp: levelUp, shown: shown)];
                }
                else if (outside && shownAgain)
                {
                    // Nothing leaves a screen outside the menus, so one shown again on the same manager and focus is
                    // entered afresh, as battle's item list was in the by-ear run of 2026-11-21.
                    changes = [Change(ScreenChange.Entered, screenClass, input, values, levelUp: levelUp, shown: shown)];
                }
                else
                {
                    if (Equals(values, currentValues) && Equals(cell, currentKeyCell) && Equals(levelUp, currentLevelUp)
                        && shown == currentShown)
                    {
                        return;
                    }
                    changes = [Change(ScreenChange.ValueChanged, screenClass, input, values, cell, levelUp, shown)];
                }
                currentValues = values;
                currentKeyCell = cell;
                currentLevelUp = levelUp;
                currentShown = shown;
            }
            else
            {
                var entered = Change(ScreenChange.Entered, screenClass, input, input.Values);
                changes = currentClass is { } left ? [Current(ScreenChange.Left, left), entered] : [entered];
                currentValues = input.Values;
                currentKeyCell = input.KeyCell;
                currentLevelUp = input.LevelUp;
                currentShown = input.Shown;
            }
            interlude = false;
            currentClass = screenClass;
            currentManager = input.Manager;
            currentIndex = input.Index;
            currentCount = input.Count;
            currentMode = input.Mode;
            currentOffList = input.OffList;
            currentGrid = input.Grid;
            currentRowId = input.RowId;
            currentRowItemId = input.RowItemId;
            currentShopRow = input.ShopRow;
            currentMonth = input.Month;
            currentTabMask = input.TabMask;
        }
        var each = Volatile.Read(ref observers);
        foreach (var change in changes)
        {
            TellEach(each, change);
        }
    }

    /// <summary>Notes that something the current screen's manager doesn't tell, such as a tree's nodes, was visited
    /// since the screen last told its focus (#2026): its next cursor input, at whatever focus, enters it afresh. Nothing
    /// when no screen is current; a screen change or the menus closing forgets it.</summary>
    public void Interlude()
    {
        lock (gate)
        {
            interlude = currentClass is not null;
        }
    }

    /// <summary>Whether the last read (<see cref="MenusRead"/>) found the game's menus open: false before any read.
    /// </summary>
    public bool MenusOpen => Volatile.Read(ref menusOpen);

    /// <summary>The screen class the cursor last settled on, or null before one and once the menus close.</summary>
    public string? CurrentClass => Volatile.Read(ref currentClass);

    /// <summary>Takes one read of whether the game has its menus open; a read that failed is closed, so menu-only
    /// controls give their input back to the game. When the menus close, the current screen is left at its last focus
    /// and forgotten: nothing repeats it, and the next cursor to settle once they open, even on the same screen, enters
    /// afresh. A cursor that settles while the menus are closed (a dialogue's choice, a battle's commands) is no menu
    /// screen and tells nothing, unless its screen is one shown outside the menus.</summary>
    /// <remarks>What the game's state is, and that it reads open on the title screen too, is in
    /// docs/raw-sources/menus-open-session6-2026-11-17.md.</remarks>
    public void MenusRead(bool open)
    {
        ScreenEvent? left = null;
        lock (gate)
        {
            if (open == menusOpen)
            {
                return;
            }
            Volatile.Write(ref menusOpen, open);
            if (!open && currentClass is { } screenClass)
            {
                left = Current(ScreenChange.Left, screenClass);
                currentClass = null;
                interlude = false;
            }
        }
        if (left is not null)
        {
            TellEach(Volatile.Read(ref observers), left);
        }
    }

    /// <summary>Tells every observer the current screen as entered again at its focus, as when the reader is turned
    /// back on (#214); nothing when no screen has been entered.</summary>
    public void RepeatCurrent()
    {
        ScreenEvent change;
        lock (gate)
        {
            if (currentClass is not { } screenClass)
            {
                return;
            }
            change = Current(ScreenChange.Entered, screenClass);
        }
        TellEach(Volatile.Read(ref observers), change);
    }

    // The current focus as a change to screenClass; called under the gate.
    private ScreenEvent Current(ScreenChange change, string screenClass) =>
        new(change, known.GetValueOrDefault(screenClass), screenClass, currentIndex, currentCount, currentMode,
            currentOffList, currentGrid, currentValues, sayPositions(change == ScreenChange.Entered), currentRowId,
            currentKeyCell, currentLevelUp, currentRowItemId, currentShopRow, currentMonth, currentTabMask, currentShown);

    private ScreenEvent Change(
        ScreenChange change, string screenClass, CursorInput input, SettingValues? values, KeyConfigCell? cell = null,
        LevelUpPoints? levelUp = null, int? shown = null) =>
        new(change, known.GetValueOrDefault(screenClass), screenClass, input.Index, input.Count, input.Mode,
            input.OffList, input.Grid, values, sayPositions(change == ScreenChange.Entered), input.RowId,
            cell ?? input.KeyCell, levelUp ?? input.LevelUp, input.RowItemId, input.ShopRow, input.Month, input.TabMask,
            shown ?? input.Shown);

    [SuppressMessage("Design", "CA1031", Justification = "One observer's failure must not keep the change from the others, or reach the game.")]
    private static void TellEach(IScreenObserver[] observers, ScreenEvent change)
    {
        foreach (var observer in observers)
        {
            try
            {
                observer.Observe(change);
            }
            catch (Exception)
            {
            }
        }
    }
}
