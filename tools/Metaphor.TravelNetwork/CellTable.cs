using System.Buffers.Binary;
using System.Text;

namespace Metaphor.TravelNetwork;

/// <summary>One of the travel map's tables under <c>COMMON/ui/worldmap/</c> (#2195): rows of a fixed number of cells,
/// each cell a run of bytes. Layout on game build 548ddc95… (Steam build 18330018), read offline
/// (docs/findings/travel-network-static.md): a <c>u16</c> header length in 16-bit words, a <c>u16</c> column count,
/// then one (<c>u16</c> offset, <c>u16</c> length) pair per cell, row by row; the offsets count from the end of the
/// header. The game reads a cell by row and column (<c>0xa26670</c>).</summary>
public sealed class CellTable
{
    private readonly byte[] bytes;
    private readonly int dataStart;
    private readonly (int Offset, int Length)[] cells;

    private CellTable(byte[] bytes, int dataStart, int columns, (int, int)[] cells)
    {
        this.bytes = bytes;
        this.dataStart = dataStart;
        this.cells = cells;
        Columns = columns;
    }

    /// <summary>Cells per row.</summary>
    public int Columns { get; }

    /// <summary>How many rows the table has.</summary>
    public int Rows => Columns == 0 ? 0 : cells.Length / Columns;

    /// <summary>The table in <paramref name="bytes"/>, or null when its header or a cell runs past the end, or the cells
    /// don't fill whole rows.</summary>
    public static CellTable? Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length < 4)
        {
            return null;
        }
        var dataStart = BinaryPrimitives.ReadUInt16LittleEndian(bytes) * 2;
        var columns = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(2));
        if (dataStart < 4 || dataStart > bytes.Length || (dataStart - 4) % 4 != 0)
        {
            return null;
        }
        var count = (dataStart - 4) / 4;
        if (columns == 0 ? count != 0 : count % columns != 0)
        {
            return null;
        }
        var cells = new (int, int)[count];
        for (var i = 0; i < count; i++)
        {
            var offset = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(4 + (4 * i)));
            var length = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(6 + (4 * i)));
            if (dataStart + offset + length > bytes.Length)
            {
                return null;
            }
            cells[i] = (offset, length);
        }
        return new CellTable(bytes, dataStart, columns, cells);
    }

    /// <summary>The bytes of the cell at <paramref name="row"/>, <paramref name="column"/>.</summary>
    public ReadOnlySpan<byte> Cell(int row, int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Rows);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Columns);
        var (offset, length) = cells[(row * Columns) + column];
        return bytes.AsSpan(dataStart + offset, length);
    }

    /// <summary>The cell as a little-endian integer: a 4-byte cell signed, a 2- or 1-byte cell unsigned; 0 for any
    /// other length.</summary>
    public int Number(int row, int column)
    {
        var cell = Cell(row, column);
        return cell.Length switch
        {
            4 => BinaryPrimitives.ReadInt32LittleEndian(cell),
            2 => BinaryPrimitives.ReadUInt16LittleEndian(cell),
            1 => cell[0],
            _ => 0,
        };
    }

    /// <summary>The cell as a little-endian 32-bit float; 0 when it isn't 4 bytes.</summary>
    public float Real(int row, int column)
    {
        var cell = Cell(row, column);
        return cell.Length == 4 ? BinaryPrimitives.ReadSingleLittleEndian(cell) : 0f;
    }

    /// <summary>The cell as a NUL-ended ASCII string, or null when it isn't one (a number, or empty text).</summary>
    public string? Text(int row, int column)
    {
        var cell = Cell(row, column);
        if (cell.Length < 2 || cell[^1] != 0)
        {
            return null;
        }
        foreach (var b in cell[..^1])
        {
            if (b is < 0x20 or > 0x7e)
            {
                return null;
            }
        }
        return Encoding.ASCII.GetString(cell[..^1]);
    }
}
