using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>Where Key Configuration's cells and bindings sit in its choice (#589): worked examples on the static
/// reading of game build 548ddc95… (docs/findings/key-config-bindings-and-capture-static.md).</summary>
[Trait("Category", "Unit")]
public sealed class KeyConfigTableTests
{
    [Fact]
    public void ACellSitsInItsRowAfterTheRowsHeaders()
    {
        // Row 0's first cell, then row 3's second: rows of 0x38 bytes from +0x3f8, cells of 0x14 from a row's +0x10.
        Assert.Equal(0x408, KeyConfigTable.CellOffset(0, 0, rowCount: 12, cellsInRow: 2));
        Assert.Equal(0x3F8 + (3 * 0x38) + 0x10 + 0x14, KeyConfigTable.CellOffset(3, 1, rowCount: 12, cellsInRow: 2));
    }

    [Theory]
    [InlineData(12, 0, 12, 2)]
    [InlineData(-1, 0, 12, 2)]
    [InlineData(11, 1, 12, 1)]
    [InlineData(0, 2, 12, 2)]
    [InlineData(0, 0, 21, 2)]
    [InlineData(0, 0, 12, 3)]
    public void ACellOutsideTheRowsReadOrAnImplausibleCountHasNoPlace(int row, int column, int rows, int cells)
    {
        Assert.Null(KeyConfigTable.CellOffset(row, column, rows, cells));
    }

    [Fact]
    public void UnreadCountsGiveNoCell()
    {
        Assert.Null(KeyConfigTable.CellOffset(0, 0, rowCount: null, cellsInRow: 2));
        Assert.Null(KeyConfigTable.CellOffset(0, 0, rowCount: 12, cellsInRow: null));
    }

    [Theory]
    [InlineData(KeyConfigTable.Keyboard, 0xC)]
    [InlineData(KeyConfigTable.Mouse, 0x8)]
    [InlineData(KeyConfigTable.Controller, 0x4)]
    public void EachDeviceTabHasItsOwnBindingInACell(int device, int offset)
    {
        Assert.Equal(offset, KeyConfigTable.BindingOffset(device));
    }

    [Fact]
    public void AnUnknownDeviceHasNoBinding()
    {
        Assert.Null(KeyConfigTable.BindingOffset(3));
        Assert.Null(KeyConfigTable.RowStart(20));
    }
}
