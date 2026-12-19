using System.Buffers.Binary;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>One row of the field enemy placement table: which spawn point of which field it fills, the encounter
/// (an <c>Encount.TBL</c> row) and field AI row (<see cref="FieldAiTable"/>) it uses, and raw values whose meaning is
/// [NEEDS VERIFICATION]: the flags, the condition word (<c>-1</c> for none), the kind, the anchor spawn, the
/// respawn-like value and the float at <c>+0x24</c> (docs/findings/field-enemies-static.md).</summary>
public readonly record struct EnemyPlacement(int Flags, int Condition, int FieldMajor, int FieldMinor, int Spawn,
    int Encounter, int Kind, int Ai, int Anchor, int Respawn, float Scale)
{
    /// <summary>The field the row places an enemy in, as <c>f_aaaa_bbb</c>.</summary>
    public string Field => MapIconPoints.FieldName(FieldMajor, FieldMinor);
}

/// <summary>The field enemy placement table, <c>layout/enemy/f_0000_000.enmtbl</c>: an <c>ENMTBL</c> magic, the row
/// count at <c>+0x8</c>, then <see cref="RowSize"/>-byte rows from <c>+0x10</c>: <c>+0x0</c> <c>u32</c> flags,
/// <c>+0x4</c> <c>s32</c> condition, then <c>s16</c>s: <c>+0x8</c> field major, <c>+0xa</c> minor, <c>+0xc</c> the
/// spawn record's id in the field's <c>.enm</c>, <c>+0xe</c> encounter, <c>+0x10</c> kind, <c>+0x12</c> AI row,
/// <c>+0x14</c> anchor, <c>+0x16</c> respawn; <c>+0x24</c> a float. On game build 548ddc95… (Steam build 18330018;
/// docs/findings/field-enemies-static.md).</summary>
public static class EnemyPlacementTable
{
    /// <summary>Where the game keeps the table.</summary>
    public const string Path = "COMMON/field/source/layout/enemy/f_0000_000.enmtbl";

    /// <summary>A row's size.</summary>
    public const int RowSize = 0x28;

    private const int First = 0x10;

    /// <summary>The rows, or null when the magic is wrong or the count doesn't fill the file exactly.</summary>
    public static IReadOnlyList<EnemyPlacement>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || !bytes[..6].SequenceEqual("ENMTBL"u8))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes[0x8..]);
        if (count < 0 || (long)First + ((long)count * RowSize) != bytes.Length)
        {
            return null;
        }
        var rows = new EnemyPlacement[count];
        Span<int> halves = stackalloc int[8];
        for (var i = 0; i < count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            for (var h = 0; h < halves.Length; h++)
            {
                halves[h] = BinaryPrimitives.ReadInt16LittleEndian(row[(0x8 + (h * 2))..]);
            }
            rows[i] = new(BinaryPrimitives.ReadInt32LittleEndian(row), BinaryPrimitives.ReadInt32LittleEndian(row[0x4..]),
                halves[0], halves[1], halves[2], halves[3], halves[4], halves[5], halves[6], halves[7],
                BinaryPrimitives.ReadSingleLittleEndian(row[0x24..]));
        }
        return rows;
    }
}

/// <summary>One <c>Encount.TBL</c> row: its flags and the enemy ids of its non-empty slots.</summary>
public sealed record Encounter(int Id, int Flags, IReadOnlyList<int> Enemies);

/// <summary>The encounter table, <c>COMMON/battle/table/Encount.TBL</c>: <see cref="RowSize"/>-byte rows of
/// <c>u32</c> flags, a <c>u32</c>, six <c>u16</c> enemy ids at <c>+0x8</c> (0 empty), then the field and a music cue
/// (docs/findings/enemy-tables-affinities-exp-drops.md). The game's file has 12 bytes past its last whole row.</summary>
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

/// <summary>A field AI row's sight (zone 1): the radius across the ground and the full angle in degrees, the zone's
/// half-angle in radians being half of it (docs/findings/field-enemy-sight-sector-angle-static.md).</summary>
public readonly record struct Sight(int Radius, int Angle);

/// <summary>The field AI table, <c>COMMON/field/source/bin/AI_Data.bin</c>: a <c>u32</c>, then an (offset, size)
/// <c>u16</c> pair for every field of every row, each starting where the last ends, then the packed rows of
/// <see cref="FieldsPerRow"/> fields. Field 8 is the sight radius and field 9 its full angle in degrees, both
/// <c>s16</c> (docs/findings/field-enemies-static.md).</summary>
public static class FieldAiTable
{
    /// <summary>Where the game keeps the table.</summary>
    public const string Path = "COMMON/field/source/bin/AI_Data.bin";

    /// <summary>How many fields each row has.</summary>
    public const int FieldsPerRow = 51;

    private const int RadiusField = 8;
    private const int AngleField = 9;

    /// <summary>Each row's sight, or null when the field list doesn't describe whole rows that end with the file.
    /// </summary>
    public static IReadOnlyList<Sight>? Parse(ReadOnlySpan<byte> bytes)
    {
        var fields = new List<(int Offset, int Size)>();
        var at = 4;
        while (at + 4 <= bytes.Length)
        {
            var offset = BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]);
            var size = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(at + 2)..]);
            if (offset != (fields.Count == 0 ? 0 : fields[^1].Offset + fields[^1].Size) || size == 0)
            {
                break;
            }
            fields.Add((offset, size));
            at += 4;
        }
        if (fields.Count == 0 || fields.Count % FieldsPerRow != 0 ||
            at + fields[^1].Offset + fields[^1].Size != bytes.Length)
        {
            return null;
        }
        var data = bytes[at..];
        var rows = new Sight[fields.Count / FieldsPerRow];
        for (var r = 0; r < rows.Length; r++)
        {
            var radius = fields[(r * FieldsPerRow) + RadiusField];
            var angle = fields[(r * FieldsPerRow) + AngleField];
            if (radius.Size != 2 || angle.Size != 2)
            {
                return null;
            }
            rows[r] = new(BinaryPrimitives.ReadInt16LittleEndian(data[radius.Offset..]),
                BinaryPrimitives.ReadInt16LittleEndian(data[angle.Offset..]));
        }
        return rows;
    }
}
