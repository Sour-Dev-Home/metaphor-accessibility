using System.Numerics;
using System.Text;
using Metaphor.Core.Messages;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The interactables part of the field geometry tool (#1619 item 2,
/// docs/findings/field-items-chapter1-static.md): the gather table, the join to each field's layouts, the JSON and the
/// trail check. Made-up bytes and log lines only, never the game's files or a session's log.</summary>
[Trait("Category", "Unit")]
public sealed class InteractablesTests
{
    private const string Hash = "00112233445566778899AABBCCDDEEFF";

    // A gather table: each row's field, point, access byte, item (0xffff none), count, flags and label (null: the
    // empty string's MD5).
    private static byte[] Gathers(params (int A, int B, int Point, bool Access, int Item, int Count, int FlagA,
        string? Label)[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * GatherTable.RowSize)];
        "GPSTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * GatherTable.RowSize);
            var r = rows[i];
            bytes[at] = 1;
            bytes[at + 1] = (byte)(r.Access ? 1 : 0);
            BitConverter.GetBytes((ushort)r.A).CopyTo(bytes, at + 4);
            BitConverter.GetBytes((ushort)r.B).CopyTo(bytes, at + 6);
            BitConverter.GetBytes((ushort)r.Point).CopyTo(bytes, at + 8);
            BitConverter.GetBytes((ushort)r.Item).CopyTo(bytes, at + 0xa);
            BitConverter.GetBytes(-1).CopyTo(bytes, at + 0xc);
            BitConverter.GetBytes((ushort)r.Count).CopyTo(bytes, at + 0x10);
            BitConverter.GetBytes((ushort)r.FlagA).CopyTo(bytes, at + 0x16);
            BitConverter.GetBytes((ushort)0xffff).CopyTo(bytes, at + 0x18);
            Convert.FromHexString(r.Label ?? "D41D8CD98F00B204E9800998ECF8427E").CopyTo(bytes, at + 0x1c);
        }
        return bytes;
    }

    private static byte[] Layout(string magic, params (string Name, Vector3 At)[] records) =>
        FieldGeometryTests.Layout(magic, [.. records.Select(r => (r.Name, r.At, 0f, Vector3.Zero))]);

    // A .hittbl with one row: label hash at +0x0, volume name at +0x40 (docs/findings/field-examine-points-name-things-to-examine.md).
    internal static byte[] HitTable(string volume, string label)
    {
        var bytes = new byte[0x10 + 0x80];
        "HITTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(1).CopyTo(bytes, 0x8);
        Convert.FromHexString(label).CopyTo(bytes, 0x10);
        Encoding.ASCII.GetBytes(volume).CopyTo(bytes, 0x10 + 0x40);
        return bytes;
    }

    private static readonly GatherRow Herb = new(4, 150, 2, 1, false, 0x4001, 3, null, null, null);

    [Fact]
    public void GatherRowsKeepTheirIndexAsTheBitAndSkipUnusedRows()
    {
        var rows = GatherTable.Parse(Gathers(
            (0, 0, 0, false, 0, 0, 0xffff, null),
            (11, 7, 0, true, 0x50af, 1, 0x2116, Hash),
            (16, 1, 27, true, 0xffff, 0, 0x1cba, null)))!;

        Assert.Equal(
        [
            new GatherRow(1, 11, 7, 0, true, 0x50af, 1, 0x2116, null, Hash),
            new GatherRow(2, 16, 1, 27, true, null, 0, 0x1cba, null, null),
        ], rows);
    }

    [Fact]
    public void AnAllZeroLabelIsNoLabel()
    {
        var rows = GatherTable.Parse(Gathers((150, 4, 0, false, 0x4001, 1, 0xffff, new string('0', 32))))!;

        Assert.Null(Assert.Single(rows).Label);
    }

    [Fact]
    public void GatherTableRefusesAnotherMagicOrACountPastTheEnd()
    {
        var bytes = Gathers((150, 4, 0, false, 0x4001, 1, 0xffff, null));
        var wrong = (byte[])bytes.Clone();
        "OBJTBL"u8.ToArray().CopyTo(wrong, 0);
        BitConverter.GetBytes(2).CopyTo(bytes, 8);

        Assert.Null(GatherTable.Parse(wrong));
        Assert.Null(GatherTable.Parse(bytes));
    }

    [Fact]
    public void APickupJoinsItsRowByRecordIdNotByOrder()
    {
        // The only gather point's record id is 1, as f_0001_002's Gold Beetle is.
        var gps = Layout("GPS", ("gather_pos_001", new(1, 2, 3)));
        BitConverter.GetBytes(1).CopyTo(gps, 0x10);
        var files = new Dictionary<string, byte[]> { [InteractablesBuilder.GatherPath(150, 2)] = gps };
        GatherRow[] rows = [Herb with { Point = 0, Bit = 3 }, Herb];

        var field = InteractablesBuilder.Build(150, 2, files.GetValueOrDefault, rows,
            id => id == 0x4001 ? Hash : null, pointLabels: null);

        var pickup = Assert.Single(field.Pickups);
        Assert.Equal((1, "gather_pos_001", 4, Hash), (pickup.Point, pickup.Name, pickup.Row?.Bit, pickup.ItemLabel));
    }

    [Fact]
    public void APickupNoRowNamesHasNoBitOrItem()
    {
        var files = new Dictionary<string, byte[]>
        {
            [InteractablesBuilder.GatherPath(150, 2)] = Layout("GPS", ("gather_pos_000", Vector3.Zero)),
        };

        var field = InteractablesBuilder.Build(150, 2, files.GetValueOrDefault, [Herb with { A = 151 }], _ => Hash, null);

        Assert.Null(Assert.Single(field.Pickups).Row);
        Assert.Null(field.Pickups[0].ItemLabel);
    }

    [Fact]
    public void ChestsObjectsAndGimmicksComeFromTheirLayoutsAndExaminesFromTheHitTable()
    {
        var files = new Dictionary<string, byte[]>
        {
            [InteractablesBuilder.ChestPath(150, 2)] = Layout("TBX", ("tbox_000", new(1, 0, 1))),
            [InteractablesBuilder.ObjectPath(150, 2)] = Layout("OBJ", ("obj_000", new(2, 0, 2)), ("obj_001", new(3, 0, 3))),
            [InteractablesBuilder.GimmickPath(150, 2)] = Layout("GMK", ("snd", new(4, 0, 4))),
            [FieldExits.HitPath(150, 2)] = Layout("COL", ("collision_014", new(388, 0, 1220))),
            [FieldExits.TablePath(150, 2)] = HitTable("collision_014", Hash),
        };
        var points = InteractablesBuilder.PointLabels("@AccessPointName_Test\n{\nCrate\n}\n");

        var field = InteractablesBuilder.Build(150, 2, files.GetValueOrDefault, null, null, points);
        var other = InteractablesBuilder.Build(150, 2, files.GetValueOrDefault, null, null,
            new HashSet<string> { Hash });

        Assert.Equal((1, 2, 1), (field.Chests.Count, field.Objects.Count, field.Gimmicks.Count));
        Assert.Equal(new Placed(1, "obj_001", new(3, 0, 3)), field.Objects[1]);
        var examine = Assert.Single(field.Examines);
        Assert.Equal(("collision_014", Hash, false), (examine.Volume, examine.Label, examine.Point));
        Assert.True(Assert.Single(other.Examines).Point);
        Assert.Contains(MessageLibrary.LabelHash("AccessPointName_Test"), points);
    }

    [Fact]
    public void JsonWritesTheItemKindAndBitOrNullWithoutARow()
    {
        var field = new FieldInteractables("f_0150_002",
        [
            new Pickup(1, "gather_pos_001", new(-1199, 224, 9222), Herb, Hash),
            new Pickup(9, "gather_pos_009", Vector3.Zero, null, null),
        ], [], [], [], []);

        var json = InteractablesJson.Write([field]);

        Assert.Contains("\"bit\": 4, \"kind\": \"item\", \"item\": \"0x4001\", \"itemLabel\": \"" + Hash +
            "\", \"count\": 3", json, StringComparison.Ordinal);
        Assert.Contains("\"bit\": null, \"kind\": null, \"item\": null", json, StringComparison.Ordinal);
        Assert.Contains(GeometryJson.Build, json, StringComparison.Ordinal);
        using var _ = System.Text.Json.JsonDocument.Parse(json);
    }

    [Fact]
    public void TrailMatchesPickupsByBitAndPlaceAndSightingsByPlace()
    {
        var field = new FieldInteractables("f_0150_002",
            [new Pickup(1, "gather_pos_001", new(-1199, 224, 9222), Herb, null)], [],
            [new Placed(0, "obj_000", new(-5313, 2174, 5301))], [],
            [new Examine("collision_014", Hash, true, 2, null, null, new(388, 0, 1220))]);
        string[] lines =
        [
            "1 ms capture pickup unit=0x1 at=0,0 row=-1 link=-1 bit=-1 taken=?",
            "2 ms capture pickup unit=0x1 at=-1199,9222 row=1 link=-1 bit=4 taken=0",
            "3 ms capture pickup unit=0x1 at=-1199,9222 row=1 link=-1 bit=4 taken=1",
            "4 ms capture pickup unit=0x2 at=-1199,9222 row=2 link=-1 bit=5 taken=0",
            "5 ms field sonar first kind=Objects set=C id=object-204 distance=10 at=(-5313.2,2174,5301)",
            "6 ms field sonar first kind=People set=C id=npc-0-1 distance=10 at=(0,0,0)",
            "7 ms field mark sonar soundSet=C active=door-1|Examinable@388,1220|Pickup@-1199,9222 number=1",
            "8 ms field sonar first kind=Objects set=C id=? distance=10 at=(50,0,60)",
            // The mark's examine again, at a sonar line's 0.1: one thing, not two.
            "9 ms field sonar first kind=Objects set=C id=? distance=10 at=(387.9,0,1219.6)",
            "10 ms capture pickup unit=0x3 at=7,8 row=3 link=-1 bit=6",
        ];

        var report = InteractableTrail.Check(lines, [field]);

        Assert.Equal((3, 1), (report.Pickups, report.PickupsMatched));
        Assert.Equal((4, 3), (report.Sightings, report.SightingsMatched));
        Assert.Equal(new Dictionary<string, int> { ["examine"] = 1, ["object"] = 1, ["pickup"] = 1 }, report.Kinds);
        Assert.Equal([(50f, 60f)], report.Unmatched);
        Assert.Contains("pickups read: 3, in the data at the same bit and place: 1", InteractableTrail.Describe(report),
            StringComparison.Ordinal);
    }

    [Fact]
    public void InteractablesLeaveItemsAndPointsUnreadWithoutTheirTables()
    {
        var files = new Dictionary<string, byte[]>
        {
            [GatherTable.Path] = Gathers((150, 2, 0, false, 0x4001, 1, 0xffff, null)),
            [InteractablesBuilder.GatherPath(150, 2)] = Layout("GPS", ("gather_pos_000", Vector3.Zero)),
        };

        var field = Assert.Single(FieldGeometryCommand.Interactables([(150, 2)], files.GetValueOrDefault));

        var pickup = Assert.Single(field.Pickups);
        Assert.Equal((0, 0x4001), (pickup.Row?.Bit, pickup.Row?.Item));
        Assert.Null(pickup.ItemLabel);
    }
}
