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

    internal static byte[] Table(int unused, params (string Volume, string Function)[] rows) =>
        Table(unused, [.. rows.Select(row => (row.Volume, row.Function, 0xffff, 0xffff))]);

    // A row's flags: the one that must be on at +0x30 and the one its firing sets at +0x32; 0xffff is none.
    internal static byte[] Table(int unused, params (string Volume, string Function, int Requires, int Done)[] rows)
    {
        var bytes = new byte[0x10 + ((rows.Length + unused) * FieldExits.RowSize)];
        "HITTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length + unused).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * FieldExits.RowSize);
            bytes.AsSpan(at + 0x20, 0x20).Fill(0xff);
            BitConverter.GetBytes((ushort)rows[i].Requires).CopyTo(bytes, at + 0x30);
            BitConverter.GetBytes((ushort)rows[i].Done).CopyTo(bytes, at + 0x32);
            Encoding.ASCII.GetBytes(rows[i].Volume).CopyTo(bytes, at + 0x40);
            Encoding.ASCII.GetBytes(rows[i].Function).CopyTo(bytes, at + 0x60);
        }
        return bytes;
    }

    private static FieldExit Exit(string volume, float x, float z, int map, int? requires = null, int? done = null) =>
        new(volume, x, 0, z, new(map, 0), requires, done);

    private static readonly HashSet<int> On = [0x1168, 0x2928];

    private static bool? Flag(int flag) => flag == 0x9999 ? null : On.Contains(flag);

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
        Assert.Equal(new HitRow("c002", null, null), table["collision_002"]);
    }

    [Fact]
    public void TheTableGivesTheFlagEachVolumeNeedsAndTheOneItSets()
    {
        // f_0001_001's Col_e02_002_001: needs 0x1168 on, sets 0x1929 when it fires.
        var table = FieldExits.ParseTable(Table(0, ("collision_e02_002_001", "Col_e02_002_001", 0x1168, 0x1929)));

        Assert.Equal(new HitRow("Col_e02_002_001", 0x1168, 0x1929), table!["collision_e02_002_001"]);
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
            new Dictionary<string, HitRow> { ["collision_000"] = new("c000", null, null), ["collision_002"] = new("c002", null, 0x292e) },
            new Dictionary<string, MapCall> { ["c002"] = new(151, 0), ["c009"] = new(1, 1) });

        Assert.Equal([new FieldExit("collision_002", 9409, 2300, -19199, new(151, 0), null, 0x292e)], exits);
    }

    [Fact]
    public void AnExitIsOpenWhileItsNeededFlagIsOnAndItsDoneFlagOff()
    {
        Assert.True(FieldExits.IsOpen(Exit("free", 0, 0, 1), Flag));
        Assert.True(FieldExits.IsOpen(Exit("ready", 0, 0, 1, requires: 0x1168, done: 0x1929), Flag));
        Assert.False(FieldExits.IsOpen(Exit("locked", 0, 0, 1, requires: 0x1169), Flag));
        Assert.False(FieldExits.IsOpen(Exit("used", 0, 0, 1, done: 0x2928), Flag));
        // An unread flag doesn't close the exit.
        Assert.True(FieldExits.IsOpen(Exit("unread", 0, 0, 1, requires: 0x9999, done: 0x9999), Flag));
    }

    [Fact]
    public void ALockedOrUsedExitIsNotAWayOnSoTheOpenOneLeads()
    {
        var exits = new[] { Exit("locked", 1, 0, 2, requires: 0x1169), Exit("used", 2, 0, 3, done: 0x2928), Exit("open", 50, 0, 4) };

        Assert.Equal("open", FieldExits.LeadingOn(exits, 151, 0, 0, Flag)?.Volume);
        Assert.Null(FieldExits.LeadingOn(exits.Take(2), 151, 0, 0, Flag));
    }

    [Fact]
    public void AmongExitsToDifferentMapsTheOneToTheObjectivesFieldLeadsOn()
    {
        var exits = new[] { Exit("near", 10, 0, 2), Exit("toward", 90, 0, 3), Exit("toward-far", 500, 0, 3) };

        Assert.Equal("toward", FieldExits.LeadingOn(exits, 151, 0, 0, Flag, map => map == 3)?.Volume);
        Assert.Null(FieldExits.LeadingOn(exits, 151, 0, 0, Flag, map => map == 9));
    }

    [Fact]
    public void TheLogMarksEachExitsFlagsAndWhetherItIsOpen()
    {
        Assert.Equal("c001->1/0@(5,0,6)[done 0x2928=1 shut] e->1/0@(5,0,6)[need 0x1168=1 done 0x9999=? open] f->1/0@(5,0,6)",
            FieldExits.Describe([Exit("c001", 5, 6, 1, done: 0x2928), Exit("e", 5, 6, 1, 0x1168, 0x9999), Exit("f", 5, 6, 1)], Flag));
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
    public void AnExitThroughASharedFunctionCountsOnlyTowardTheObjective()
    {
        // #2023: f_0151_008's only exit, w_1, is the way back to map 145.
        var back = Exit("w_1", 10, 0, 145) with { Shared = true };

        Assert.Null(FieldExits.LeadingOn([back], 146, 0, 0));
        Assert.Equal("w_1", FieldExits.LeadingOn([back], 146, 0, 0, toward: map => map == 145)?.Volume);
        Assert.Equal("on", FieldExits.LeadingOn([back, Exit("on", 99, 0, 1)], 146, 0, 0)?.Volume);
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

    // A volume's box is its size times its scale, turned (#2526): positive from +x toward -z.
    [Fact]
    public void AVolumesBoxIsItsSizeTimesItsScaleAndTurnsWithIt()
    {
        var bytes = Hits(("wide", 100, 0, 100));
        foreach (var (at, value) in new[] { (0x54, 90f), (0x5c, 2f), (0x60, 3f), (0x68, 500f), (0x6c, 10f) })
        {
            BitConverter.GetBytes(value).CopyTo(bytes, 0x10 + at);
        }

        var box = FieldExits.ParseBoxes(bytes)["wide"];

        Assert.Equal(new ExitBox(1000, 30, 90), box);
        Assert.Equal(0, box.DistanceTo(0, 499), 3);
        Assert.Equal(485, box.DistanceTo(500, 0), 3);
        Assert.Equal(0, new ExitBox(1000, 30, 45).DistanceTo(300, -300), 3);
        Assert.Empty(FieldExits.ParseBoxes([]));
    }

    [Fact]
    public void TheSourceReadsExitsThatLoadTheirMapThroughTheScriptsOwnFunctions()
    {
        // #2023: as f_0153_002's w_1 and w_2 (through a wrapper that passes the map on) and f_0001_003's collision_003
        // (through a helper that names it).
        var files = new Dictionary<string, byte[]>
        {
            [FieldExits.HitPath(150, 1)] = Hits(("w_2", 1, 2, 3), ("collision_003", 4, 5, 6)),
            [FieldExits.TablePath(150, 1)] = Table(1, ("w_2", "w_2"), ("collision_003", "ToDungeon")),
            [FieldExits.ScriptPath(150, 1)] = SquirrelMapCallsTests.Script(new("main", [], [],
                SquirrelMapCallsTests.Wrapper("DNG_G_callfield", "Func_CallField_MapID"),
                SquirrelMapCallsTests.Exit("w_2", 158, 0, "DNG_G_callfield"),
                new SquirrelMapCallsTests.Function("ToDungeon", ["ToDungeon_OK"],
                    [(0, SquirrelMapCallsTests.PrepCallK), (1, SquirrelMapCallsTests.Call)]),
                SquirrelMapCallsTests.Exit("ToDungeon_OK", 157, 0))),
        };
        var source = new FieldExitSource((path, _) => files.GetValueOrDefault(path), _ => { }, load => Task.FromResult(load()));

        Assert.Equal([new FieldExit("w_2", 1, 2, 3, new(158, 0), Shared: true), new FieldExit("collision_003", 4, 5, 6, new(157, 0), Shared: true)],
            source.For(150, 1));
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
