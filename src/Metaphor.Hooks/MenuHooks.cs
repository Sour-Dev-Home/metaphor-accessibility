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
}

/// <summary>Reports each input the game's shared menu cursor handler takes: <c>int (CursorManagerBase* this, const
/// int* command)</c>, shared by four cursor manager classes, which moves the cursor for commands <c>0x14</c>–<c>0x17</c>
/// and puts it back if the move is refused. The function, its arguments and the field offsets are our reading of the
/// exe (docs/raw-sources/ui-focus-candidates-2026-11-16.md); that the index follows the menu's focus is from
/// docs/raw-sources/spike-session-2-2026-11-16.md. Observed after it returns, so the cursor is where the input left it.
/// Each input carries its screen class from <see cref="ScreenClassLookup"/> (#208), its list's item count (#289) and its
/// owner's mode for a choice that serves two lists (#210), each null when unreadable, and on the grid cursor class its
/// cell (#563), whose index is that class's own getter's, on Key Configuration whether its OK button has the focus
/// and the focused cell's device tab, sub-tab, action and binding (#589), on a settings page its values (#96), and on the System tutorial list the focused row's tutorial number
/// (#806).</summary>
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
#if DEBUG
    // Battle's item list (#937's probe), as run-time type information names it.
    private const string BattleItemsClass = "BTL_ItemSelect@ope@ui@app";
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
        var grid = classRva == GridCursor.ClassRva;
        var cells = grid ? ReadGrid(manager) : null;
        var keyConfig = grid && screenClass == SettingsPages.KeyConfigClass;
        var copy = ReadSettingsCopy(manager, screenClass);
        events.Handled(new CursorInput(
            manager, classRva, commandValue, (int)result, top, row, ModuleMemoryReader.ReadInt32(manager + FlagsOffset) ?? 0,
            screenClass, ModuleMemoryReader.ReadInt32(manager + CountOffset), screenClasses.ModeOf(manager, screenClass),
            cells,
            keyConfig ? KeyConfigOnButton(manager) : null,
            copy is { } read ? SettingValues.Of(read.Bytes) : null,
            grid ? null
            : screenClass == TutorialList.ScreenClass ? ReadTutorialNumber(manager, top + row)
            : screenClass == EquipSwapMembers.ScreenClass ? ReadSwapMember(manager, top + row)
            : screenClass == EquipMenuItems.ScreenClass ? ReadEquipItem(manager, top + row)
            : screenClass == BattleItemRows.ScreenClass ? ReadBattleItemSecond(manager, top + row)
            : screenClass == CampItemRows.ScreenClass ? ReadCampItemSecond(manager, top + row)
            : null,
            keyConfig ? ReadKeyCell(manager, cells) : null,
            screenClass == LevelUpPoints.ScreenClass ? ReadLevelUp(manager) : null,
            screenClass == BattleItemRows.ScreenClass ? ReadBattleItemId(manager, top + row) : null,
            screenClass == ShopRows.ScreenClass ? ReadShopRow(manager, top + row) : null,
            screenClass == ShopRows.QuantityClass ? ReadShopQuantity(manager) : null,
            screenClass == CalendarMonth.ScreenClass ? ReadCalendarMonth(manager) : null));
        LogSettingsCopy(copy);
        LogKeyConfigState(manager, screenClass, cells);
        LogOwnerStates(manager, screenClass);
#if DEBUG
        LogBattleItems(manager, screenClass, top + row);
#endif
    }

#if DEBUG
    // #937's session probe, Debug builds only: on each input of battle's item list, the rows of the choice's +0x23e8
    // array and the focused one, logged when that changed, so a session matches each row's second int with the count on
    // screen (CaptureReads.BattleItems). A 16-byte header read and one row read bounded by the array's 511 rows, both
    // through ModuleMemoryReader.
    private void LogBattleItems(nint manager, string? screenClass, int focus)
    {
        if (log is null || screenClass != BattleItemsClass || screenClasses.Owners.OwnerOf(manager) is not { } owner ||
            CaptureReads.BattleItems(owner, focus, (at, into) => ModuleMemoryReader.ReadBytes((nint)at, into)) is not { } line)
        {
            return;
        }
        if (battleItems.Changed("battle-items", line))
        {
            log.Capture(line);
        }
    }
