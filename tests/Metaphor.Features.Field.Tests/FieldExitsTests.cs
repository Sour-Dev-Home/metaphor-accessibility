using System.Text;

namespace Metaphor.Features.Field.Tests;

/// <summary>A field's script-hit exits (#1215, docs/findings/field-script-hit-exits-name-their-destination-static.md):
/// the collision layout's volumes, the table of their script functions, and the script's map calls. Made-up bytes
/// only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class FieldExitsTests
{
    internal static byte[] Hits(params (string Name, float X, float Y, float Z)[] hits)
    {
        var bytes = new byte[0x10 + (hits.Length * FieldExits.HitSize)];
        "COL\0"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(2).CopyTo(bytes, 4);
        BitConverter.GetBytes(hits.Length).CopyTo(bytes, 0xc);
        for (var i = 0; i < hits.Length; i++)
        {
            var at = 0x10 + (i * FieldExits.HitSize);
            BitConverter.GetBytes(i).CopyTo(bytes, at);
            Encoding.ASCII.GetBytes(hits[i].Name).CopyTo(bytes, at + 4);
            BitConverter.GetBytes(hits[i].X).CopyTo(bytes, at + 0x44);
            BitConverter.GetBytes(hits[i].Y).CopyTo(bytes, at + 0x48);
            BitConverter.GetBytes(hits[i].Z).CopyTo(bytes, at + 0x4c);
            BitConverter.GetBytes(1f).CopyTo(bytes, at + 0x5c);
        }
        return bytes;
    }

    internal static byte[] Table(int unused, params (string Volume, string Function)[] rows)
    {
        var bytes = new byte[0x10 + ((rows.Length + unused) * FieldExits.RowSize)];
        "HITTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length + unused).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * FieldExits.RowSize);
            bytes.AsSpan(at + 0x20, 0x20).Fill(0xff);
            Encoding.ASCII.GetBytes(rows[i].Volume).CopyTo(bytes, at + 0x40);
            Encoding.ASCII.GetBytes(rows[i].Function).CopyTo(bytes, at + 0x60);
        }
        return bytes;
    }

    private static FieldExit Exit(string volume, float x, float z, int map) => new(volume, x, 0, z, new(map, 0));

    [Fact]
    public void EachVolumeGivesItsNameAndCentre()
    {
        var hits = FieldExits.ParseHits(Hits(("collision_000", 1, 2, 3), ("collision_002", 9409, 2299.6f, -19198.8f)));

        Assert.Equal([("collision_000", 1f, 2f, 3f), ("collision_002", 9409f, 2299.6f, -19198.8f)], hits);
    }

    [Fact]
    public void BytesThatAreNotAVolumeFileAreNull()
    {
        var hits = Hits(("collision_000", 1, 2, 3));
        var cut = Hits(("collision_000", 1, 2, 3)).AsSpan(0, 0x20);

        Assert.Null(FieldExits.ParseHits(cut));
        hits[0] = (byte)'X';
        Assert.Null(FieldExits.ParseHits(hits));
        Assert.Null(FieldExits.ParseHits([]));
    }

    [Fact]
    public void TheTableNamesEachVolumesFunctionAndSkipsUnusedRows()
    {
        var table = FieldExits.ParseTable(Table(3, ("collision_000", "c000"), ("collision_002", "c002")));

        Assert.NotNull(table);
        Assert.Equal(2, table.Count);
        Assert.Equal("c002", table["collision_002"]);
    }

    [Fact]
    public void BytesThatAreNotATableAreNull()
    {
        var table = Table(0, ("collision_000", "c000"));

        Assert.Null(FieldExits.ParseTable(table.AsSpan(0, 0x40)));
        Assert.Null(FieldExits.ParseTable(Hits(("collision_000", 1, 2, 3))));
    }

    [Fact]
    public void OnlyVolumesWhoseFunctionLoadsAMapAreExits()
    {
        var exits = FieldExits.Join(
            [("collision_000", 26797, 500, -13104), ("collision_002", 9409, 2300, -19199), ("collision_009", 0, 0, 0)],
            new Dictionary<string, string> { ["collision_000"] = "c000", ["collision_002"] = "c002" },
            new Dictionary<string, MapCall> { ["c002"] = new(151, 0), ["c009"] = new(1, 1) });

        Assert.Equal([new FieldExit("collision_002", 9409, 2300, -19199, new(151, 0))], exits);
    }

    [Fact]
    public void TheOneExitLeadsOn()
    {
        Assert.Equal("collision_002", FieldExits.LeadingOn([Exit("collision_002", 9409, -19199, 151)], 137, 24272, -13257)?.Volume);
    }

    [Fact]
    public void ExitsToOneMapGiveTheNearest()
    {
        var exits = new[] { Exit("far", 1000, 0, 1), Exit("near", 10, 0, 1) };

        Assert.Equal("near", FieldExits.LeadingOn(exits, 151, 0, 0)?.Volume);
    }

    [Fact]
    public void ExitsToDifferentMapsGiveNoneSinceWhichLeadsOnIsUnknown()
    {
        Assert.Null(FieldExits.LeadingOn([Exit("a", 10, 0, 1), Exit("b", 20, 0, 2)], 151, 0, 0));
    }

    [Fact]
    public void AnExitBackIntoTheSameMapIsNotAWayOn()
    {
        Assert.Null(FieldExits.LeadingOn([Exit("warp", 10, 0, 151)], 151, 0, 0));
        Assert.Equal("on", FieldExits.LeadingOn([Exit("warp", 10, 0, 151), Exit("on", 99, 0, 1)], 151, 0, 0)?.Volume);
    }

    [Fact]
    public void TheLogListsEachExitAndItsDestination()
    {
        Assert.Equal("collision_002->151/0@(9409,2300,-19199)",
            FieldExits.Describe([new FieldExit("collision_002", 9409, 2299.6f, -19198.8f, new(151, 0))]));
        Assert.Equal("none", FieldExits.Describe([]));
    }

    [Fact]
    public void TheSourceJoinsTheThreeFilesOfAField()
    {
        var files = new Dictionary<string, byte[]>
        {
            [FieldExits.HitPath(150, 1)] = Hits(("collision_000", 1, 2, 3), ("collision_002", 9409, 2300, -19199)),
            [FieldExits.TablePath(150, 1)] = Table(1, ("collision_000", "c000"), ("collision_002", "c002")),
            [FieldExits.ScriptPath(150, 1)] = SquirrelMapCallsTests.Script(new("main", [], [],
                new SquirrelMapCallsTests.Function("c000", [], []), SquirrelMapCallsTests.Exit("c002", 151, 0))),
        };
        var log = new List<string>();
        var source = new FieldExitSource((path, _) => files.GetValueOrDefault(path), log.Add,
            load => Task.FromResult(load()));

        var exits = source.For(150, 1);

        Assert.Equal([new FieldExit("collision_002", 9409, 2300, -19199, new(151, 0))], exits);
        Assert.StartsWith("objective: f_0150_001: 1 exits collision_002->151/0@(9409,2300,-19199)", Assert.Single(log));
        Assert.Equal("COMMON/field/source/script/collision/f_0150_001.cnut", FieldExits.ScriptPath(150, 1));
        Assert.Equal("COMMON/field/source/layout/collision/f_0150_001.hittbl", FieldExits.TablePath(150, 1));
    }

    [Fact]
    public void AFieldWithoutTheFilesHasNoExitsAndABrokenOneIsNull()
    {
        var log = new List<string>();
        var none = new FieldExitSource((_, _) => null, log.Add, load => Task.FromResult(load()));
        var broken = new FieldExitSource((_, _) => [1, 2, 3], log.Add, load => Task.FromResult(load()));
        var throwing = new FieldExitSource((_, _) => throw new IOException(), log.Add, load => Task.FromResult(load()));

        Assert.Empty(none.For(150, 1)!);
        Assert.Null(broken.For(150, 1));
        Assert.Null(throwing.For(150, 1));
        Assert.Equal(["objective: f_0150_001: 0 exits (no file)", "objective: f_0150_001: exits unreadable (hit table script)",
            "objective: f_0150_001: can't read the exits: IOException"], log);
    }
}
