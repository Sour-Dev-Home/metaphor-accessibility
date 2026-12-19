using System.Buffers.Binary;

namespace Metaphor.Core.Battle;

/// <summary>One <c>Encount.TBL</c> row: its flags and the enemy ids of its non-empty slots.</summary>
public sealed record Encounter(int Id, int Flags, IReadOnlyList<int> Enemies);

/// <summary>The encounter table, <c>COMMON/battle/table/Encount.TBL</c>: <see cref="RowSize"/>-byte rows of
/// <c>u32</c> flags, a <c>u32</c>, six <c>u16</c> enemy ids at <c>+0x8</c> (0 empty), then the field and a music cue
/// (docs/findings/enemy-tables-affinities-exp-drops.md). The game's file has 12 bytes past its last whole row. The
/// field-enemies tool writes the rows the released fields use; the field's enemy line (#2211) reads them in play.</summary>
public static class EncounterTable
{
    /// <summary>Where the game keeps the table.</summary>
    public const string Path = "COMMON/battle/table/Encount.TBL";

    /// <summary>A row's size.</summary>
    public const int RowSize = 0x1c;

    private const int Slots = 6;

    // The game's file ends 12 bytes past its last row; a remainder of any other size is a different file.
    private static readonly int[] Tails = [0, 12];

    /// <summary>The rows, or null when the file isn't whole rows (bar the game's 12-byte tail).</summary>
    public static IReadOnlyList<Encounter>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (!Tails.Contains(bytes.Length % RowSize))
        {
            return null;
        }
        var rows = new Encounter[bytes.Length / RowSize];
        for (var i = 0; i < rows.Length; i++)
        {
            var row = bytes.Slice(i * RowSize, RowSize);
            var enemies = new List<int>();
            for (var s = 0; s < Slots; s++)
            {
                if (BinaryPrimitives.ReadUInt16LittleEndian(row[(0x8 + (s * 2))..]) is var id and > 0)
                {
                    enemies.Add(id);
                }
            }
            rows[i] = new(i, BinaryPrimitives.ReadInt32LittleEndian(row), enemies);
        }
        return rows;
    }
}