#endif

    // Debug builds only (the log is null in Release): the fields OwnerStates names for the screen's choice, each span
    // when it changed since the choice's last input, so a session checks a static reading before a feature reads it
    // (#806, #624, #219, #851). One bounded read per span through ModuleMemoryReader, capped at OwnerStates.MaxLength;
    // nothing when the owner is unknown or a read fails.
    private void LogOwnerStates(nint manager, string? screenClass)
    {
        if (log is null || screenClass is null || OwnerStates.Of(screenClass) is not { Count: > 0 } spans
            || screenClasses.Owners.OwnerOf(manager) is not { } owner)
        {
            return;
        }
        foreach (var span in spans)
        {
            // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (rule 10).
            var bytes = new byte[Math.Min(span.Length, OwnerStates.MaxLength)];
            if (ModuleMemoryReader.ReadBytes((nint)(owner + span.Offset), bytes)
                && ownerStates.Changed(owner + span.Offset, bytes) is { } hex)
            {
                log.OwnerState(screenClass, owner, span.Offset, hex);
            }
        }
    }

    // The System tutorial list's focused row's tutorial number (#806): the owner's row count, then that row's number
    // only when the count holds the row (TutorialList). Two bounded 32-bit reads through ModuleMemoryReader, which fails
    // instead of faulting; null when the owner is unknown or a read fails.
    private int? ReadTutorialNumber(nint manager, int row) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            && TutorialList.NumberOffset(row, ModuleMemoryReader.ReadInt32((nint)(owner + TutorialList.CountOffset)))
                is { } offset
            ? ModuleMemoryReader.ReadInt32((nint)(owner + offset))
            : null;

    // Battle's item list's focused row's second value (#937), whose low byte is the count: the array's row count at the
    // choice's +0x23f0, then that row's second int only when the count holds the row (BattleItemRows). Two bounded
    // 32-bit reads through ModuleMemoryReader, as the tutorial list's.
    private int? ReadBattleItemSecond(nint manager, int row) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            && BattleItemRows.SecondOffset(row, ModuleMemoryReader.ReadInt32((nint)(owner + CaptureLines.BattleItemCountOffset)))
                is { } offset
            ? ModuleMemoryReader.ReadInt32((nint)(owner + offset))
            : null;

    // The camp Item list's focused row's second value (#158), the same two bounded reads at its own array
    // (CampItemRows).
    private int? ReadCampItemSecond(nint manager, int row) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            && CampItemRows.SecondOffset(row, ModuleMemoryReader.ReadInt32((nint)(owner + CampItemRows.CountOffset)))
                is { } offset
            ? ModuleMemoryReader.ReadInt32((nint)(owner + offset))
            : null;

    // The battle item list's focused row's item ID (#1272): the same bounded count read, then the row's first int.
    private int? ReadBattleItemId(nint manager, int row) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            && BattleItemRows.IdOffset(row, ModuleMemoryReader.ReadInt32((nint)(owner + CaptureLines.BattleItemCountOffset)))
                is { } offset
            ? ModuleMemoryReader.ReadInt32((nint)(owner + offset))
            : null;

    // The shop quantity box's count and unit price (#197), two bounded 32-bit reads at fixed offsets of the owner
    // (ShopRows); null when the owner or either value is unreadable.
    private ShopQuantity? ReadShopQuantity(nint manager) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            && ModuleMemoryReader.ReadInt32((nint)(owner + ShopRows.QuantityCountOffset)) is { } count
            && ModuleMemoryReader.ReadInt32((nint)(owner + ShopRows.QuantityPriceOffset)) is { } price
            ? new ShopQuantity(count, price)
            : null;

    // The month the Calendar shows (#193): one bounded 32-bit read at a fixed offset of the owner (CalendarMonth),
    // through ModuleMemoryReader; null when the owner or the value is unreadable or not a month.
    private int? ReadCalendarMonth(nint manager) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            ? CalendarMonth.Of(ModuleMemoryReader.ReadInt32((nint)(owner + CalendarMonth.Offset)))
            : null;

    // A shop list's focused row's record (#197): the owner's row count, then the record's first bytes only when the
    // count holds the row (ShopRows). A bounded 32-bit read and a fixed-length byte read through ModuleMemoryReader.
    private ShopRow? ReadShopRow(nint manager, int row)
    {
        if (screenClasses.Owners.OwnerOf(manager) is not { } owner
            || ShopRows.RecordOffset(row, ModuleMemoryReader.ReadInt32((nint)(owner + ShopRows.CountOffset)))
                is not { } offset)
        {
            return null;
        }
        var record = new byte[ShopRows.ReadLength];
        return ModuleMemoryReader.ReadBytes((nint)(owner + offset), record) ? ShopRows.Parse(record) : null;
    }

    // The Equipment swap's focused row's character ID (#1105): the owner's row count, then that row's ID only when the
    // count holds the row (EquipSwapMembers). Two bounded 32-bit reads through ModuleMemoryReader, as the tutorial list's.
    private int? ReadSwapMember(nint manager, int row) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            && EquipSwapMembers.IdOffset(row, ModuleMemoryReader.ReadInt32((nint)(owner + EquipSwapMembers.CountOffset)))
                is { } offset
            ? ModuleMemoryReader.ReadInt32((nint)(owner + offset))
            : null;

    // The Equipment item list's focused row's item ID (#923): the owner's row count, then that row's ID only when the
    // count holds the row (EquipMenuItems). Two bounded 32-bit reads through ModuleMemoryReader, as the swap's.
    private int? ReadEquipItem(nint manager, int row) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner
            && EquipMenuItems.IdOffset(row, ModuleMemoryReader.ReadInt32((nint)(owner + EquipMenuItems.CountOffset)))
                is { } offset
            ? ModuleMemoryReader.ReadInt32((nint)(owner + offset))
            : null;

    // A settings page's working copy (#560), read so the page's rows can say their values (#96): only on one of the four
    // pages' classes, null on any other, when the owner is unknown or the read fails. One bounded read through
    // ModuleMemoryReader, which fails instead of faulting.
    private (long Owner, byte[] Bytes)? ReadSettingsCopy(nint manager, string? screenClass)
    {
        if (!SettingsPages.IsPage(screenClass) || screenClasses.Owners.OwnerOf(manager) is not { } owner)
        {
            return null;
        }
        // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (architecture rule 10).
        var bytes = new byte[SettingsPages.WorkingCopyLength];
        return ModuleMemoryReader.ReadBytes((nint)(owner + SettingsPages.WorkingCopyOffset), bytes) ? (owner, bytes) : null;
    }

    // The level-up point screen's member, values and points (#624, LevelUpPoints): one bounded read of
    // LevelUpPoints.Length bytes from the choice through ModuleMemoryReader, which fails instead of faulting; null when
    // the owner is unknown, the read fails or the bytes don't read as the screen's.
    private LevelUpPoints? ReadLevelUp(nint manager)
    {
        if (screenClasses.Owners.OwnerOf(manager) is not { } owner)
        {
            return null;
        }
        // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (architecture rule 10).
        var bytes = new byte[LevelUpPoints.Length];
        return ModuleMemoryReader.ReadBytes((nint)(owner + LevelUpPoints.Offset), bytes) ? LevelUpPoints.Of(bytes) : null;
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
    // reliable (SettingsPages.KeyConfigModeOffset). One bounded read through ModuleMemoryReader; an unknown owner or a
    // failed read counts as a cell.
    private bool KeyConfigOnButton(nint manager) =>
        SettingsPages.KeyConfigOnButton(screenClasses.Owners.OwnerOf(manager) is { } owner
            ? ModuleMemoryReader.ReadInt32((nint)(owner + SettingsPages.KeyConfigModeOffset))
            : null);

    // Key Configuration's focused cell (#589): its choice's device tab and sub-tab, then the cell at the grid's row and
    // column in the choice's rows, its action and that device's binding (KeyConfigTable, game build 548ddc95…). Only on
    // the first page of a two-column grid, as the choice indexes its rows. At most eight bounded 32-bit reads through
    // ModuleMemoryReader; null when the owner is unknown, a read fails or the cell is outside the rows read.
    private KeyConfigCell? ReadKeyCell(nint manager, GridCursor? grid)
    {
        if (grid is not { Columns: KeyConfigTable.CellsToARow, Page: 0 } || KeyConfigOwner(manager) is not { } owner
            || ModuleMemoryReader.ReadInt32(owner + KeyConfigTable.DeviceOffset) is not { } device
            || KeyConfigTable.BindingOffset(device) is not { } binding
            || ModuleMemoryReader.ReadInt32(owner + KeyConfigTable.SubTabOffset) is not { } subTab
            || KeyConfigCellOffset(owner, grid) is not { } cell)
        {
            return null;
        }
        return ModuleMemoryReader.ReadInt32(owner + cell) is { } action
            && ModuleMemoryReader.ReadInt32(owner + cell + binding) is { } bound
            ? new KeyConfigCell(device, subTab, action, bound)
            : null;
    }

    // Where the grid's cell sits in Key Configuration's choice, from its rows' count and its row's cell count; null when
    // a count is unread or the cell is outside them.
    private static nint? KeyConfigCellOffset(nint owner, GridCursor grid) =>
        KeyConfigTable.RowStart(grid.Row) is { } row
            && KeyConfigTable.CellOffset(grid.Row, grid.Column,
                ModuleMemoryReader.ReadInt32(owner + KeyConfigTable.RowCountOffset),
                ModuleMemoryReader.ReadInt32(owner + (nint)row + KeyConfigTable.RowCellCountOffset)) is { } cell
            ? (nint)cell
            : null;

    private nint? KeyConfigOwner(nint manager) =>
        screenClasses.Owners.OwnerOf(manager) is { } owner ? (nint)owner : null;

    // Debug builds only (the log is null in Release): Key Configuration's choice fields when they changed since its
    // last input, so a session shows which marks "waiting for a key" (#564, #558's check 7); and its cell count, device
    // tab and sub-tab, and the focused cell's action and three bindings (#589), so a session ties each to what is on
    // screen. Three bounded reads through ModuleMemoryReader; nothing when the owner is unknown or a read fails. The
    // owner is also kept for the capture poll, which reads the rebind state while the cursor is still (#564).
    private void LogKeyConfigState(nint manager, string? screenClass, GridCursor? grid)
    {
        if (log is null || screenClass != SettingsPages.KeyConfigClass || KeyConfigOwner(manager) is not { } owner)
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
        if (ModuleMemoryReader.ReadBytes(owner + at, bytes) && keyConfigStates.Changed(key, bytes) is { } hex)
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
