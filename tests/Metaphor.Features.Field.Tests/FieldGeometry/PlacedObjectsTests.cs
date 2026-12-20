using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core;
using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The world model's placed objects (#1869 item 2, docs/findings/world-model-objects-static.md): each layout
/// file gives its kind, a <c>.obj</c> or <c>.gmk</c> record is an examine point, gimmick or prop with its raw type
/// (docs/findings/world-model-objects-classified-static.md), people take their talk script
/// from the <c>.npctbl</c>, and volumes that aren't exits are examine points or triggers. Made-up bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class PlacedObjectsTests
{
    private const string Hash = "00112233445566778899AABBCCDDEEFF";

    // A layout file whose records carry a raw int at +0x68.
    private static byte[] Layout(string magic, params (string Name, Vector3 At, int Raw)[] records) =>
        FieldGeometryTests.Layout(magic,
            [.. records.Select(r => (r.Name, r.At, 0f, new Vector3(BitConverter.Int32BitsToSingle(r.Raw), 0, 0)))]);

    // An .npctbl: NPCTBL, the count at +0x8, then 0x194-byte rows with the name at +0xac, the talk script (.cnut) at
    // +0xcc, the message file (.msg) at +0xec and the function at +0x10c.
    internal static byte[] NpcTable(params (string Name, string Script, string Messages, string Function)[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * NpcTableRow)];
        "NPCTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * NpcTableRow);
            Encoding.ASCII.GetBytes(rows[i].Name).CopyTo(bytes, at + 0xac);
            Encoding.ASCII.GetBytes(rows[i].Script).CopyTo(bytes, at + 0xcc);
            Encoding.ASCII.GetBytes(rows[i].Messages).CopyTo(bytes, at + 0xec);
            Encoding.ASCII.GetBytes(rows[i].Function).CopyTo(bytes, at + 0x10c);
        }
        return bytes;
    }

    private const int NpcTableRow = 0x194;

    // The gimmick table: GMCTBL, the count at +0x8, then 0xec-byte rows with the field at +0xc, a label hash at +0x1c
    // (the empty label's when null) and the record name at +0x2c.
    internal static byte[] GimmickRows(params (int A, int B, string Name, string? Label)[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * 0xec)];
        "GMCTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * 0xec);
            BitConverter.GetBytes((ushort)rows[i].A).CopyTo(bytes, at + 0xc);
            BitConverter.GetBytes((ushort)rows[i].B).CopyTo(bytes, at + 0xe);
            Convert.FromHexString(rows[i].Label ?? "D41D8CD98F00B204E9800998ECF8427E").CopyTo(bytes, at + 0x1c);
            Encoding.ASCII.GetBytes(rows[i].Name).CopyTo(bytes, at + 0x2c);
        }
        return bytes;
    }

    // A script defining functions of these names, nested in main.
    private static byte[] Functions(params string[] names) => SquirrelMapCallsTests.Script(
        new("main", [], [], [.. names.Select(n => new SquirrelMapCallsTests.Function(n, [], []))]));

    [Fact]
    public void GimmickTableGivesEachFieldsRecordItsLabelAndTheEmptyLabelIsNone()
    {
        var rows = GimmickTable.Parse(GimmickRows((150, 2, "s_1", Hash), (150, 2, "e_1", null), (151, 3, "s_1", null),
            (150, 2, "s_1", null)));

        Assert.NotNull(rows);
        Assert.Equal(Hash, rows[(150, 2, "s_1")]);
        Assert.Null(rows[(150, 2, "e_1")]);
        Assert.Null(rows[(151, 3, "s_1")]);
        Assert.Equal(3, rows.Count);
    }

    [Fact]
    public void GimmickTableRefusesAnotherMagicOrACountPastTheEnd()
    {
        var bytes = GimmickRows((150, 2, "s_1", null));
        Assert.Null(GimmickTable.Parse(NpcTable(("npc_000", "s", "m", "f"))));
        Assert.Null(GimmickTable.Parse(bytes.AsSpan(0, 0xc)));
        BitConverter.GetBytes(2).CopyTo(bytes, 8);
        Assert.Null(GimmickTable.Parse(bytes));
    }

    [Fact]
    public void AGimmickWithAPromptIsAnExaminePointAndOneTheTableOrScriptNamesIsAGimmick()
    {
        var files = new Dictionary<string, byte[]>
        {
            [InteractablesBuilder.GimmickPath(150, 2)] = Layout("GMK", ("lever", new(1, 0, 0), 1), ("torch", new(2, 0, 0), 2),
                ("s_1", new(3, 0, 0), 3), ("rock", new(4, 0, 0), 4), ("sign", new(7, 0, 0), 7)),
            [InteractablesBuilder.ObjectPath(150, 2)] = Layout("OBJ", ("obj_000", new(5, 0, 0), 5), ("obj_001", new(6, 0, 0), 6)),
            // "sign" has a label that isn't a prompt's.
            [GimmickTable.Path] = GimmickRows((150, 2, "lever", Hash), (150, 2, "torch", null), (151, 2, "rock", null),
                (150, 2, "obj_001", null), (150, 2, "sign", "FFEEDDCCBBAA99887766554433221100")),
            // Each script's names serve its own file's records only: "rock" and "obj_001" are in the other one.
            [PlacedObjects.GimmickScriptPath(150, 2)] = Functions("s_1", "setup", "obj_001"),
            [PlacedObjects.ObjectScriptPath(150, 2)] = Functions("obj_000", "rock"),
        };

        var objects = PlacedObjects.Build(150, 2, path => files.GetValueOrDefault(path), [],
            new HashSet<string> { Hash }, _ => null);

        Assert.Equal(
        [
            ("gimmick", "obj_000", "obj/obj_0150_002", "obj_000"),
            // The table names .gmk records only.
            ("prop", "obj_001", (string?)null, (string?)null),
            ("examine", "lever", null, null),
            ("gimmick", "torch", null, null),
            ("gimmick", "s_1", "gimmick/gimmick_0150_002", "s_1"),
            ("prop", "rock", null, null),
            ("gimmick", "sign", null, null),
        ], objects.Select(o => (o.Kind, o.Name, o.Script, o.Function)));
        Assert.Equal(["0x00000005", "0x00000006", "0x00000001", "0x00000002", "0x00000003", "0x00000004", "0x00000007"],
            objects.Select(o => o.Raw));
    }

    [Fact]
    public void WithoutThePromptLabelsAGimmickWithAPromptIsAGimmick()
    {
        var files = new Dictionary<string, byte[]>
        {
            [InteractablesBuilder.GimmickPath(150, 2)] = Layout("GMK", ("lever", new(1, 0, 0), 1)),
            [GimmickTable.Path] = GimmickRows((150, 2, "lever", Hash)),
        };

        var objects = PlacedObjects.Build(150, 2, path => files.GetValueOrDefault(path), [], null, _ => null);

        Assert.Equal("gimmick", Assert.Single(objects).Kind);
    }

    private static Volume Hit(string name, string? function, Destination? to = null) =>
        new(name, function, null, null, null, new(1, 2, 3), Vector3.One, 0, 7, to);

    [Fact]
    public void NpcTableGivesEachNameItsTalkScriptMessagesAndFunctionAndADashIsNone()
    {
        // The talk script is +0xcc (%s.cnut) and the message file +0xec (%s.msg), fldNpcLayout::vf5 at 0x5a37f0 on
        // build 548ddc95 (docs/findings/people-placements-static.md, #2339).
        var rows = Metaphor.FieldGeometry.NpcTable.Parse(NpcTable(("npc_000", "dng_npc_01", "dng_msg_01", "talk01"),
            ("npc_001", "-", "-", "-"), ("npc_000", "other", "other_msg", "talk02")));

        Assert.NotNull(rows);
        Assert.Equal(new NpcScript("dng_npc_01", "dng_msg_01", "talk01"), rows["npc_000"]);
        Assert.Equal(new NpcScript(null, null, null), rows["npc_001"]);
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void NpcTableRefusesAnotherMagicOrACountPastTheEnd()
    {
        var bytes = NpcTable(("npc_000", "s", "m", "f"));
        Assert.Null(Metaphor.FieldGeometry.NpcTable.Parse(Layout("NPC", ("npc_000", Vector3.Zero, 0))));
        BitConverter.GetBytes(2).CopyTo(bytes, 8);
        Assert.Null(Metaphor.FieldGeometry.NpcTable.Parse(bytes));
    }

    [Fact]
    public void EachLayoutFileGivesItsKindAndObjectsAndGimmicksNothingNamesArePropsWithTheirRawType()
    {
        var files = new Dictionary<string, byte[]>
        {
            [PlacedObjects.NpcPath(150, 2)] = Layout("NPC", ("npc_000", new(1, 0, 0), -1), ("mob_000", new(2, 0, 0), -1)),
            [Metaphor.FieldGeometry.NpcTable.Path(150, 2)] = NpcTable(("npc_000", "dng_npc_01", "dng_msg_01", "talk01"),
                ("mob_000", "dng_npc_02", "dng_msg_02", "-")),
            [PlacedObjects.EnemyPath(150, 2)] = Layout("ENM", ("enemy_000", new(3, 0, 0), -1)),
            [InteractablesBuilder.ChestPath(150, 2)] = Layout("TBX", ("tbox_000", new(4, 0, 0), 0x00010006)),
            [InteractablesBuilder.GatherPath(150, 2)] = Layout("GPS", ("gps_000", new(5, 0, 0), 0)),
            [InteractablesBuilder.ObjectPath(150, 2)] = Layout("OBJ", ("obj_000", new(6, 0, 0), 0x018726ad)),
            [InteractablesBuilder.GimmickPath(150, 2)] = Layout("GMK", ("gate_00", new(7, 0, 0), 0x00cf26ad)),
        };

        var objects = PlacedObjects.Build(150, 2, path => files.GetValueOrDefault(path), [], null,
            at => at.X < 5 ? (int)at.X : null);

        Assert.Equal(
        [
            new("npc", ".npc", 0, "npc_000", new(1, 0, 0), 1, null, "dng_npc_01", "talk01", "dng_msg_01"),
            new("npc", ".npc", 1, "mob_000", new(2, 0, 0), 2, null, null, null),
            new("enemy", ".enm", 0, "enemy_000", new(3, 0, 0), 3, null, null, null),
            new("chest", ".tbx", 0, "tbox_000", new(4, 0, 0), 4, "0x00010006", null, null),
            new("gather", ".gps", 0, "gps_000", new(5, 0, 0), null, null, null, null),
            new("prop", ".obj", 0, "obj_000", new(6, 0, 0), null, "0x018726ad", null, null),
            new PlacedObject("prop", ".gmk", 0, "gate_00", new(7, 0, 0), null, "0x00cf26ad", null, null),
        ], objects);
    }

    [Fact]
    public void VolumesThatAreNotExitsAreExaminePointsTriggersOrUnknown()
    {
        var files = new Dictionary<string, byte[]>
        {
            [FieldExits.TablePath(150, 2)] = InteractablesTests.HitTable("e_look", Hash),
        };
        var exit = new Destination(5, 0, "f_0150_003", null);
        IReadOnlyList<Volume> volumes =
            [Hit("e_look", "Col_Action01"), Hit("e_door", "c01", exit), Hit("e_step", "Col_talk"), Hit("e_bare", null)];

        var objects = PlacedObjects.Build(150, 2, path => files.GetValueOrDefault(path), volumes,
            new HashSet<string> { Hash }, _ => null);

        Assert.Equal(
        [
            ("examine", "e_look", "collision/f_0150_002", "Col_Action01", (string?)null),
            ("trigger", "e_step", "collision/f_0150_002", "Col_talk", null),
            ("unknown", "e_bare", null, null, null),
        ], objects.Select(o => (o.Kind, o.Name, o.Script, o.Function, o.Raw)));
        Assert.All(objects, o => Assert.Equal((".hit", (int?)null, 7), (o.Source, o.Id, o.Area)));
    }

    [Fact]
    public void WithoutThePromptLabelsNoVolumeIsAnExaminePoint()
    {
        var files = new Dictionary<string, byte[]>
        {
            [FieldExits.TablePath(150, 2)] = InteractablesTests.HitTable("e_look", Hash),
        };

        var objects = PlacedObjects.Build(150, 2, path => files.GetValueOrDefault(path), [Hit("e_look", "Col_Action01")],
            null, _ => null);

        Assert.Equal("trigger", Assert.Single(objects).Kind);
    }

    [Fact]
    public void TheFieldFileListsItsObjects()
    {
        var files = new Dictionary<string, byte[]>
        {
            [FieldGeometryBuilder.NavPath(1, 1)] = FieldGeometryTests.Stairs(),
            [PlacedObjects.EnemyPath(1, 1)] = Layout("ENM", ("enemy_000", new(0.5f, 0, 0.5f), -1)),
        };

        var json = WorldModel.WriteField(FieldGeometryBuilder.Build(1, 1, path => files.GetValueOrDefault(path), null));

        using var document = JsonDocument.Parse(json);
        Assert.Equal(2, document.RootElement.GetProperty("format").GetInt32());
        var item = Assert.Single(document.RootElement.GetProperty("fields")[0].GetProperty("objects").EnumerateArray());
        Assert.Equal("enemy", item.GetProperty("kind").GetString());
        Assert.Equal(".enm", item.GetProperty("source").GetString());
        Assert.Equal(0, item.GetProperty("id").GetInt32());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("raw").ValueKind);
    }

    [Fact]
    public void AnObjectFileThatDoesNotParseMakesTheFieldPartial()
    {
        var files = new Dictionary<string, CpkFile>
        {
            [FieldGeometryBuilder.NavPath(1, 1)] = new(FieldGeometryTests.Stairs(), CpkFileStatus.Read),
            [PlacedObjects.EnemyPath(1, 1)] = new(Layout("NPC", ("npc_000", Vector3.Zero, 0)), CpkFileStatus.Read),
            [Metaphor.FieldGeometry.NpcTable.Path(1, 1)] = new("NPCTBL"u8.ToArray(), CpkFileStatus.Read),
        };

        var (status, reasons) = WorldModel.Check(1, 1,
            path => files.TryGetValue(path, out var file) ? file : new(null, CpkFileStatus.NotFound));

        Assert.Equal(MapStatus.Partial, status);
        Assert.Equal([".enm unparsed", ".npctbl unparsed"], reasons);
    }

    [Fact]
    public void AFieldWithOnlyAnObjectFileIsPartialNotFailed()
    {
        var files = new Dictionary<string, CpkFile>
        {
            [PlacedObjects.EnemyPath(1, 1)] = new(Layout("ENM", ("enemy_000", Vector3.Zero, -1)), CpkFileStatus.Read),
        };

        var (status, reasons) = WorldModel.Check(1, 1,
            path => files.TryGetValue(path, out var file) ? file : new(null, CpkFileStatus.NotFound));

        Assert.Equal(MapStatus.Partial, status);
        Assert.Equal(["no .NAV"], reasons);
    }

    [Fact]
    public void GenerateReadsThePromptLabelsSoAnExamineVolumeIsOne()
    {
        var label = Metaphor.Core.Messages.MessageLibrary.LabelHash("AccessPointName_Test");
        var map = new byte[NavMapFiles.HeaderSize + NavMapFiles.RowSize];
        "MAPD"u8.ToArray().CopyTo(map, 0);
        BitConverter.GetBytes(1).CopyTo(map, 8);
        BitConverter.GetBytes((ushort)1).CopyTo(map, NavMapFiles.HeaderSize + 8);
        BitConverter.GetBytes((ushort)1).CopyTo(map, NavMapFiles.HeaderSize + 0xa);
        var files = new Dictionary<string, byte[]>
        {
            [NavMapFiles.ArchivePath] = map,
            [FieldGeometryBuilder.NavPath(1, 1)] = FieldGeometryTests.Stairs(),
            [FieldExits.HitPath(1, 1)] = FieldGeometryTests.Layout("COL", ("e_look", Vector3.Zero, 0, Vector3.One)),
            [FieldExits.TablePath(1, 1)] = InteractablesTests.HitTable("e_look", label),
            [InteractablesBuilder.PointNamesPath] = Encoding.UTF8.GetBytes("@AccessPointName_Test\n{\nCrate\n}\n"),
        };
        var archive = new ArchiveCache(paths => paths.ToDictionary(p => p,
            p => files.TryGetValue(p, out var bytes) ? new CpkFile(bytes, CpkFileStatus.Read) : new(null, CpkFileStatus.NotFound),
            StringComparer.Ordinal));
        var written = new Dictionary<string, string>();

        WorldModel.Generate(archive, written.Add, _ => { });

        using var field = JsonDocument.Parse(written["f_0001_001.json"]);
        var item = Assert.Single(field.RootElement.GetProperty("fields")[0].GetProperty("objects").EnumerateArray());
        Assert.Equal("examine", item.GetProperty("kind").GetString());
    }
}
