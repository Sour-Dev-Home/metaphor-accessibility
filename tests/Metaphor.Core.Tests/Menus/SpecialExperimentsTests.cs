using System.Buffers.Binary;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The rows and the recipe table of the Akademeia's Special Experiments (#2124): where each row is read on
/// build 548ddc95 (docs/findings/special-experiments-rows-and-recipes-static.md), and the table's shape. Made-up bytes
/// only.</summary>
[Trait("Category", "Unit")]
public sealed class SpecialExperimentsTests
{
    private const long OtherRva = 0x100;

    private static CursorScreen Screen(string screenClass) => CursorScreens.Of(screenClass, OtherRva);

    [Fact]
    public void TheTopMenuReadsEachRowsEntry()
    {
        var read = Screen("AcademiaShopTopChoice@ope@ui@app").RowId!;

        Assert.Equal(0x3e8, read.CountOffset);
        Assert.Equal(0x3f4, read.Offset(1, 2));
        Assert.Null(read.Offset(0, 3));
        Assert.Null(read.Offset(1, 1));
    }

    [Theory]
    [InlineData("AcademiaShopChoicePersona@ope@ui@app")]
    [InlineData("AcademiaShopChoiceSummon@ope@ui@app")]
    public void BothListsReadEachRowsRecipeAndWhetherItCanBeMade(string screenClass)
    {
        var screen = Screen(screenClass);

        Assert.Equal(0x3f0, screen.RowId!.CountOffset);
        Assert.Equal(0x3f8 + 51 * 4, screen.RowId.Offset(51, 52));
        Assert.Null(screen.RowId.Offset(0, 53));
        Assert.Equal(0x4d0, screen.RowItemId!.CountOffset);
        Assert.Equal(0x4d8 + 2 * 16 + 8, screen.RowItemId.Offset(2, 3));
        Assert.Null(screen.RowItemId.Offset(3, 3));
    }

    [Fact]
    public void TheCountStepReadsItsRecipeAndShownCount()
    {
        var screen = Screen("AcademiaPurchaseNumSelectChoicePersona@ope@ui@app");

        Assert.Equal(0x3e4, screen.ShownOffset);
        Assert.Equal(0x3e8, screen.RowItemId!.CountOffset);
        Assert.Equal(0x3e0, screen.RowItemId.Offset(0, 5));
        Assert.Null(screen.RowItemId.Offset(0, 0));
        Assert.Null(screen.RowItemId.Offset(0, 100));
    }

    [Fact]
    public void TheTableGivesEachRecipesItemAndWhatItUses()
    {
        var table = ExperimentTable.Parse(File(
            [0x3911, 0, 0x30c9, 0x409b, 1, 0x40af, 2, 0xffff, 0, 0xffff],
            [0, 0, 0, 0, 0, 0xffff, 0, 0xffff, 0, 0xffff]))!;

        var recipe = table.Of(0)!;
        Assert.Equal(0x30c9, recipe.Item);
        Assert.Equal([new NeededItem(0x409b, 1), new NeededItem(0x40af, 2)], recipe.Needs);
        Assert.Null(table.Of(1));
        Assert.Null(table.Of(2));
        Assert.Null(table.Of(-1));
    }

    [Fact]
    public void ATableOfAnotherShapeIsRefused()
    {
        var file = File([0x3911, 0, 0x30c9, 0x409b, 1, 0, 0, 0, 0, 0xffff]);

        Assert.Null(ExperimentTable.Parse(file[..^1]));
        file[0] = (byte)'X';
        Assert.Null(ExperimentTable.Parse(file));
    }

    private static byte[] File(params int[][] records)
    {
        var bytes = new byte[16 + records.Length * 20];
        "EXPLST"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), records.Length);
        for (var at = 0; at < records.Length; at++)
        {
            for (var value = 0; value < 10; value++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(
                    bytes.AsSpan(16 + at * 20 + value * 2), (ushort)records[at][value]);
            }
        }
        return bytes;
    }
}
