using System.Diagnostics;
using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

// Menu cursor events (#94): one hook decodes each input a menu's cursor manager handles and hands it to
// HookServices.Cursors, whose observers are MenuScreens (#211), which turns them into the screen changes the menu
// features speak, and the dialogue's ChoiceFocus, plus the report and the log when they are on. The loader's adapter
// passes every call through unchanged (#88).

/// <summary>Reads whether the game has its menus open (#268): the global <c>CampStatus_IsClosed</c> tests is non-null
/// exactly while a field menu, or the title screen, is open (docs/raw-sources/menus-open-session6-2026-11-17.md, game
/// build 548ddc95…, Steam build 18330018). One pointer read through <see cref="ModuleMemoryReader"/> per call, no list
/// walk. The global's address comes from the code that loads it: the <c>mov rcx,[rip+disp32]</c> (7 bytes) at
/// <c>+9</c> in <c>CampStatusIsOpenBody</c>, in <c>.ecode</c>, which the loader locates on its own (#300, after the
/// build check) and only reads, never hooks or calls. Until then, when it wasn't located, and when a read fails, the
/// menus read as closed, so the menu controls hand their keys to the game.</summary>
internal sealed class MenusOpenRead : IReadsGlobal
{
    private static readonly GlobalSpec Spec = new(
        "menus-open flag", [GameBuilds.Steam18330018], "CampStatusIsOpenBody",
        LoadOffset: 9, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "menu controls");

    // Set once by the loader before any hook goes live. A pointer-sized field is read and written whole, so another
    // thread sees 0, as closed, or the address.
    private nint global;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => global = address;

    /// <summary>Whether the menus are open now: false when the global is unknown or unreadable.</summary>
    public bool IsOpen() =>
        global is var at && at != 0 && ModuleMemoryReader.ReadPointer(at) is { } handle && handle != 0;

    /// <summary>Whether scene <paramref name="key"/> is in the menus' scene map, as <c>CampStatusIsOpenBody</c> itself
    /// asks (<see cref="MenuSceneMap"/>): false when the global is unknown or any read fails.</summary>
    public bool IsSceneOpen(int key) =>
        global is var at && at != 0 && ModuleMemoryReader.ReadPointer(at) is { } handle &&
        MenuSceneMap.Contains(handle, key, ModuleMemoryReader.ReadPointer, ModuleMemoryReader.ReadInt32);
}

