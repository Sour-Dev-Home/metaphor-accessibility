using System.Buffers.Binary;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The rows and game tables of the screens no session has opened yet (#2124): where each row is read on build
/// 548ddc95 (docs/findings/fourteen-unnamed-screens-static.md), and each table's shape. Made-up bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class UnseenScreenTablesTests
{
    private const long OtherRva = 0x100;

    private static CursorScreen Screen(string screenClass) => CursorScreens.Of(screenClass, OtherRva);

    [Fact]
    public void TheInheritSlotsReadEachRowsSkill()
    {
        var read = Screen("AcademiaSelectCustomSlot@ope@ui@app").RowId!;

        Assert.Equal(0x518, read.CountOffset);
        Assert.Equal(0x520 + 13 * 0x10, read.Offset(13, 17));
        Assert.Null(read.Offset(17, 17));
        Assert.Null(read.Offset(0, 18));
    }

    [Fact]
    public void TheInheritSkillsReadEachRowsSkillAndWhetherItIsHeld()
    {
        var screen = Screen("AcademiaCustomSkillChoice@ope@ui@app");

        Assert.Equal(0x61d0, screen.RowId!.CountOffset);
        Assert.Equal(0x61d8 + 2 * 8 + 4, screen.RowId.Offset(2, 3));
        Assert.Equal(0x61d8 + 2 * 8, screen.RowItemId!.Offset(2, 3));
        Assert.Null(screen.RowId.Offset(0, 401));
        Assert.Null(screen.RowItemId.Offset(3, 3));
    }

    [Fact]
    public void ThePurifyListAndTheResultsReadEachRowsItem()
    {
        var purify = Screen("ItemShopDispelChoice@ope@ui@app").RowItemId!;
        Assert.Equal(0x4c8 + 0x68 + 8, Screen("ItemShopDispelChoice@ope@ui@app").RowId!.Offset(1, 2));
        var results = Screen("ShopItemShopResultAppr@ope@ui@app").RowItemId!;

        Assert.Equal(0x4c0, purify.CountOffset);
        Assert.Equal(0x4c8 + 0x68, purify.Offset(1, 2));
        Assert.Null(purify.Offset(0, 257));
        Assert.Equal(0x3e8, results.CountOffset);
        Assert.Equal(0x3f0 + 8, results.Offset(1, 2));
        Assert.Null(results.Offset(0, 6));
    }

    [Fact]
    public void TheCookingQuantityReadsItsDishOnceItsLimitReads()
    {
        var screen = Screen("CookingNumberSelectChoice@ope@ui@app");

        Assert.Equal(0x404, screen.RowItemId!.CountOffset);
        Assert.Equal(0x3e0, screen.RowItemId.Offset(0, 5));
        Assert.Null(screen.RowItemId.Offset(0, 0));
        Assert.Null(screen.RowItemId.Offset(0, 100));
        Assert.Equal(0x3e4, screen.ShownOffset);
    }

    [Fact]
    public void TheInheritanceCostsNeedTheirNameAndWholeRecords()
    {
        var bytes = new byte[16 + 3 * 8];
        "KEISYO"u8.CopyTo(bytes);
        foreach (var (at, value) in new[] { (8, 3), (24, 10), (28, 500), (32, 10), (36, 900) })
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), value);
        }

        var costs = SkillInheritCosts.Parse(bytes)!;

        Assert.Equal(500, costs.CostOf(10)); // The first record wins, as in the game.
        Assert.Null(costs.CostOf(0));
        Assert.Null(SkillInheritCosts.Parse(bytes[..^1]));
        Assert.Null(SkillInheritCosts.Parse(bytes[..^8]));
        bytes[0] = 0;
        Assert.Null(SkillInheritCosts.Parse(bytes));
        Assert.Null(SkillInheritCosts.Parse([]));
    }

    [Fact]
    public void ThePurifyTableReadsItsRecordsAfterItsMap()
    {
        const int size = 2 + 2 * 18;
        var bytes = new byte[size * 2 + size - 2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, size);
        ushort[] record = [0x49, 1600, 0x4076, 1, 0x4077, 2, 0, 0, 0x4a];
        for (var at = 0; at < record.Length; at++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(size * 2 + at * 2), record[at]);
        }

        var table = PurifyTable.Parse(bytes)!;

        var purify = table.Of(0x49, null)!;
        Assert.Equal((0x4a, 1600), (purify.Becomes, purify.Fee));
        Assert.Equal([new NeededItem(0x4076, 1), new NeededItem(0x4077, 2)], purify.Needs);
        Assert.Same(purify, table.Of(0x49, 7)); // Its one way, whatever the fee read.
        Assert.False(table.Has(0));
        Assert.Null(table.Of(0, null));
        Assert.Null(PurifyTable.Parse(bytes[..^1]));
        Assert.Null(PurifyTable.Parse([]));
        Assert.Null(PurifyTable.Parse([2, 0, 0, 0]));
    }

    [Fact]
    public void AnItemPurifiedSeveralWaysIsSettledByTheFee()
    {
        const int size = 2 + 2 * 18;
        var bytes = new byte[size * 2 + size - 2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, size);
        ushort[] records = [0x139, 500, 0, 0, 0, 0, 0, 0, 0x13a, 0x139, 900, 0, 0, 0, 0, 0, 0, 0x13b];
        for (var at = 0; at < records.Length; at++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(size * 2 + at * 2), records[at]);
        }

        var table = PurifyTable.Parse(bytes)!;

        Assert.Equal(0x13b, table.Of(0x139, 900)!.Becomes);
        Assert.Null(table.Of(0x139, null));
        Assert.Null(table.Of(0x139, 1));
        Assert.True(table.Has(0x139));
    }

    [Fact]
    public void ADishIsFoundByItsOwnOrItsRecipesItem()
    {
        var bytes = new byte[24 + 34];
        "COOKINGC"u8.CopyTo(bytes);
        bytes[16] = 1;
        foreach (var (at, value) in new[] { (0, 0x5064), (18, 1), (20, 0x410a), (22, 0x40dd), (24, 2) })
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(24 + at), (ushort)value);
        }

        var dishes = DishTable.Parse(bytes)!;

        Assert.Same(dishes.Of(0x410a), dishes.Of(0x5064));
        Assert.Equal([new NeededItem(0x40dd, 2)], dishes.Of(0x410a)!.Uses);
        Assert.Null(dishes.Of(0));
        Assert.Null(dishes.Of(7));
        Assert.Null(DishTable.Parse(bytes[..^1]));
        bytes[16] = 2;
        Assert.Null(DishTable.Parse(bytes));
    }

    [Fact]
    public async Task ATableThatCantBeReadStaysEmptyAndSaysWhy()
    {
        var lines = new List<string>();
        var source = new ArchiveTableSource<DishTable>(
            DishTable.ArchivePath, DishTable.MaxSize, DishTable.Parse, () => throw new IOException("secret path"),
            lines.Add);

        await source.Start();
        await source.Start();

        Assert.Null(source.Table);
        Assert.Equal(["Cooking.bin: can't read the archive: IOException"], lines);
    }
}
