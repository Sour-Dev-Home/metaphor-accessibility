namespace Metaphor.Core.Menus;

/// <summary>Key Configuration's focused cell as its choice keeps it (#589, #564): the device tab
/// (<see cref="KeyConfigTable.Keyboard"/>, <see cref="KeyConfigTable.Mouse"/> or <see cref="KeyConfigTable.Controller"/>),
/// the sub-tab as the choice numbers it, the cell's action as the game numbers it, and its binding on that device tab.
/// </summary>
public sealed record KeyConfigCell(int Device, int SubTab, int Action, int Binding);

/// <summary>Where Key Configuration's choice (<c>ConfigMenuChoiceKeyConfig</c>) keeps its device tab, sub-tab, bindings
/// and rebind state, on game build 548ddc95… (Steam build 18330018), from its code
/// (docs/findings/key-config-bindings-and-capture-static.md).</summary>
public static class KeyConfigTable
{
    /// <summary>The sub-tab's cell count, <c>u32</c>, which the device tab and sub-tab follow.</summary>
    public const int CellCountOffset = 0x8E8;

    /// <summary>The bytes from <see cref="CellCountOffset"/> a Debug session logs: the cell count, the device tab, the
    /// sub-tab and the next field.</summary>
    public const int TabsLength = 0x10;

    /// <summary>The device tab, <c>u32</c>: <see cref="Keyboard"/>, <see cref="Mouse"/> or <see cref="Controller"/>.
    /// </summary>
    public const int DeviceOffset = 0x8EC;

    /// <summary>The sub-tab, <c>u32</c>: 0 to 4 are Common, Event, Field, Dungeon and Battle, by ear on 2026-11-30
    /// (docs/findings/key-config-bindings-and-capture-static.md).</summary>
    public const int SubTabOffset = 0x8F0;

    /// <summary>The rows' array (<c>StaticArray&lt;StaticArray&lt;KeyConfigListInfo,2&gt;,20&gt;</c>, at <c>+0x3e8</c>):
    /// its row count (<c>u32</c>) and its first row, each <see cref="RowStride"/> bytes. That the rows start at the
    /// array's <c>+0x10</c>, as a row's own cells do, is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int RowCountOffset = 0x3F0;

    /// <inheritdoc cref="RowCountOffset"/>
    public const int RowsOffset = 0x3F8;

    /// <summary>One row: an array of <see cref="CellsToARow"/> cells, its cell count (<c>u32</c>) at
    /// <see cref="RowCellCountOffset"/> and its first cell at <see cref="RowCellsOffset"/>.</summary>
    public const int RowStride = 0x38;

    /// <inheritdoc cref="RowStride"/>
    public const int RowCellCountOffset = 0x8;

    /// <inheritdoc cref="RowStride"/>
    public const int RowCellsOffset = 0x10;

    /// <summary>One cell (<c>KeyConfigListInfo</c>): the action (<c>u32</c>) first, then a binding per device
    /// (<see cref="BindingOffset"/>).</summary>
    public const int CellStride = 0x14;

    /// <summary>The rows the array holds, and the cells to a row.</summary>
    public const int MostRows = 20;

    /// <inheritdoc cref="MostRows"/>
    public const int CellsToARow = 2;

    /// <summary>The device tabs as <see cref="DeviceOffset"/> numbers them.</summary>
    public const int Keyboard = 0;

    /// <inheritdoc cref="Keyboard"/>
    public const int Mouse = 1;

    /// <inheritdoc cref="Keyboard"/>
    public const int Controller = 2;

    /// <summary>The rebind state (<see cref="SettingsPages.KeyConfigModeOffset"/>) while the game waits for a key.
    /// </summary>
    public const int WaitingMode = 2;

    /// <summary>The serial of the prompt the choice shows while waiting for a key, <c>u32</c>; -1 when none.</summary>
    public const int PromptOffset = 0x860;

    /// <summary>The cell being rebound, <c>u32</c>, by the grid's index; -1 after a rebind ends.</summary>
    public const int BindingCellOffset = 0x918;

    /// <summary>The new binding while it waits to be written, one <c>u32</c> per device as a cell holds them.</summary>
    public const int StagedOffset = 0x96C;

    /// <summary>The serials of the "press a key" prompt, by device tab: the choice puts one at
    /// <see cref="PromptOffset"/> when a rebind starts.</summary>
    public static IReadOnlyList<int> PromptSerials { get; } = [0x2D4A, 0x2E1D, 0x2E1E];

    /// <summary>Where a cell keeps <paramref name="device"/>'s binding, from the cell's start; null for another device.
    /// </summary>
    public static int? BindingOffset(int device) => device switch
    {
        Keyboard => 0xC,
        Mouse => 0x8,
        Controller => 0x4,
        _ => null,
    };

    /// <summary>The cell at <paramref name="row"/> and <paramref name="column"/>, from the choice's start, or null when
    /// it is outside the rows read (<paramref name="rowCount"/>) or its row's cells (<paramref name="cellsInRow"/>), or
    /// either count is unread or more than the array holds.</summary>
    public static long? CellOffset(int row, int column, int? rowCount, int? cellsInRow) =>
        rowCount is { } rows && rows <= MostRows && row >= 0 && row < rows
            && cellsInRow is { } cells && cells <= CellsToARow && column >= 0 && column < cells
            ? RowOffset(row) + RowCellsOffset + ((long)column * CellStride)
            : null;

    /// <summary>The row at <paramref name="row"/>, from the choice's start, or null outside the array.</summary>
    public static long? RowStart(int row) => row is >= 0 and < MostRows ? RowOffset(row) : null;

    private static long RowOffset(int row) => RowsOffset + ((long)row * RowStride);
}