/// <summary>Reports each input the game's shared menu cursor handler takes: <c>int (CursorManagerBase* this, const
/// int* command)</c>, shared by four cursor manager classes, which moves the cursor for commands <c>0x14</c>–<c>0x17</c>
/// and puts it back if the move is refused. The function, its arguments and the field offsets are our reading of the
/// exe (docs/raw-sources/ui-focus-candidates-2026-11-16.md); that the index follows the menu's focus is from
/// docs/raw-sources/spike-session-2-2026-11-16.md. Observed after it returns, so the cursor is where the input left it.
/// Each input carries its screen class from <see cref="ScreenClassLookup"/> (#208), its list's item count (#289) and its
/// owner's mode for a choice that serves two lists (#210), each null when unreadable, and on the grid cursor class its
/// cell (#563), whose index is that class's own getter's, and the screen-specific fields <see cref="CursorScreens"/>
/// lists for its screen (#725), such as Key Configuration's focused cell (#589) or a settings page's values
/// (#96).</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class MenuCursorHook : IGameHook, IObserves4WithResult
{
    // The cursor's top (scroll) and row, whose sum the class's index getter returns, and the flags the handler tests.
    private const int TopOffset = 0x60;
    private const int RowOffset = 0x64;
    private const int FlagsOffset = 0xAC;

    // The list's item count (#289), matched to the rows on screen on six screens; read per input, since a manager can be
    // reused by a later screen (docs/raw-sources/list-count-session6-2026-11-17.md, game build 548ddc95…).
    private const int CountOffset = 0x58;

    // The grid cursor's own fields (#563), read only on a manager of its class: cells to a row, column, row in view,
    // rows scrolled, page and page stride (docs/raw-sources/grid-cursor-fields-static-2026-11-21.md, game build
    // 548ddc95…).
    private const int GridColumnsOffset = 0xE0;
    private const int GridColumnOffset = 0xEC;
    private const int GridLineOffset = 0xF0;
    private const int GridScrollOffset = 0x64;
    private const int GridPageOffset = 0xF4;
    private const int GridPageStrideOffset = 0x54;

    private readonly CursorEvents events;
    private readonly ScreenClassLookup screenClasses;
    private readonly nint? moduleBase;
    private readonly MessageLog? log;
    private readonly ChangedBytes settingsCopies = new();
    private readonly ChangedBytes keyConfigStates = new();
    private readonly ChangedBytes ownerStates = new();
    private readonly KeyConfigChoice keyConfigChoice;
    // Whether a read outside RowReadLimits has been logged (#1399, #1397): only the first is, so a bad rule can't flood
    // the log on every input.
    private bool refusalLogged;
#if DEBUG
    // Battle's item list's rows, as last logged (#937's probe).
    private readonly InputStateChanges battleItems = new();
#endif

    public MenuCursorHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        events = services.Cursors;
        screenClasses = services.ScreenClasses;
        log = services.Log;
        keyConfigChoice = services.KeyConfigChoice;
        using var process = Process.GetCurrentProcess();
        // Without the main module the class is logged as unreadable; the loader isn't stopped.
        moduleBase = process.MainModule?.BaseAddress;
    }

    public string SignatureName => "CursorManagerInput";

    /// <summary>Only the low 32 bits of the result are read. An input whose command or cursor can't be read is
    /// skipped.</summary>
    public void Observe(nint manager, nint command, nint third, nint fourth, nint result)
    {
        if (ModuleMemoryReader.ReadInt32(command) is not { } commandValue ||
            ModuleMemoryReader.ReadInt32(manager + TopOffset) is not { } top ||
            ModuleMemoryReader.ReadInt32(manager + RowOffset) is not { } row)
        {
            return;
        }
        long? classRva = moduleBase is { } module && ModuleMemoryReader.ReadPointer(manager) is { } vtable
            ? vtable - module
            : null;
        var screenClass = screenClasses.Of(manager);
        // Which screen this is, and so what to read, is Core's (CursorScreens, #725); this runs the reads it lists.
        var screen = CursorScreens.Of(screenClass, classRva);
        var cells = screen.Has(CursorReads.GridCell) ? ReadGrid(manager) : null;
        var copy = screen.Has(CursorReads.SettingsCopy) ? ReadSettingsCopy(manager) : null;
        events.Handled(new CursorInput(
            manager, classRva, commandValue, (int)result, top, row, ModuleMemoryReader.ReadInt32(manager + FlagsOffset) ?? 0,
            screenClass, ModuleMemoryReader.ReadInt32(manager + CountOffset), ReadOwnerField(manager, screen.ModeOffset),
            cells,
            screen.Has(CursorReads.KeyConfigButton) ? KeyConfigOnButton(manager) : null,
            copy is { } read ? SettingValues.Of(read.Bytes) : null,
            ReadRowInt(manager, screen.RowId, top + row),
            screen.Has(CursorReads.KeyConfigCell) ? ReadKeyCell(manager, cells) : null,
            screen.Has(CursorReads.LevelUp) ? ReadLevelUp(manager) : null,
            ReadRowInt(manager, screen.RowItemId, top + row),
            screen.Has(CursorReads.ShopRow) ? ReadShopRow(manager, top + row) : null,
            screen.Has(CursorReads.ShopQuantity) ? ReadShopQuantity(manager) : null,
            screen.Has(CursorReads.CalendarMonth) ? ReadCalendarMonth(manager) : null,
            screen.Has(CursorReads.MemorandumTabs) ? ReadMemorandumTabs(manager) : null,
            ReadOwnerField(manager, screen.ShownOffset)));
        LogSettingsCopy(copy);
        if (screen.Has(CursorReads.KeyConfigLog))
        {
            LogKeyConfigState(manager, cells);
        }
        LogOwnerStates(manager, screenClass, screen.OwnerStates);
#if DEBUG
        if (screen.Has(CursorReads.BattleItemsLog))
        {
            LogBattleItems(manager, top + row);
        }
#endif
    }

#if DEBUG
    // #937's session probe, Debug builds only: on each input of battle's item list, the rows of the choice's +0x23e8
    // array and the focused one, logged when that changed, so a session matches each row's second int with the count on
    // screen (CaptureReads.BattleItems). A 16-byte header read and one row read bounded by the array's 511 rows, both
    // through the owner reader, inside RowReadLimits.Fields whatever address Core asks for (#1397).
    private void LogBattleItems(nint manager, int focus)
    {
        if (log is null || screenClasses.Owners.OwnerOf(manager) is not { } owner ||
            CaptureReads.BattleItems(owner, focus, (at, into) => ReadOwnerBytes(owner, at - owner, into)) is not { } line)
        {
            return;
        }
        if (battleItems.Changed("battle-items", line))
        {
            log.Capture(line);
        }
    }
