using System.Buffers.Binary;
using System.Text;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The save and load lists' row records (#622), in the layout read on game build 548ddc95
/// (docs/findings/save-slot-row-level-and-place-static.md): the place's two names the game wrote into each row, kept by
/// save file. Made-up bytes and names only.</summary>
[Trait("Category", "Unit")]
public sealed class SaveSlotRowsTests
{
    private static byte[] Row(int file, string first, string second, bool empty = false)
    {
        var bytes = new byte[SaveSlotRows.RowSize];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x00), file);
        Encoding.UTF32.GetBytes(first).CopyTo(bytes.AsSpan(0x68));
        Encoding.UTF32.GetBytes(second).CopyTo(bytes.AsSpan(0x124));
        bytes[0x1E1] = empty ? (byte)1 : (byte)0;
        return bytes;
    }

    [Fact]
    public void ARowGivesItsFileAndBothNames()
    {
        var rows = new SaveSlotRows();

        rows.Built(Row(1, "Old Town", "Lamp Street"));

        Assert.Equal("Old Town: Lamp Street", rows.Place(1));
        Assert.Null(rows.Place(2));
    }

    [Fact]
    public void ALaterRowForTheSameFileReplacesThePlace()
    {
        var rows = new SaveSlotRows();
        rows.Built(Row(3, "Old Town", "Lamp Street"));

        rows.Built(Row(3, "Far Coast", "Gull Tower"));

        Assert.Equal("Far Coast: Gull Tower", rows.Place(3));
    }

    [Fact]
    public void AnEmptyRowForgetsTheFilesPlace()
    {
        var rows = new SaveSlotRows();
        rows.Built(Row(3, "Old Town", "Lamp Street"));

        rows.Built(Row(3, "", "", empty: true));

        Assert.Null(rows.Place(3));
    }

    [Theory]
    [InlineData("Old Town", "", "Old Town")]
    [InlineData("", "Lamp Street", "Lamp Street")]
    [InlineData("", "", null)]
    public void AMissingNameIsLeftOut(string first, string second, string? said)
    {
        var rows = new SaveSlotRows();

        rows.Built(Row(5, first, second));

        Assert.Equal(said, rows.Place(5));
    }

    [Fact]
    public void ANameStopsAtItsFieldsEnd()
    {
        var rows = new SaveSlotRows();
        var row = Row(2, new string('a', 47), "");
        // A 48th character would run into the second field, which holds its own name.
        Encoding.UTF32.GetBytes("Lamp").CopyTo(row.AsSpan(0x124));

        rows.Built(row);

        Assert.Equal($"{new string('a', 47)}: Lamp", rows.Place(2));
    }

    [Fact]
    public void ARowOfAnotherSizeOrFileIsNotRead()
    {
        var rows = new SaveSlotRows();

        rows.Built(Row(1, "Old Town", "Lamp Street").AsSpan(0, SaveSlotRows.RowSize - 1));
        rows.Built(Row(-1, "Old Town", "Lamp Street"));
        rows.Built(Row(SaveSlotRows.MaxFile + 1, "Old Town", "Lamp Street"));

        Assert.Null(rows.Place(1));
        Assert.Null(rows.Place(-1));
        Assert.Null(rows.Place(SaveSlotRows.MaxFile + 1));
    }

    [Fact]
    public void ACharacterThatIsNoCodePointEndsTheName()
    {
        var rows = new SaveSlotRows();
        var row = Row(1, "Old Town", "Lamp");
        BinaryPrimitives.WriteInt32LittleEndian(row.AsSpan(0x68 + 3 * 4), 0x110000);

        rows.Built(row);

        Assert.Equal("Old: Lamp", rows.Place(1));
    }
}
