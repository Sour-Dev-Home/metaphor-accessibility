using System.Numerics;
using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>A field's ladders (#2345): the one ladder table's rows, joined to the scene entry whose instance number is the
/// row's id, with the field's <c>in_</c> and <c>out_</c> volumes beside it as its ends
/// (docs/findings/ladders-join-the-warship-decks-static.md). Made-up bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class LadderTableTests
{
    // A .ladtbl: LADTBL, the count at +0x8, then 0x34-byte rows with the field at +0x0 and +0x4, the id at +0x8 and the
    // two flags at +0xc and +0xe.
    private static byte[] Table(params LadderRow[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * LadderTable.RowSize)];
        "LADTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * LadderTable.RowSize);
            BitConverter.GetBytes(rows[i].A).CopyTo(bytes, at);
            BitConverter.GetBytes(rows[i].B).CopyTo(bytes, at + 4);
            BitConverter.GetBytes(rows[i].Id).CopyTo(bytes, at + 8);
            BitConverter.GetBytes((ushort)(rows[i].Flag ?? 0xffff)).CopyTo(bytes, at + 0xc);
            BitConverter.GetBytes((ushort)(rows[i].Until ?? 0xffff)).CopyTo(bytes, at + 0xe);
            bytes[at + 0x12] = rows[i].On ? (byte)1 : (byte)0;
        }
        return bytes;
    }

    [Fact]
    public void ARowGivesItsFieldIdAndFlagsAndABlankRowIsLeftOut()
    {
        var warship = new LadderRow(156, 5, 10, null, 0x2e04);
        var waits = new LadderRow(155, 5, 3, 0x2d5a, null);
        var off = new LadderRow(30, 1, 30, null, null, On: false);

        Assert.Equal([warship, waits, off], LadderTable.Parse(Table(warship, default, waits, off)));
    }

    [Fact]
    public void AnotherMagicOrACountPastTheEndIsNoTable()
    {
        var bytes = Table(new LadderRow(1, 1, 1, null, null));
        bytes[8] = 2;

        Assert.Null(LadderTable.Parse(bytes));
        Assert.Null(LadderTable.Parse("ACTTBL\0\0\0\0\0\0\0\0\0\0"u8));
    }

    // Map 215's ladder 10: the scene entry with instance 10 stands between in_3 below and out_4 above, and the other
    // field's row with the same id is not this field's.
    [Fact]
    public void ALadderTakesItsFieldsRowItsSceneEntryAndTheEndVolumesBesideIt()
    {
        var files = new Dictionary<string, byte[]>
        {
            [LadderTable.Path] = Table(new LadderRow(156, 2, 10, 0x10, null), new LadderRow(156, 5, 10, null, 0x2e04),
                new LadderRow(156, 5, 11, null, null)),
            [DoorPlaces.ScenePath(156, 5)] = DoorPlacesTests.Scene([], (9, 10, new Vector3(10952, -574, -285))),
            [FieldExits.HitPath(156, 5)] = FieldGeometryTests.Layout("COL",
                ("in_3", new Vector3(10912, -574, -284), 0, new Vector3(200)),
                ("out_4", new Vector3(11033, -191, -285), 0, new Vector3(200)),
                ("e_6", new Vector3(10953, -191, -285), 0, new Vector3(200))),
        };

        var field = FieldGeometryBuilder.Build(156, 5, path => files.GetValueOrDefault(path), null);

        var ladder = Assert.Single(field.Ladders!);
        Assert.Equal((10, new Vector3(10952, -574, -285), null, 0x2e04), (ladder.Id, ladder.At, ladder.Flag, ladder.Until));
        Assert.Equal((new Vector3(10912, -574, -284), new Vector3(11033, -191, -285)), (ladder.Bottom, ladder.Top));
        using var json = JsonDocument.Parse(WorldModel.WriteField(field));
        var row = Assert.Single(json.RootElement.GetProperty("fields")[0].GetProperty("ladders").EnumerateArray());
        Assert.Equal(("0x2e04", JsonValueKind.Null), (row.GetProperty("until").GetString(), row.GetProperty("flag").ValueKind));
        Assert.Equal(11033, row.GetProperty("top")[0].GetSingle());
    }

    // An end volume past the ladder's reach, or one whose name only starts like one, is another thing's.
    [Fact]
    public void ALadderWithNoEndVolumesBesideItHasNoEnds()
    {
        Volume End(string name, float x) => new(name, null, null, null, null, new(x, 0, 5), new(200), 0, 1, null);
        var ladder = Assert.Single(LadderTable.Ladders(156, 2, [new LadderRow(156, 2, 10, null, null)],
            new Dictionary<int, SceneEntry> { [10] = new(9, 210, 10, new(5, 0, 5)) },
            [End("in_1", 5 + LadderTable.Reach + 1), End("out_1", 5 - LadderTable.Reach - 1), End("out_door", 5)], _ => 3));

        Assert.Equal((null, null, 3, null), (ladder.Bottom, ladder.Top, ladder.Area, ladder.TopArea));
    }

    // An end volume the walk map put in no area takes the area at its own place.
    [Fact]
    public void AnEndWithNoAreaTakesTheAreaAtItsPlace()
    {
        var ladder = Assert.Single(LadderTable.Ladders(156, 5, [new LadderRow(156, 5, 10, null, null)],
            new Dictionary<int, SceneEntry> { [10] = new(9, 210, 10, Vector3.Zero) },
            [new("in_1", null, null, null, null, new(10, 0, 0), new(200), 0, null, null),
             new("out_1", null, null, null, null, new(-10, 400, 0), new(200), 0, null, null)], p => p.Y > 0 ? 2 : 1));

        Assert.Equal((1, 2), (ladder.Area, ladder.TopArea));
    }

    // Map 187 (#2369): ladder 3 (a short model, its row waiting for 0x2d5a) goes down from the lower level into the
    // cistern; ladder 4 (a long model) has no row and climbs from the cistern to the upper level. Neither has end volumes,
    // so both take their model's nodes. Entry 7 is no ladder.
    [Fact]
    public void ALadderModelWithNoRowIsAlwaysOnAndEveryLadderTakesItsModelsEnds()
    {
        var entries = new Dictionary<int, SceneEntry>
        {
            [3] = new(6, 326, 3, new(6348, -1450, 5115)),
            [4] = new(6, 327, 4, new(6350, -1440, 10823)),
            [7] = new(6, 622, 7, new(0, 0, 0)),
        };
        (Vector3, Vector3)? Ends(SceneEntry e) => e.Model switch
        {
            326 => (Vector3.Zero, new(42, 800, -7)),
            327 => (Vector3.Zero, new(42, 1920, -7)),
            _ => null,
        };

        var ladders = LadderTable.Ladders(155, 5, [new LadderRow(155, 5, 3, 0x2d5a, null)], entries, [],
            p => p.Y > 0 ? 1 : p.Y > -1000 ? 0 : 3, Ends);

        Assert.Equal(
            [new Ladder(3, new(6348, -1450, 5115), new(6348, -1450, 5115), new(6390, -650, 5108), 3, 0, 0x2d5a, null),
             new Ladder(4, new(6350, -1440, 10823), new(6350, -1440, 10823), new(6392, 480, 10816), 3, 1, null, null)],
            ladders);
    }

    // A turned entry turns its model's node offsets with it: half a turn about the vertical puts the top behind.
    [Fact]
    public void ATurnedLadderTurnsItsModelsEnds()
    {
        var turned = new SceneEntry(6, 327, 4, new(100, 0, 100), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI));

        var ladder = Assert.Single(LadderTable.Ladders(155, 5, [], new Dictionary<int, SceneEntry> { [4] = turned }, [],
            _ => 0, _ => (Vector3.Zero, new Vector3(42, 1920, -7))));

        Assert.Equal(58, ladder.Top!.Value.X, 0.01f);
        Assert.Equal(107, ladder.Top!.Value.Z, 0.01f);
    }

    // vf7 matches a row by id alone: an entry whose id another field's row holds isn't taken as a ladder with no row.
    [Fact]
    public void ALadderModelWhoseIdAnyRowHoldsIsNotTakenWithoutItsRow() =>
        Assert.Empty(LadderTable.Ladders(155, 5, [new LadderRow(156, 5, 10, null, 0x2e04)],
            new Dictionary<int, SceneEntry> { [10] = new(6, 327, 10, Vector3.Zero) }, [], _ => 0,
            _ => (Vector3.Zero, new Vector3(0, 1920, 0))));

    // The builder reads an entry's model file for its nodes once, never taking a door's entry (the same model here)
    // as a ladder, and writes the ladder with no row.
    [Fact]
    public void TheWorldModelWritesALadderWithNoRowFromItsModelFile()
    {
        var files = new Dictionary<string, byte[]>
        {
            [LadderTable.Path] = Table(new LadderRow(156, 5, 10, null, 0x2e04)),
            [DoorPlaces.ScenePath(155, 5)] = DoorPlacesTests.Scene([], (6, 4, new Vector3(6350, -1440, 10823)),
                (6, 1, new Vector3(6350, -650, -1150))),
            [LadderModel.Path(6, 222)] = LadderModelTests.Model(("ladder_top", new(42, 1920, -7)),
                ("ladder_bottom", Vector3.Zero)),
            [FieldGeometryBuilder.DoorPath(155, 5)] = FieldGeometryTests.Doors((1, "door_0001", null)),
        };
        var read = new List<string>();

        var field = FieldGeometryBuilder.Build(155, 5, path =>
        {
            read.Add(path);
            return files.GetValueOrDefault(path);
        }, null);

        var ladder = Assert.Single(field.Ladders!);
        Assert.Equal((4, (int?)null, (int?)null, true, new Vector3(6392, 480, 10816)),
            (ladder.Id, ladder.Flag, ladder.Until, ladder.On, ladder.Top));
        Assert.Equal(1, read.Count(p => p == LadderModel.Path(6, 222)));
        using var json = JsonDocument.Parse(WorldModel.WriteField(field));
        var row = Assert.Single(json.RootElement.GetProperty("fields")[0].GetProperty("ladders").EnumerateArray());
        Assert.Equal((4, JsonValueKind.Null), (row.GetProperty("id").GetInt32(), row.GetProperty("flag").ValueKind));
    }

    [Fact]
    public void AFieldWithNoLadderRowsHasNoListSoItsFileIsUnchanged() =>
        Assert.DoesNotContain("ladders",
            WorldModel.WriteField(FieldGeometryBuilder.Build(1, 1, path => path == LadderTable.Path
                ? Table(new LadderRow(156, 5, 10, null, null)) : null, null)), StringComparison.Ordinal);
}
