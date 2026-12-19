using System.Buffers.Binary;
using System.Text;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>One cue of a map's ambience bed: the flag that picks it (null for the row's fallback), the cue id in the
/// system sound bank, and our kind for it.</summary>
public sealed record BedCue(int? Flag, int Cue, string Kind);

/// <summary>A map's ambience bed: the reverb snapshot's room type (the name after <c>Snapshot_Field_</c>, lower case,
/// such as <c>city</c> or <c>plain</c>), its cues in the file's order, and which key found the row
/// (<see cref="AmbienceBeds.ByField"/> or <see cref="AmbienceBeds.ByMap"/>).</summary>
public sealed record AmbienceBed(string Reverb, IReadOnlyList<BedCue> Cues, string Key = AmbienceBeds.ByField);

/// <summary>The bed table's rows by field name and by map id, the first row winning for each.</summary>
public sealed record AmbienceBedTable(IReadOnlyDictionary<string, AmbienceBed> Fields, IReadOnlyDictionary<int, AmbienceBed> Maps)
{
    /// <summary>Field <paramref name="field"/>'s bed: its own row, else the first of <paramref name="mapIds"/> (the
    /// map ids <c>MapData.bin</c> gives the field, lowest first) that has a row, else null. That the game would pick
    /// the same row for a field with several map ids is [NEEDS VERIFICATION].</summary>
    public AmbienceBed? For(string field, IEnumerable<int> mapIds)
    {
        ArgumentNullException.ThrowIfNull(mapIds);
        if (Fields.TryGetValue(field, out var own))
        {
            return own;
        }
        return mapIds.Select(m => Maps.GetValueOrDefault(m)).FirstOrDefault(b => b is not null) is { } byMap
            ? byMap with { Key = AmbienceBeds.ByMap }
            : null;
    }
}

/// <summary>The per-map ambience bed of <c>COMMON/init/data/resrcSndEnv.bin</c> (#2261,
/// docs/findings/field-ambient-sounds-static.md): <c>RSND</c>, the row count at <c>+4</c>, then 0x98-byte rows from
/// <c>+0x10</c>. A row: a map id at <c>+0</c> (-1 for none; for 339 rows <c>MapData.bin</c> gives that map the row's
/// field), the map's area and number as two <c>u16</c>s at <c>+0xc</c> (<c>f_&lt;area&gt;_&lt;number&gt;</c>),
/// the snapshot name at <c>+0x18</c>, four (flag, cue) pairs of <c>i32</c>s at <c>+0x58</c> (-1 for none). The cue ids
/// are loops of <c>COMMON/sound/system.acb</c> (the rows use 600 to 657; the sheet's 670 to 673 loops get a kind too), read with <c>tools/Metaphor.BgmCues</c>; the kinds are
/// our own grouping of their names, which stay out of git. Which key the game looks the row up by
/// (<c>SndSetEnvByMapID</c> hands two <c>u16</c>s to code the disassembler can't read), and that the first pair
/// whose flag is set plays, a -1 flag being the fallback, are [NEEDS VERIFICATION]. On game build 548ddc95… (Steam
/// build 18330018).</summary>
public static class AmbienceBeds
{
    /// <summary>Where the table is in the archive.</summary>
    public const string Path = "COMMON/init/data/resrcSndEnv.bin";

    /// <summary>A row's size.</summary>
    public const int RowSize = 0x98;

    /// <summary>The bed was found by the field name at <c>+0xc</c>.</summary>
    public const string ByField = "field";

    /// <summary>The bed was found by a map id at <c>+0</c>.</summary>
    public const string ByMap = "map";

    /// <summary>A cue that is none of the known kinds.</summary>
    public const string Other = "other";

    private const int First = 0x10;
    private const int CountAt = 4;
    private const int MapIdAt = 0;
    private const int MapAt = 0xc;
    private const int NameAt = 0x18;
    private const int NameSize = 0x40;
    private const int CuesAt = 0x58;
    private const int Pairs = 4;
    private const string Snapshot = "Snapshot_Field_";

