using System.Buffers.Binary;
using System.Text;

namespace Metaphor.Features.Menus;

/// <summary>What the save slot hook calls on <see cref="SaveSlotRows"/>: a port the recording decorates (#1872).
/// </summary>
public interface ISaveSlotRows
{
    /// <inheritdoc cref="SaveSlotRows.Built(ReadOnlySpan{byte})"/>
    void Built(ReadOnlySpan<byte> row);

    /// <inheritdoc cref="SaveSlotRows.Built(SaveSlotRow)"/>
    void Built(SaveSlotRow row);

    /// <inheritdoc cref="SaveSlotRows.Place"/>
    string? Place(int file);
}

/// <summary>What a save slot's row record says, as <see cref="SaveSlotRows"/> reads it: its save file and the place it
/// shows, "region: area", or empty for an empty slot. Only this is recorded (#1872), never the record's bytes.</summary>
public sealed record SaveSlotRow(int File, string Place);

/// <summary>The place each save file's row shows on the save and load lists (#622): the two names the game wrote into
/// the row's record when it built the list, kept by save file. Safe to call from several threads.</summary>
/// <remarks>On game build 548ddc95 (Steam build 18330018) <c>0x4c2590</c> builds one <c>ListInfo</c> row record of
/// <c>0x1e8</c> bytes: <c>+0x00</c> the header's slot number, which is the file's, <c>+0x68</c> and <c>+0x124</c> the
/// place's two names, each up to 47 UTF-32 characters and zero-filled, and the byte at <c>+0x1E1</c> set for an empty
/// slot (docs/findings/save-slot-row-level-and-place-static.md). That the names are UTF-32 code points, and that the first
/// is the region the screen shows before its colon, are <c>[NEEDS VERIFICATION by ear]</c>.</remarks>
public sealed class SaveSlotRows : ISaveSlotRows
{
    /// <summary>The size of one row record.</summary>
    public const int RowSize = 0x1e8;

    /// <summary>The highest file number a row can name: the 18-header array's last index.</summary>
    public const int MaxFile = 17;

    private const int FileOffset = 0x00;
    private const int FirstNameOffset = 0x68;
    private const int SecondNameOffset = 0x124;
    private const int EmptyOffset = 0x1E1;
    private const int MaxNameCharacters = 47;

    private readonly Dictionary<int, string> places = [];
    private readonly Lock gate = new();

    /// <summary>The game built a row record, <paramref name="row"/>; a record of another size or file is not read.
    /// </summary>
    public void Built(ReadOnlySpan<byte> row)
    {
        if (Read(row) is { } read)
        {
            Built(read);
        }
    }

    /// <summary>A row record as read, <paramref name="row"/>: its file's place is kept, or dropped when empty.</summary>
    public void Built(SaveSlotRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        lock (gate)
        {
            if (row.Place.Length == 0)
            {
                places.Remove(row.File);
            }
            else
            {
                places[row.File] = row.Place;
            }
        }
    }

    /// <summary>What row record <paramref name="row"/> says, or null for a record of another size or file.</summary>
    public static SaveSlotRow? Read(ReadOnlySpan<byte> row)
    {
        if (row.Length != RowSize)
        {
            return null;
        }
        var file = BinaryPrimitives.ReadInt32LittleEndian(row[FileOffset..]);
        if (file is < 0 or > MaxFile)
        {
            return null;
        }
        string[] names = [Name(row[FirstNameOffset..]), Name(row[SecondNameOffset..])];
        return new SaveSlotRow(
            file, row[EmptyOffset] != 0 ? "" : string.Join(": ", names.Where(name => name.Length > 0)));
    }

    /// <summary>The place save file <paramref name="file"/>'s row last showed, as "region: area", or null when no row
    /// for it has been read.</summary>
    public string? Place(int file)
    {
        lock (gate)
        {
            return places.GetValueOrDefault(file);
        }
    }

    // A name's UTF-32 characters up to the first zero, the first that is no code point, or the field's end.
    private static string Name(ReadOnlySpan<byte> field)
    {
        var text = new StringBuilder();
        for (var i = 0; i < MaxNameCharacters; i++)
        {
            var character = BinaryPrimitives.ReadInt32LittleEndian(field[(i * 4)..]);
            if (character == 0 || !Rune.IsValid(character))
            {
                break;
            }
            text.Append(new Rune(character).ToString());
        }
        return text.ToString();
    }
}
