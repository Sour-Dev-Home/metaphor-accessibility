using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The item list's row naming on its own (#923, #1429): the seam <see cref="EquipmentFocus"/> uses.</summary>
[Trait("Category", "Unit")]
public sealed class EquipmentItemRowsTests
{
    private static CursorInput Input(int row, int command = 0, int? count = 18) =>
        new(0xa0, ClassRva: 0x100, command, Result: 1, Top: 0, row, Flags: 0x66, "EquipMenuItemList@ope@ui@app", count);

    [Fact]
    public void ArrivingRowsAreNamedInOrderFromTheFetchedNames()
    {
        var rows = new EquipmentItemRows();
        foreach (var serial in new[] { 10, 11, 12, 13, 14, 15 })
        {
            rows.Fetched(serial);
        }

        rows.Settle(Input(0), worn: null);

        Assert.Equal(10, rows.NameAt(0));
        Assert.Equal(15, rows.NameAt(5));
        Assert.Null(rows.NameAt(6));
        Assert.Null(rows.WornRow);
    }

    [Fact]
    public void TheWornRowIsTheOneTheListOpenedOnAndTakesTheWornItem()
    {
        var rows = new EquipmentItemRows();
        foreach (var serial in new[] { 10, 11, 12, 13, 14 })
        {
            rows.Fetched(serial);
        }

        rows.Settle(Input(0), worn: 99);

        Assert.Equal(0, rows.WornRow);
        Assert.Equal(99, rows.NameAt(0));
        Assert.Equal(10, rows.NameAt(1));
    }

    [Fact]
    public void ABatchThatFitsNeitherViewStopsTheNamingForTheVisit()
    {
        var rows = new EquipmentItemRows();
        rows.Fetched(10);
        rows.Fetched(11);

        rows.Settle(Input(0), worn: null);

        Assert.Null(rows.NameAt(0));
        Assert.Null(rows.NameAt(1));
    }

    [Fact]
    public void AMoveOnlyDropsTheBatch()
    {
        var rows = new EquipmentItemRows();
        rows.Fetched(10);

        rows.Settle(Input(0, command: 0x14), worn: null);
        rows.Settle(Input(0), worn: null);

        Assert.Null(rows.NameAt(0));
    }

    [Fact]
    public void TheSwapKeepsTheVisitAndOtherScreensEndIt()
    {
        var rows = new EquipmentItemRows();
        rows.Settle(Input(2), worn: 99);

        rows.Elsewhere(keepVisit: true);
        rows.Settle(Input(3), worn: 77);
        Assert.Equal(2, rows.WornRow);

        rows.Elsewhere(keepVisit: false);
        rows.Settle(Input(3), worn: 77);
        Assert.Equal(3, rows.WornRow);
    }

    [Fact]
    public void AFetchedNameIsTakenOnce()
    {
        var rows = new EquipmentItemRows();
        rows.Fetched(10);
        rows.Fetched(10);

        rows.Settle(Input(0, count: 1), worn: null);

        Assert.Equal(10, rows.NameAt(0));
    }
}