    // Our kinds of the bed cues, by id; the open-air ones first.
    private static readonly (string Kind, int[] Cues)[] Groups =
    [
        ("wind", [600, 641]),
        ("desert", [609, 642, 643]),
        ("forest", [611, 619, 640, 644]),
        ("mountain", [607, 645]),
        ("island", [620, 630]),
        ("sea", [646, 649]),
        ("water", [648]),
        ("crowd", [610, 624, 625, 627, 652]),
        ("bell", [628, 629, 608]),
        ("sky", [650]),
        ("fire", [632]),
        ("weather", [670, 671, 672, 673]),
        ("indoor", [613, 623, 631, 657]),
        ("indoor-crowd", [633, 634, 635]),
        ("hall", [614]),
        ("vehicle", [617, 618, 653, 654, 655]),
        ("cave", [601, 602, 612, 616, 626, 636, 637]),
        ("ruins", [604, 615, 621, 638]),
        ("waterway", [622]),
        ("swamp", [605]),
        ("volcano", [606]),
        ("dungeon", [603, 639, 647, 656]),
    ];

    private static readonly Dictionary<int, string> Kinds =
        Groups.SelectMany(g => g.Cues.Select(c => (Cue: c, g.Kind))).ToDictionary(g => g.Cue, g => g.Kind);

    private static readonly HashSet<string> Outdoors =
        new(["wind", "desert", "forest", "mountain", "island", "sea", "water", "crowd", "bell", "sky", "weather"], StringComparer.Ordinal);

    /// <summary>Our kind of bed cue <paramref name="cue"/>, or <see cref="Other"/>.</summary>
    public static string Kind(int cue) => Kinds.GetValueOrDefault(cue, Other);

    /// <summary>Whether bed kind <paramref name="kind"/> sounds outdoors. The <c>bell</c> kind covers a bell over a
    /// crowd and over a room alike, so it counts as outdoors; the field's reverb tells them apart.</summary>
    public static bool OpenAir(string kind) => Outdoors.Contains(kind);

    /// <summary>The table's beds by field name and by map id, or null when the bytes aren't the table.</summary>
    public static AmbienceBedTable? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < First || !bytes[..4].SequenceEqual("RSND"u8))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[CountAt..]);
        if (count > (uint)(bytes.Length - First) / RowSize)
        {
            return null;
        }
        var beds = new Dictionary<string, AmbienceBed>(StringComparer.Ordinal);
        var maps = new Dictionary<int, AmbienceBed>();
        for (var i = 0; i < (int)count; i++)
        {
            var row = bytes.Slice(First + (i * RowSize), RowSize);
            var field = MapIconPoints.FieldName(BinaryPrimitives.ReadUInt16LittleEndian(row[MapAt..]),
                BinaryPrimitives.ReadUInt16LittleEndian(row[(MapAt + 2)..]));
            var name = row.Slice(NameAt, NameSize);
            var end = name.IndexOf((byte)0);
            var snapshot = Encoding.ASCII.GetString(end < 0 ? name : name[..end]);
            var cues = new List<BedCue>();
            for (var p = 0; p < Pairs; p++)
            {
                var flag = BinaryPrimitives.ReadInt32LittleEndian(row[(CuesAt + (p * 8))..]);
                var cue = BinaryPrimitives.ReadInt32LittleEndian(row[(CuesAt + (p * 8) + 4)..]);
                if (cue >= 0)
                {
                    cues.Add(new(flag < 0 ? null : flag, cue, Kind(cue)));
                }
            }
            var reverb = snapshot.StartsWith(Snapshot, StringComparison.Ordinal) ? snapshot[Snapshot.Length..] : snapshot;
            var bed = new AmbienceBed(reverb.ToLowerInvariant(), cues);
            beds.TryAdd(field, bed);
            if (BinaryPrimitives.ReadInt32LittleEndian(row[MapIdAt..]) is var map and >= 0)
            {
                maps.TryAdd(map, bed);
            }
        }
        return new(beds, maps);
    }
}
