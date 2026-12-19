using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The field geometry tool (#1619 item 1, docs/findings/field-geometry-chapter1-static.md): layout records,
/// door rows, the <c>.NAV</c> source mesh, walkable areas and the gaps between them. Made-up bytes only, never the
/// game's files.</summary>
[Trait("Category", "Unit")]
public sealed class FieldGeometryTests
{
    private const int Size = 8;
    private const float Cell = 10;

    // A layout file of the shared shape: magic, version, date, count, then 0xa0-byte records.
    internal static byte[] Layout(string magic, params (string Name, Vector3 At, float Turn, Vector3 Size)[] records) =>
        ScaledLayout(magic, [.. records.Select(r => (r.Name, r.At, r.Turn, Vector3.One, r.Size))]);

    // The same, with each record's scale at +0x5c.
    internal static byte[] ScaledLayout(string magic,
        params (string Name, Vector3 At, float Turn, Vector3 Scale, Vector3 Size)[] records)
    {
        var bytes = new byte[0x10 + (records.Length * LayoutRecords.RecordSize)];
        Encoding.ASCII.GetBytes(magic + "\0").CopyTo(bytes, 0);
        BitConverter.GetBytes(records.Length).CopyTo(bytes, 0xc);
        for (var i = 0; i < records.Length; i++)
        {
            var at = 0x10 + (i * LayoutRecords.RecordSize);
            BitConverter.GetBytes(i).CopyTo(bytes, at);
            Encoding.ASCII.GetBytes(records[i].Name).CopyTo(bytes, at + 4);
            Vec(bytes, at + 0x44, records[i].At);
            Vec(bytes, at + 0x50, new(0, records[i].Turn, 0));
            Vec(bytes, at + 0x5c, records[i].Scale);
            Vec(bytes, at + 0x68, records[i].Size);
        }
        return bytes;
    }

    // A door table: each row's id (-1 unused), name and label hash bytes (null for the empty string's MD5).
    internal static byte[] Doors(params (int Id, string Name, byte[]? Label)[] rows)
    {
        var bytes = new byte[0x10 + (rows.Length * DoorTable.RowSize)];
        "DORTBL"u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(rows.Length).CopyTo(bytes, 8);
        for (var i = 0; i < rows.Length; i++)
        {
            var at = 0x10 + (i * DoorTable.RowSize);
            BitConverter.GetBytes(rows[i].Id).CopyTo(bytes, at);
            Encoding.ASCII.GetBytes(rows[i].Name).CopyTo(bytes, at + 4);
            (rows[i].Label ?? Convert.FromHexString("D41D8CD98F00B204E9800998ECF8427E")).CopyTo(bytes, at + 0x26);
        }
        return bytes;
    }

    // The block between a version-3 header and the first tile: vertices, indices, then two zero counts.
    internal static byte[] Source(Vector3[] vertices, int[] indices)
    {
        var bytes = new List<byte>(BitConverter.GetBytes(vertices.Length));
        foreach (var v in vertices)
        {
            bytes.AddRange(BitConverter.GetBytes(v.X));
            bytes.AddRange(BitConverter.GetBytes(v.Y));
            bytes.AddRange(BitConverter.GetBytes(v.Z));
        }
        bytes.AddRange(BitConverter.GetBytes(indices.Length));
        foreach (var i in indices)
        {
            bytes.AddRange(BitConverter.GetBytes(i));
        }
        bytes.AddRange(new byte[8]);
        return [.. bytes];
    }

    // A quad from x0 to x1 across z -10 to 90, its height going from y0 to y1 along x, as two triangles.
    internal static (Vector3[] Vertices, int[] Indices) Quad(float x0, float y0, float x1, float y1, int first) =>
        ([new(x0, y0, -10), new(x1, y1, -10), new(x1, y1, 90), new(x0, y0, 90)],
            [first, first + 1, first + 2, first, first + 2, first + 3]);

    // A wall: a vertical quad at x from y -5 to 50, across z -10 to 90.
    internal static (Vector3[] Vertices, int[] Indices) Wall(float x, int first) =>
        ([new(x, -5, -10), new(x, 50, -10), new(x, 50, 90), new(x, -5, 90)],
            [first, first + 1, first + 2, first, first + 2, first + 3]);

    // The fort's case in small: a lower floor tile at y 0 (x 0 to 80), an upper one at y 10 (x 160 to 240), no cells
    // between, and a source mesh of the two floors and the ramp between them, plus a wall across it if asked.
    internal static byte[] Stairs(bool ramp = true, bool wall = false)
    {
        var parts = new List<(Vector3[] Vertices, int[] Indices)>
        {
            Quad(-10, 0, 80, 0, 0),
            Quad(160, 10, 250, 10, 4),
        };
        if (ramp)
        {
            parts.Add(Quad(80, 0, 160, 10, 8));
        }
        if (wall)
        {
            parts.Add(Wall(120, 12));
        }
        var source = Source([.. parts.SelectMany(p => p.Vertices)], [.. parts.SelectMany(p => p.Indices)]);
        return NavBytes.File(
            [NavBytes.Layer.Open(0, 0, Size, Cell).Entry(), NavBytes.Layer.Open(2, 0, Size, Cell, floor: 10).Entry()],
            cellSize: Cell, tileCells: Size, gap: source);
    }

    private static AreaGraph Areas(byte[] nav) => AreaGraph.Build(new WalkGraph(NavMeshFile.Parse(nav)!));

    private static void Vec(byte[] bytes, int at, Vector3 v)
    {
        BitConverter.GetBytes(v.X).CopyTo(bytes, at);
        BitConverter.GetBytes(v.Y).CopyTo(bytes, at + 4);
        BitConverter.GetBytes(v.Z).CopyTo(bytes, at + 8);
    }

    [Fact]
    public void LayoutRecordsGiveNamePositionTurnAndSize()
    {
        var records = LayoutRecords.Parse(Layout("COL", ("r_5", new(586.5f, -455, -1549), 17, new(1219, 100, 100))), "COL");

        var record = Assert.Single(records!);
        Assert.Equal(("r_5", new Vector3(586.5f, -455, -1549), 17f, new Vector3(1219, 100, 100)),
            (record.Name, record.Position, record.Rotation.Y, record.Extra));
    }

    [Fact]
    public void LayoutRecordsRefuseAnotherMagicOrACountPastTheEnd()
    {
        var bytes = Layout("POS", ("position_000", Vector3.Zero, 0, Vector3.Zero));

        Assert.Null(LayoutRecords.Parse(bytes, "COL"));
        BitConverter.GetBytes(2).CopyTo(bytes, 0xc);
        Assert.Null(LayoutRecords.Parse(bytes, "POS"));
    }

    [Fact]
    public void DoorRowsSkipUnusedRowsAndEmptyLabels()
    {
        var label = Enumerable.Range(1, 16).Select(i => (byte)i).ToArray();

        var rows = DoorTable.Parse(Doors((1, "door_0001", null), (-1, "", null), (4, "door_0004", label)));

        Assert.Equal([new DoorRow(1, "door_0001", null), new DoorRow(4, "door_0004", Convert.ToHexString(label))], rows);
    }

    [Fact]
    public void SourceMeshGivesWalkableHeightsAndSkipsWalls()
    {
        var mesh = NavSourceMesh.Parse(Stairs(wall: true))!;

        Assert.Equal((16, 8, 0, 0), (mesh.VertexCount, mesh.TriangleCount, mesh.TailA, mesh.TailB));
        // Off the ramp's diagonal, where only one of its triangles lies; the wall at x 120 is too steep to count.
        Assert.Equal(3.75f, Assert.Single(mesh.WalkableHeights(110, 60)), 3);
        Assert.Empty(mesh.WalkableHeights(300, 40));
        Assert.True(mesh.WallCrosses(new(100, 3, 40), new(140, 7, 40)));
        Assert.False(mesh.WallCrosses(new(100, 60, 40), new(140, 60, 40)));
    }

    [Fact]
    public void SourceMeshRefusesAnIndexPastTheVertices()
    {
        var bytes = Stairs();
        // The first index, after the header, the vertex count and the 12 vertices' 12 bytes each.
        BitConverter.GetBytes(12).CopyTo(bytes, 0xb0 + 4 + (12 * 12) + 4);

        Assert.Null(NavSourceMesh.Parse(bytes));
    }

    [Fact]
    public void TilesWithNoLinkBetweenThemAreTwoAreas()
    {
        var areas = Areas(Stairs());

        Assert.Equal([64, 64], areas.Areas.Select(a => a.Cells));
        Assert.Equal((0, 1), (areas.AreaAt(new(40, 0, 40), 5, 2), areas.AreaAt(new(200, 10, 40), 5, 2)));
    }

    [Fact]
    public void AGapOverARampWithNoWallIsCrossable()
    {
        var nav = Stairs();

        var gap = Assert.Single(Areas(nav).Gaps(NavSourceMesh.Parse(nav)));

        Assert.Equal((0, 1, 90f, 10f, true), (gap.From, gap.To, gap.Across, MathF.Abs(gap.Rise), gap.Crossable));
    }

    // The f_0150_002 camp's gate (#1580): a flat floor the cells leave out 21 cells deep. Here 17 cells, past the 15 the
    // search reached before.
    [Fact]
    public void AWideFlatGapOverFloorIsCrossable()
    {
        var floor = Quad(-10, 0, 330, 0, 0);
        var nav = NavBytes.File(
            [NavBytes.Layer.Open(0, 0, Size, Cell).Entry(), NavBytes.Layer.Open(3, 0, Size, Cell).Entry()],
            cellSize: Cell, tileCells: Size, gap: Source(floor.Vertices, floor.Indices));

        var gap = Assert.Single(Areas(nav).Gaps(NavSourceMesh.Parse(nav)));

        Assert.Equal((0, 1, 170f, 0f, true), (gap.From, gap.To, gap.Across, gap.Rise, gap.Crossable));
    }

    [Fact]
    public void AGapWithAWallAcrossOrNoSurfaceIsNotCrossable()
    {
        var walled = Stairs(wall: true);
        var open = Stairs(ramp: false);

        var wall = Assert.Single(Areas(walled).Gaps(NavSourceMesh.Parse(walled)));
        var hole = Assert.Single(Areas(open).Gaps(NavSourceMesh.Parse(open)));

        Assert.Equal((true, true, false), (wall.Surface, wall.Wall, wall.Crossable));
        Assert.Equal((false, false), (hole.Surface, hole.Crossable));
        Assert.Null(Assert.Single(Areas(walled).Gaps(null)).Surface);
    }

    [Fact]
    public void AVolumeWhoseFunctionCallsAHelperThatLoadsAMapIsAnExit()
    {
        var files = new Dictionary<string, byte[]>
        {
            [FieldExits.HitPath(1, 3)] = Layout("COL", ("col_inn", new(1, 0, 1), 0, Vector3.One)),
            [FieldExits.TablePath(1, 3)] = FieldExitsTests.Table(0, ("col_inn", "Col_InnToDungeon")),
            [FieldExits.ScriptPath(1, 3)] = SquirrelMapCallsTests.Script(new("main", [], [],
                new SquirrelMapCallsTests.Function("Col_InnToDungeon", ["InnToDungeon_OK"],
                    [(0, SquirrelMapCallsTests.PrepCallK), (1, SquirrelMapCallsTests.Call)]),
                SquirrelMapCallsTests.Exit("InnToDungeon_OK", 157, 0))),
        };

        var field = FieldGeometryBuilder.Build(1, 3, path => files.GetValueOrDefault(path), maps: null);

        Assert.Equal(new Destination(157, 0, null, null), Assert.Single(field.Volumes).To);
    }

    [Fact]
    public void BuildJoinsVolumesArrivalsAndDoorsToAreasAndDestinations()
    {
        var files = new Dictionary<string, byte[]>
        {
            [FieldGeometryBuilder.NavPath(150, 2)] = Stairs(),
            [FieldExits.HitPath(150, 2)] = Layout("COL", ("e_3", new(200, 10, 40), 0, new(100, 200, 100)),
                ("r_5", new(100, 3, 40), 0, new(50, 100, 100))),
            [FieldExits.TablePath(150, 2)] = FieldExitsTests.Table(0, ("e_3", "e_3"), ("r_5", "r_5")),
            [FieldExits.ScriptPath(150, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
                SquirrelMapCallsTests.Exit("e_3", 7, 1))),
            [FieldGeometryBuilder.PosPath(150, 2)] = Layout("POS", ("position_000", new(40, 0, 40), 0, Vector3.Zero)),
            [FieldGeometryBuilder.DoorPath(150, 2)] = Doors((1, "door_0001", null)),
            [FieldGeometryBuilder.DoorScriptPath(150, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
                SquirrelMapCallsTests.Exit("door_0001", 7, 0))),
        };
        var field = FieldGeometryBuilder.Build(150, 2, path => files.GetValueOrDefault(path), maps: null);

        Assert.Equal(["e_3", "r_5"], field.Volumes.Select(v => v.Name));
        Assert.Equal((1, new Destination(7, 1, null, null)), (field.Volumes[0].Area, field.Volumes[0].To));
        Assert.Equal((0, (Destination?)null), (field.Volumes[1].Area, field.Volumes[1].To));
        Assert.Equal(0, Assert.Single(field.Arrivals).Area);
        Assert.Equal(new Destination(7, 0, null, null), Assert.Single(field.Doors).To);
        Assert.True(Assert.Single(field.Gaps).Crossable);
    }

    [Fact]
    public void AVolumesSizeIsItsRecordsSizeTimesItsScale()
    {
        // #1871: f_0001_003's collision_e02_002_002m holds size 130,130,100 and scale 10,10,10; the game set its flag
        // 650 units from the centre (docs/findings/field-hit-volume-scale.md).
        var files = new Dictionary<string, byte[]>
        {
            [FieldExits.HitPath(1, 3)] = ScaledLayout("COL",
                ("collision_e02_002_002m", new(-20396.3f, 32.7f, 37307.7f), 45, new(10, 10, 10), new(130, 130, 100)),
                ("collision_action_006", Vector3.Zero, 0, new(1.5f, 2, 3), new(100, 200, 100))),
        };

        var field = FieldGeometryBuilder.Build(1, 3, path => files.GetValueOrDefault(path), maps: null);

        Assert.Equal(new Vector3(1300, 1300, 1000), field.Volumes[0].Size);
        Assert.Equal(new Vector3(150, 400, 300), field.Volumes[1].Size);
    }

    [Fact]
    public void BuildFollowsTheScriptsWrappersForVolumesAndDoors()
    {
        // #1862: a volume that loads a map with DNG_G_callfield and a door with DOOR_MAP_CHANGE.
        var files = new Dictionary<string, byte[]>
        {
            [FieldExits.HitPath(151, 1)] = Layout("COL", ("e_2", new(-27386.7f, 0, -8.6f), 0, new(100, 200, 100))),
            [FieldExits.TablePath(151, 1)] = FieldExitsTests.Table(0, ("e_2", "c007")),
            [FieldExits.ScriptPath(151, 1)] = SquirrelMapCallsTests.Script(new("main", [], [],
                SquirrelMapCallsTests.Wrapper("DNG_G_callfield", "Func_CallField_MapID"),
                SquirrelMapCallsTests.Exit("c007", 140, 0, "DNG_G_callfield"))),
            [FieldGeometryBuilder.DoorPath(151, 1)] = Doors((2, "INN02_KING01", null)),
            [FieldGeometryBuilder.DoorScriptPath(151, 1)] = SquirrelMapCallsTests.Script(new("main", [], [],
                SquirrelMapCallsTests.DoorMapChange(), SquirrelMapCallsTests.DoorExit("INN02_KING01", 1, 6))),
        };

        var field = FieldGeometryBuilder.Build(151, 1, path => files.GetValueOrDefault(path), maps: null);

        Assert.Equal(new Destination(140, 0, null, null), Assert.Single(field.Volumes).To);
        Assert.Equal(new Destination(1, 6, null, null), Assert.Single(field.Doors).To);
    }

    [Fact]
    public void BuildWithNoFilesGivesAnEmptyField()
    {
        var field = FieldGeometryBuilder.Build(1, 4, _ => null, maps: null);

        Assert.Equal(("f_0001_004", 0, 0, 0), (field.Field, field.Tiles, field.Areas.Count, field.Volumes.Count));
    }

    [Fact]
    public void JsonIsValidAndRoundsToATenth()
    {
        var field = FieldGeometryBuilder.Build(150, 2, path => path.EndsWith(".NAV", StringComparison.Ordinal)
            ? Stairs()
            : null, maps: null);

        using var json = JsonDocument.Parse(GeometryJson.Write([field]));

        var written = json.RootElement.GetProperty("fields")[0];
        Assert.Equal("f_0150_002", written.GetProperty("field").GetString());
        Assert.Equal(90.0, written.GetProperty("gaps")[0].GetProperty("across").GetDouble());
        Assert.Equal(GeometryJson.Build, json.RootElement.GetProperty("build").GetString());
    }

    [Theory]
    [InlineData("f_0150_002", 150, 2)]
    [InlineData("f_0001_001", 1, 1)]
    public void FieldNamesParse(string name, int a, int b) =>
        Assert.Equal((a, b), FieldGeometryCommand.ParseField(name));

    [Theory]
    [InlineData("f_150_002")]
    [InlineData("../f_0150_002")]
    [InlineData("f_٠١٥٠_٠٠٢")]
    public void OtherNamesAreRefused(string name) => Assert.Null(FieldGeometryCommand.ParseField(name));

    [Fact]
    public void AnArchiveNameWithAFolderIsAUsageErrorEvenBesideTheExe()
    {
        var folder = Directory.CreateTempSubdirectory("field-geometry-");
        try
        {
            var exe = Path.Combine(folder.FullName, "game.exe");
            File.WriteAllBytes(exe, []);
            File.WriteAllBytes(Path.Combine(folder.FullName, "base.cpk"), []);
            string? Environment(string name) => name == "METAPHOR_GAME_EXE" ? exe : null;
            var error = new StringWriter();

            var plain = FieldGeometryCommand.Run(["base.cpk", "f_0150_002"], Environment, TextWriter.Null, TextWriter.Null);
            var withFolder = FieldGeometryCommand.Run(
                [Path.Combine("..", folder.Name, "base.cpk"), "f_0150_002"], Environment, TextWriter.Null, error);

            Assert.Equal((0, 2), (plain, withFolder));
            Assert.StartsWith("usage:", error.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void ATriangleFarOutIsSkippedNotLoopedOver()
    {
        var far = new Vector3(1e20f, 0, 1e20f);
        var bytes = NavBytes.File([], gap: Source([far, far + Vector3.UnitX, far + Vector3.UnitZ], [0, 1, 2]));

        var mesh = NavSourceMesh.Parse(bytes)!;

        Assert.Equal(1, mesh.TriangleCount);
        Assert.Empty(mesh.WalkableHeights(1e20f, 1e20f));
    }

    [Fact]
    public void SourceMeshRefusesAnotherVersionOrAPartTriangle()
    {
        var upstream = Stairs();
        BitConverter.GetBytes(2).CopyTo(upstream, 4);
        var part = NavBytes.File([], gap: Source([Vector3.Zero, Vector3.UnitX], [0, 1]));

        Assert.Null(NavSourceMesh.Parse(upstream));
        Assert.Null(NavSourceMesh.Parse(part));
        Assert.Equal(45f, NavSourceMesh.Parse(Stairs())!.MaxSlope);
    }

    [Fact]
    public void DoorTableRefusesAnotherMagicOrACountPastTheEnd()
    {
        var bytes = Doors((1, "door_0001", null));
        var wrong = (byte[])bytes.Clone();
        "HITTBL"u8.ToArray().CopyTo(wrong, 0);
        BitConverter.GetBytes(2).CopyTo(bytes, 8);

        Assert.Null(DoorTable.Parse(wrong));
        Assert.Null(DoorTable.Parse(bytes));
    }

    [Fact]
    public void AreasUnderFiftyCellsAreCountedNotListed()
    {
        var nav = NavBytes.File(
        [
            NavBytes.Layer.Open(0, 0, Size, Cell).Entry(),
            NavBytes.Layer.Open(4, 0, 4, Cell).Entry(),
        ], cellSize: Cell, tileCells: Size);

        var areas = Areas(nav);

        Assert.Equal((1, 1, 16), (areas.Areas.Count, areas.SmallAreas, areas.SmallCells));
        Assert.Null(areas.AreaAt(new(325, 0, 15), 5, 0));
    }

    [Fact]
    public void ADestinationNamesItsFieldAndArrivalPoint()
    {
        // MapData: map 7's row names field f_0150_002 (file numbers at +0x8 and +0xa).
        var table = new byte[0x10 + (8 * NavMapFiles.RowSize)];
        "MAPD"u8.ToArray().CopyTo(table, 0);
        BitConverter.GetBytes(8).CopyTo(table, 8);
        for (var m = 0; m < 8; m++)
        {
            BitConverter.GetBytes((ushort)(m == 7 ? 150 : 0xffff)).CopyTo(table, 0x10 + (m * NavMapFiles.RowSize) + 8);
            BitConverter.GetBytes((ushort)2).CopyTo(table, 0x10 + (m * NavMapFiles.RowSize) + 0xa);
        }
        var files = new Dictionary<string, byte[]>
        {
            [FieldGeometryBuilder.PosPath(150, 2)] = Layout("POS", ("position_000", new(1, 2, 3), 0, Vector3.Zero),
                ("position_001", new(4, 5, 6), 0, Vector3.Zero)),
            [FieldGeometryBuilder.DoorPath(150, 2)] = Doors((1, "door_0001", null)),
            [FieldGeometryBuilder.DoorScriptPath(150, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
                SquirrelMapCallsTests.Exit("door_0001", 7, 1))),
        };

        var field = FieldGeometryBuilder.Build(150, 2, path => files.GetValueOrDefault(path), NavMapFiles.Parse(table));

        Assert.Equal([7], field.Maps);
        Assert.Equal(new Destination(7, 1, "f_0150_002", new(4, 5, 6)), Assert.Single(field.Doors).To);
    }

    [Fact]
    public void AVolumeThatMovesThePlayerToAnArrivalOfItsOwnMapSaysWhich()
    {
        // #2229: map 114's Col_CorridorToEngine calls FldPlayerSetPos(6), which moves the player within the map, past
        // ground the navmesh doesn't join (docs/findings/chapter3-story-steps-static.md).
        var table = MapSevenIsTheRunner();
        var files = new Dictionary<string, byte[]>
        {
            [FieldExits.HitPath(30, 1)] = Layout("COL", ("collision_011", new(1, 0, 1), 0, Vector3.One),
                ("collision_015", new(2, 0, 2), 0, Vector3.One)),
            [FieldExits.TablePath(30, 1)] = FieldExitsTests.Table(0, ("collision_011", "Col_CorridorToEngine"),
                ("collision_015", "Col_Toilet")),
            [FieldExits.ScriptPath(30, 1)] = SquirrelMapCallsTests.Script(new("main", [], [],
                new SquirrelMapCallsTests.Function("Col_CorridorToEngine", ["FldPlayerSetPos"],
                    [(0, SquirrelMapCallsTests.PrepCallK), (1, SquirrelMapCallsTests.Call)])
                {
                    Exact = [new(0, 8, 2, 0, 3), new(1, 2, 4, 0, 0), new(2, 6, 0, 3, 2)],
                },
                new SquirrelMapCallsTests.Function("Col_Toilet", ["FldPlayerSetPos"],
                    [(0, SquirrelMapCallsTests.PrepCallK), (1, SquirrelMapCallsTests.Call)])
                {
                    // The position is a variable: no move is read.
                    Exact = [new(0, 8, 2, 0, 3), new(0, 6, 4, 9, 0), new(2, 6, 0, 3, 2)],
                })),
            [FieldGeometryBuilder.PosPath(30, 1)] = Layout("POS", ("position_000", new(1, 2, 3), 0, Vector3.Zero),
                ("position_001", new(4, 5, 6), 0, Vector3.Zero)),
        };

        var field = FieldGeometryBuilder.Build(30, 1, path => files.GetValueOrDefault(path), NavMapFiles.Parse(table));

        Assert.Equal(((Destination?)null, (int?)1), (field.Volumes[0].To, field.Volumes[0].Moves));
        Assert.Null(field.Volumes[1].Moves);
        // It is no exit: it stays one of the field's placed objects, and the file says where it moves the player.
        Assert.Contains(field.Objects!, o => o.Name == "collision_011");
        Assert.Contains("\"to\": null, \"moves\": 1}", WorldModel.WriteField(field), StringComparison.Ordinal);
    }

    // #2229: on a map whose floors' frames differ (114 in the game), each marker lands by the frame of the floor its
    // file's variant names, not the first floor's (docs/findings/map-icon-point-variant-is-the-minimap-floor-static.md).
    [Fact]
    public void EachMarkerLandsByItsVariantsFloorsFrame()
    {
        var frames = MiniMapFrames.Parse(MiniMapFramesTests.Sets((7, [(1, 0f), (2, 100f)])),
            MiniMapFramesTests.Data((1, 1000, 2000, 2), (2, 500, 500, 1)))!;
        var markers = new MarkerSource(new Dictionary<(int A, int B), IReadOnlyList<int>> { [(30, 1)] = [0, 1] }, frames);
        var files = new Dictionary<string, byte[]>
        {
            [MapIconPoints.ArchivePath(30, 1, 0)] = MapIconPointsTests.File((10, 10, 4, 26)),
            [MapIconPoints.ArchivePath(30, 1, 1)] = MapIconPointsTests.File((10, 10, 4, 32)),
        };

        var field = FieldGeometryBuilder.Build(30, 1, path => files.GetValueOrDefault(path),
            NavMapFiles.Parse(MapSevenIsTheRunner()), markers: markers);

        Assert.Equal([(26, 0, 980f, 1980f), (32, 1, 490f, 490f)],
            field.Markers!.Select(m => (m.Index, m.Variant, m.X, m.Z)).OrderBy(m => m.Index));
    }

    // MapData: map 7's row names field f_0030_001 (file numbers at +0x8 and +0xa).
    private static byte[] MapSevenIsTheRunner()
    {
        var table = new byte[0x10 + (8 * NavMapFiles.RowSize)];
        "MAPD"u8.ToArray().CopyTo(table, 0);
        BitConverter.GetBytes(8).CopyTo(table, 8);
        for (var m = 0; m < 8; m++)
        {
            BitConverter.GetBytes((ushort)(m == 7 ? 30 : 0xffff)).CopyTo(table, 0x10 + (m * NavMapFiles.RowSize) + 8);
            BitConverter.GetBytes((ushort)1).CopyTo(table, 0x10 + (m * NavMapFiles.RowSize) + 0xa);
        }
        return table;
    }

    [Fact]
    public void JsonWritesMinusZeroAsZero()
    {
        var field = FieldGeometryBuilder.Build(1, 4, _ => null, maps: null) with
        {
            Areas = [new WalkArea(0, 60, new(-0.04f, -0.0f, 1.26f), new(2, 2, 2))],
        };

        var json = GeometryJson.Write([field]);

        Assert.Contains("\"min\": [0.0, 0.0, 1.3]", json, StringComparison.Ordinal);
        Assert.DoesNotContain("-0.0", json, StringComparison.Ordinal);
    }
}