#endif

    // Debug builds only (the log is null in Release): the fields the screen's CursorScreens rule names for its choice
    // (#1397), each span when it changed since the choice's last input, so a session checks a static reading before a
    // feature reads it (#806, #624, #219, #851). One bounded read per span through the owner reader, capped at
    // OwnerStates.MaxLength; nothing when the owner is unknown or a read fails.
    private void LogOwnerStates(nint manager, string? screenClass, IReadOnlyList<OwnerStateSpan> spans)
    {
        if (log is null || screenClass is null || spans.Count == 0
            || screenClasses.Owners.OwnerOf(manager) is not { } owner)
        {
            return;
        }
        foreach (var span in spans)
        {
            // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (rule 10).
            var bytes = new byte[Math.Min(span.Length, OwnerStates.MaxLength)];
            if (ReadOwnerBytes(owner, span.Offset, bytes)
                && ownerStates.Changed(owner + span.Offset, bytes) is { } hex)
            {
                log.OwnerState(screenClass, owner, span.Offset, hex);
            }
        }
    }

    // A list's focused row's int (CursorScreens' RowIntRead, #725): the tutorial list's tutorial number (#806), the
    // Equipment swap's character ID (#1105), the Equipment item list's item ID (#923), the battle (#937, #1272) and
    // camp (#158) item lists' second value and item ID. The owner's row count, then that row's int only when the count
    // holds the row. Two bounded 32-bit reads through ModuleMemoryReader, which fails instead of faulting; null when the
    // screen has no such read, the owner is unknown or a read fails. Both stay inside the hook's own RowReadLimits
    // whatever the rule returns (#1399); a rule offset outside them is not read, and the first is logged.
    private int? ReadRowInt(nint manager, RowIntRead? read, int row)
    {
        if (read is null || screenClasses.Owners.OwnerOf(manager) is not { } owner)
        {
            return null;
        }
        var (value, refusal) = RowReadLimits.Read(read, row, at => ReadOwnerInt(owner, at, RowReadLimits.Lists));
        LogRefusal(refusal);
        return value;
    }

    // The only reads of a screen's owner (#1397), whose offsets Core names: each reads only when RowReadLimits.Outside
    // passes the offset and length for limit (RowReadLimits.Fields unless given), so no Core edit makes the hook read
    // outside its own limits; a refused read is null or false, and the first refusal is logged. One bounded read
    // through ModuleMemoryReader, which fails instead of faulting.
    private int? ReadOwnerInt(long owner, long offset, RowLimit? limit = null) =>
        Refused(RowReadLimits.Outside(limit ?? RowReadLimits.Fields, offset, sizeof(int)))
            ? null
            : ModuleMemoryReader.ReadInt32((nint)(owner + offset));

    private bool ReadOwnerBytes(long owner, long offset, byte[] into, RowLimit? limit = null) =>
        !Refused(RowReadLimits.Outside(limit ?? RowReadLimits.Fields, offset, into.Length))
            && ModuleMemoryReader.ReadBytes((nint)(owner + offset), into);

    private bool Refused(string? refusal)
    {
        LogRefusal(refusal);
        return refusal is not null;
    }

    // Debug builds only (the log is null in Release): the first read RowReadLimits refused (#1399, #1397), once, so a
    // bad Core rule or offset can't flood the log on every input.
    private void LogRefusal(string? refusal)
    {
        if (refusal is not null && !refusalLogged)
        {
            refusalLogged = true;
            log?.MenuNote($"cursor read refused: {refusal}");
        }
    }

    // An owner's int at the offset the screen's CursorScreens rule names (#1397): its mode field (ScreenModes, #210) or
    // the value it shows (ShownValues, #1087). One bounded read inside RowReadLimits.Fields; null when the rule has no
    // such offset, no owner was seen or the read fails.
    private int? ReadOwnerField(nint manager, int? offset) =>
        offset is { } at && screenClasses.Owners.OwnerOf(manager) is { } owner ? ReadOwnerInt(owner, at) : null;

    // The shop quantity box's count and unit price (#197), two bounded 32-bit reads at fixed offsets of the owner
    // (ShopRows); null when the owner or either value is unreadable.
    private ShopQuantity? ReadShopQuantity(nint manager) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            && ReadOwnerInt(owner, ShopRows.QuantityCountOffset) is { } count
            && ReadOwnerInt(owner, ShopRows.QuantityPriceOffset) is { } price
            ? new ShopQuantity(count, price)
            : null;

    // The month the Calendar shows (#193): one bounded 32-bit read at a fixed offset of the owner (CalendarMonth); null
    // when the owner or the value is unreadable or not a month.
    private int? ReadCalendarMonth(nint manager) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            ? CalendarMonth.Of(ReadOwnerInt(owner, CalendarMonth.Offset))
            : null;

    // The Memorandum list's shown tabs (#1726): one fixed-length byte read at a fixed offset of the owner
    // (MemorandumTabs), inside RowReadLimits.Fields; null when the owner or the read fails or the bytes aren't tabs.
    private int? ReadMemorandumTabs(nint manager)
    {
        var bytes = new byte[MemorandumTabs.Length];
        return screenClasses.Owners.OwnerOf(manager) is { } owner && ReadOwnerBytes(owner, MemorandumTabs.Offset, bytes)
            ? MemorandumTabs.MaskOf(bytes)
            : null;
    }

    // A shop list's focused row's record (#197): the owner's row count, then the record's first bytes only when the
    // count holds the row (ShopRows). A bounded 32-bit read and a fixed-length byte read through ModuleMemoryReader,
    // both inside the hook's own RowReadLimits.Shop whatever ShopRows returns (#1399).
    private ShopRow? ReadShopRow(nint manager, int row)
    {
        if (screenClasses.Owners.OwnerOf(manager) is not { } owner)
        {
            return null;
        }
        var (at, refusal) = RowReadLimits.Offset(
            RowReadLimits.Shop, ShopRows.CountOffset, ShopRows.RecordOffset, row, ShopRows.ReadLength,
            countAt => ReadOwnerInt(owner, countAt, RowReadLimits.Shop));
        LogRefusal(refusal);
        if (at is not { } offset)
        {
            return null;
        }
        var record = new byte[ShopRows.ReadLength];
        return ReadOwnerBytes(owner, offset, record, RowReadLimits.Shop) ? ShopRows.Parse(record) : null;
    }

    // A settings page's working copy (#560), read so the page's rows can say their values (#96), on the pages
    // CursorScreens names; null when the owner is unknown or the read fails. One bounded read through the owner reader.
    private (long Owner, byte[] Bytes)? ReadSettingsCopy(nint manager)
    {
        if (screenClasses.Owners.OwnerOf(manager) is not { } owner)
        {
            return null;
        }
        // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (architecture rule 10).
        var bytes = new byte[SettingsPages.WorkingCopyLength];
        return ReadOwnerBytes(owner, SettingsPages.WorkingCopyOffset, bytes) ? (owner, bytes) : null;
    }

    // The level-up point screen's member, values and points (#624, LevelUpPoints): one bounded read of
    // LevelUpPoints.Length bytes from the choice through the owner reader; null when the owner is unknown, the read
    // fails or the bytes don't read as the screen's.
    private LevelUpPoints? ReadLevelUp(nint manager)
    {
        if (screenClasses.Owners.OwnerOf(manager) is not { } owner)
        {
            return null;
        }
        // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (architecture rule 10).
        var bytes = new byte[LevelUpPoints.Length];
        return ReadOwnerBytes(owner, LevelUpPoints.Offset, bytes) ? LevelUpPoints.Of(bytes) : null;
    }

    // The grid cursor's cell, or null when a field is unreadable or they don't read as a grid. Six bounded reads
    // through ModuleMemoryReader, which fails instead of faulting.
    private static GridCursor? ReadGrid(nint manager) =>
        ModuleMemoryReader.ReadInt32(manager + GridColumnsOffset) is { } columns
            && ModuleMemoryReader.ReadInt32(manager + GridColumnOffset) is { } column
            && ModuleMemoryReader.ReadInt32(manager + GridLineOffset) is { } line
            && ModuleMemoryReader.ReadInt32(manager + GridScrollOffset) is { } scroll
            && ModuleMemoryReader.ReadInt32(manager + GridPageOffset) is { } page
            && ModuleMemoryReader.ReadInt32(manager + GridPageStrideOffset) is { } stride
            ? GridCursor.Of(columns, column, line, scroll, page, stride)
            : null;

    // Whether Key Configuration's OK button has the focus (#589): its choice's mode, where the flags' item bit isn't
    // reliable (SettingsPages.KeyConfigModeOffset). One bounded read through the owner reader; an unknown owner or a
    // failed read counts as a cell.
    private bool KeyConfigOnButton(nint manager) =>
        SettingsPages.KeyConfigOnButton(screenClasses.Owners.OwnerOf(manager) is { } owner
            ? ReadOwnerInt(owner, SettingsPages.KeyConfigModeOffset)
            : null);

    // Key Configuration's focused cell (#589): its choice's device tab and sub-tab, then the cell at the grid's row and
    // column in the choice's rows, its action and that device's binding (KeyConfigTable, game build 548ddc95…). Only on
    // the first page of a two-column grid, as the choice indexes its rows. At most eight bounded 32-bit reads through
    // the owner reader; null when the owner is unknown, a read fails or the cell is outside the rows read.
    private KeyConfigCell? ReadKeyCell(nint manager, GridCursor? grid)
    {
        if (grid is not { Columns: KeyConfigTable.CellsToARow, Page: 0 } || KeyConfigOwner(manager) is not { } owner
            || ReadOwnerInt(owner, KeyConfigTable.DeviceOffset) is not { } device
            || KeyConfigTable.BindingOffset(device) is not { } binding
            || ReadOwnerInt(owner, KeyConfigTable.SubTabOffset) is not { } subTab
            || KeyConfigCellOffset(owner, grid) is not { } cell)
        {
            return null;
        }
        return ReadOwnerInt(owner, cell) is { } action
            && ReadOwnerInt(owner, cell + binding) is { } bound
            ? new KeyConfigCell(device, subTab, action, bound)
            : null;
    }

    // Where the grid's cell sits in Key Configuration's choice, from its rows' count and its row's cell count; null when
    // a count is unread or the cell is outside them.
    private nint? KeyConfigCellOffset(nint owner, GridCursor grid) =>
        KeyConfigTable.RowStart(grid.Row) is { } row
            && KeyConfigTable.CellOffset(grid.Row, grid.Column,
                ReadOwnerInt(owner, KeyConfigTable.RowCountOffset),
                ReadOwnerInt(owner, row + KeyConfigTable.RowCellCountOffset)) is { } cell
            ? (nint)cell
            : null;

    private nint? KeyConfigOwner(nint manager) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner ? (nint)owner : null;

    // Debug builds only (the log is null in Release): Key Configuration's choice fields when they changed since its
    // last input, so a session shows which marks "waiting for a key" (#564, #558's check 7); and its cell count, device
    // tab and sub-tab, and the focused cell's action and three bindings (#589), so a session ties each to what is on
    // screen. Three bounded reads through the owner reader; nothing when the owner is unknown or a read fails. The
    // owner is also kept for the capture poll, which reads the rebind state while the cursor is still (#564).
    private void LogKeyConfigState(nint manager, GridCursor? grid)
    {
        if (log is null || KeyConfigOwner(manager) is not { } owner)
        {
            return;
        }
        keyConfigChoice.Current = owner;
        LogKeyConfigSpan(owner, owner, SettingsPages.KeyConfigStateOffset, SettingsPages.KeyConfigStateLength);
        LogKeyConfigSpan(owner, owner + 1, KeyConfigTable.CellCountOffset, KeyConfigTable.TabsLength);
        if (grid is { Columns: KeyConfigTable.CellsToARow, Page: 0 } && KeyConfigCellOffset(owner, grid) is { } cell)
        {
            // One key for whichever cell has the focus, so each move logs the cell it lands on.
            LogKeyConfigSpan(owner, owner + 2, (int)cell, KeyConfigTable.CellStride);
        }
    }

    private void LogKeyConfigSpan(nint owner, long key, int at, int length)
    {
        // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (architecture rule 10).
        var bytes = new byte[length];
        if (ReadOwnerBytes(owner, at, bytes) && keyConfigStates.Changed(key, bytes) is { } hex)
        {
            log?.KeyConfigState(owner, at, hex);
        }
    }

    // Debug builds only (the log is null in Release): a settings page's working copy, when it changed since the page's
    // last input, so a session shows which bytes a value change moves (#560, #558's check 2); nothing when it wasn't read.
    private void LogSettingsCopy((long Owner, byte[] Bytes)? copy)
    {
        if (log is not null && copy is { } read && settingsCopies.Changed(read.Owner, read.Bytes) is { } hex)
        {
            log.SettingsCopy(read.Owner, hex);
        }
    }
}
