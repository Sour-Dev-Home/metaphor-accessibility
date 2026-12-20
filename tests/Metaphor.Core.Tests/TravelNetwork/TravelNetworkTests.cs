using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Metaphor.TravelNetwork;

namespace Metaphor.Core.Tests.TravelNetwork;

/// <summary>The travel network tool (#2195): the travel map's cell tables, the unlock rule the game's tests make of a
/// row's flags, and the files it writes. Made-up tables, flags and maps.</summary>
[Trait("Category", "Unit")]
public sealed class TravelNetworkTests
{
    // A cell table as the game stores it: header words, column count, (offset, length) per cell, then the cells.
    private static byte[] Table(int columns, IReadOnlyList<byte[][]> rows)
    {
        var cells = rows.SelectMany(r => r).ToList();
        var header = 4 + (4 * cells.Count);
        var bytes = new List<byte>();
        var head = new byte[header];
        BinaryPrimitives.WriteUInt16LittleEndian(head, (ushort)(header / 2));
        BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(2), (ushort)columns);
        var offset = 0;
        for (var i = 0; i < cells.Count; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(4 + (4 * i)), (ushort)offset);
            BinaryPrimitives.WriteUInt16LittleEndian(head.AsSpan(6 + (4 * i)), (ushort)cells[i].Length);
            offset += cells[i].Length;
        }
        bytes.AddRange(head);
        foreach (var cell in cells)
        {
            bytes.AddRange(cell);
        }
        return [.. bytes];
    }

    private static byte[] I32(int value)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, value);
        return b;
    }

    private static byte[] U16(int value)
    {
        var b = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)value);
        return b;
    }

    private static byte[] F32(float value)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteSingleLittleEndian(b, value);
        return b;
    }

    private static byte[] Str(string value) => [.. Encoding.ASCII.GetBytes(value), 0];

    // A point row of 34 cells with the columns the builder reads set.
    private static byte[][] Point(string name, int type, int map, (int Flag, int Switch) first, (int Flag, int Switch) second,
        int roadValue, string script = "GoTo_test")
    {
        var row = Enumerable.Range(0, TravelRegionBuilder.PointColumns).Select(_ => I32(0)).ToArray();
        row[0] = Str(name);
        row[4] = U16(type);
        row[5] = I32(first.Flag);
        row[6] = I32(second.Flag);
        row[7] = I32(first.Switch);
        row[8] = I32(second.Switch);
        row[11] = I32(map);
        row[13] = Str(script);
        row[15] = F32(100.5f);
        row[16] = F32(200f);
        row[25] = I32(900);
        row[33] = I32(roadValue);
        return row;
    }

    // A path row of 110 cells with the columns the builder reads set.
    private static byte[][] Path(int from, int to, (int Flag, int Switch) first, (int Flag, int Switch) second, int type,
        int roadValue)
    {
        var row = Enumerable.Range(0, TravelRegionBuilder.PathColumns).Select(_ => I32(0)).ToArray();
        row[0] = U16(from);
        row[1] = U16(to);
        row[3] = I32(first.Flag);
        row[4] = I32(second.Flag);
        row[5] = I32(first.Switch);
        row[6] = I32(second.Switch);
        row[8] = I32(type);
        row[22] = I32(901);
        row[49] = I32(roadValue);
        return row;
    }

    [Fact]
    public void ACellTableReadsCellsByRowAndColumn()
    {
        var table = CellTable.Parse(Table(3, [[I32(-1), U16(37), Str("abc")], [F32(1.5f), [7], Str("-1")]]));

        Assert.NotNull(table);
        Assert.Equal(3, table.Columns);
        Assert.Equal(2, table.Rows);
        Assert.Equal(-1, table.Number(0, 0));
        Assert.Equal(37, table.Number(0, 1));
        Assert.Equal("abc", table.Text(0, 2));
        Assert.Null(table.Text(0, 0));
        Assert.Equal(1.5f, table.Real(1, 0));
        Assert.Equal(7, table.Number(1, 1));
        Assert.Equal("-1", table.Text(1, 2));
    }

    [Fact]
    public void AnEmptyTableHasNoRows()
    {
        var table = CellTable.Parse([2, 0, 0, 0]);

        Assert.NotNull(table);
        Assert.Equal(0, table.Rows);
    }

    [Fact]
    public void ATableWhoseCellRunsPastTheEndOrWhoseCellsDontFillRowsIsRefused()
    {
        var good = Table(2, [[I32(1), I32(2)]]);

        Assert.Null(CellTable.Parse(good[..^1]));
        Assert.Null(CellTable.Parse(Table(2, [[I32(1), I32(2), I32(3)]])));
        Assert.Null(CellTable.Parse([1, 0]));
    }

    [Fact]
    public void TheFirstFlagIsNeededWhenItsSwitchIsOnAndNeededOffWhenItIsOff()
    {
        Assert.Equal([7201], TravelCondition.From(7201, 1, -1, 1).Needs);
        Assert.Equal([7201], TravelCondition.From(7201, 0, -1, 1).NeedsOff);
    }

    [Fact]
    public void TheSecondFlagIsNeededOffWhenItsSwitchIsOnAndNeededWhenItIsOff()
    {
        var on = TravelCondition.From(4459, 1, 4463, 1);
        var off = TravelCondition.From(7025, 1, 7025, 0);

        Assert.Equal([4459], on.Needs);
        Assert.Equal([4463], on.NeedsOff);
        Assert.Equal([7025, 7025], off.Needs);
        Assert.Empty(off.NeedsOff);
    }

    [Fact]
    public void NoFlagAndFlagsPastTheGamesBoundAreNotTested()
    {
        var when = TravelCondition.From(-1, 1, 0x3ca1, 0);

        Assert.Empty(when.Needs);
        Assert.Empty(when.NeedsOff);
        Assert.False(when.Disabled);
    }

    [Theory]
    [InlineData(6898, true)]
    [InlineData(6899, true)]
    [InlineData(6897, false)]
    [InlineData(6900, false)]
    public void Flags6898And6899DisableTheRow(int first, bool disabled)
    {
        Assert.Equal(disabled, TravelCondition.From(first, 1, -1, 1).Disabled);
    }

    [Fact]
    public void ADisabledRowDoesNotListItsMarkerFlag()
    {
        var when = TravelCondition.From(6898, 1, 4463, 1);

        Assert.Empty(when.Needs);
        Assert.Equal([4463], when.NeedsOff);
    }

    [Fact]
    public void CellsOfOtherShapesReadAsNothing()
    {
        var table = CellTable.Parse(Table(3, [[[1, 2, 3], [0x41, 0x01, 0], I32(5)]]))!;

        Assert.Equal(0, table.Number(0, 0));
        Assert.Equal(0f, table.Real(0, 0));
        Assert.Null(table.Text(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.Cell(0, 3));
    }

    [Theory]
    [InlineData]
    [InlineData("base.cpk", "--bogus")]
    [InlineData("sub/base.cpk")]
    [InlineData("base.bin")]
    [InlineData("--out-dir")]
    public void BadArgumentsAreAUsageError(params string[] args)
    {
        var error = new StringWriter();

        var code = TravelNetworkCommand.Run(args, _ => null, TextWriter.Null, error);

        Assert.Equal(2, code);
        Assert.Contains("usage: travel-network", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ARegionHasItsDestinationsWithFieldsAndItsRoutes()
    {
        var points = CellTable.Parse(Table(TravelRegionBuilder.PointColumns, [
            Point("SPOT_00", 0, 1, (-1, 1), (-1, 1), 1),
            Point("SPOT_01", 6, 138, (4459, 1), (-1, 1), 2),
            Point("SPOT_02", 8, -1, (6898, 1), (-1, 1), 3),
        ]))!;
        var paths = CellTable.Parse(Table(TravelRegionBuilder.PathColumns, [
            Path(0, 1, (4459, 1), (4463, 1), 1, 2),
        ]))!;

        var region = TravelRegionBuilder.Build("Test", points, paths,
            map => map switch { 1 => "f_0001_001", 138 => "f_0150_002", _ => null }, f => f == "f_0001_001");

        Assert.NotNull(region);
        Assert.Equal(3, region.Destinations.Count);
        var fort = region.Destinations[1];
        Assert.Equal((1, 6, 138, "f_0150_002", false, "SPOT_01", "GoTo_test"),
            (fort.Id, fort.Type, fort.Map, fort.Field, fort.Released, fort.Name, fort.Script));
        Assert.Equal((100.5f, 200f, 900, 2), (fort.X, fort.Y, fort.RoadMap, fort.RoadValue));
        Assert.Equal([4459], fort.When.Needs);
        Assert.True(region.Destinations[0].Released);
        Assert.Null(region.Destinations[2].Field);
        Assert.True(region.Destinations[2].When.Disabled);
        var route = Assert.Single(region.Routes);
        Assert.Equal((0, 0, 1, 1, 901, 2), (route.Id, route.From, route.To, route.Type, route.RoadMap, route.RoadValue));
        Assert.Equal([4459], route.When.Needs);
        Assert.Equal([4463], route.When.NeedsOff);
    }

    // 0xf2e670 counts a route's points of type 10 as a day each (docs/findings/travel-network-static.md#days).
    [Theory]
    [InlineData(10, true)]
    [InlineData(6, false)]
    [InlineData(11, false)]
    public void APointOfType10IsACamp(int type, bool camp)
    {
        var points = CellTable.Parse(Table(TravelRegionBuilder.PointColumns, [Point("SPOT_00", type, 461, (-1, 1), (-1, 1), 3)]))!;
        var paths = CellTable.Parse(Table(TravelRegionBuilder.PathColumns, []))!;

        var region = TravelRegionBuilder.Build("Test", points, paths, _ => null, _ => false);

        Assert.Equal(camp, Assert.Single(region!.Destinations).Camp);
    }

    // The scripts name path types 1 and 2: setOnTravelPath sets FLD_TRAVEL_ON_KUURO for 1, travelIsOnSeaRoute is
    // true for 2 (docs/findings/travel-network-static.md#path-types).
    [Theory]
    [InlineData(0, "land")]
    [InlineData(1, "air")]
    [InlineData(2, "sea")]
    [InlineData(3, null)]
    public void APathTypeNamesItsWay(int type, string? way)
    {
        var points = CellTable.Parse(Table(TravelRegionBuilder.PointColumns, [Point("SPOT_00", 0, 1, (-1, 1), (-1, 1), 1)]))!;
        var paths = CellTable.Parse(Table(TravelRegionBuilder.PathColumns, [Path(0, 0, (-1, 1), (-1, 1), type, 1)]))!;

        var region = TravelRegionBuilder.Build("Test", points, paths, _ => null, _ => false);

        Assert.Equal(way, Assert.Single(region!.Routes).Way);
    }

    [Fact]
    public void ARegionWithOtherColumnsIsNotBuilt()
    {
        var points = CellTable.Parse(Table(2, [[I32(0), I32(0)]]))!;
        var paths = CellTable.Parse(Table(2, [[I32(0), I32(0)]]))!;

        Assert.Null(TravelRegionBuilder.Build("Test", points, paths, _ => null, _ => false));
    }

    [Fact]
    public void GenerateWritesEachRegionAndAnIndexWithFormatAndBuild()
    {
        var point = Table(TravelRegionBuilder.PointColumns, [Point("SPOT_00", 0, 1, (7201, 1), (-1, 1), 1)]);
        var path = Table(TravelRegionBuilder.PathColumns, [Path(0, 0, (7201, 1), (-1, 1), 0, 1)]);
        var written = new Dictionary<string, string>();

        var entries = TravelNetworkCommand.Generate(
            p => p.Contains("_Grand_", StringComparison.Ordinal) ? (p.EndsWith("_point.bin", StringComparison.Ordinal) ? point : path) : null,
            _ => "f_0001_001", _ => true, (name, json) => written[name] = json);

        Assert.Equal("parsed", entries.Regions.Single(e => e.Region == "Grand").Status);
        Assert.Equal("failed", entries.Regions.Single(e => e.Region == "Martyra").Status);
        Assert.Equal("unused", entries.Regions.Single(e => e.Region == "Paran").Status);
        using var grand = JsonDocument.Parse(written["grand.json"]);
        Assert.Equal(TravelNetworkJson.Format, grand.RootElement.GetProperty("format").GetInt32());
        Assert.Equal(TravelNetworkJson.Build, grand.RootElement.GetProperty("build").GetString());
        var destination = grand.RootElement.GetProperty("destinations")[0];
        Assert.Equal("f_0001_001", destination.GetProperty("field").GetString());
        Assert.Equal(7201, destination.GetProperty("needs")[0].GetInt32());
        Assert.False(destination.TryGetProperty("disabled", out _));
        Assert.Equal(TravelNetworkJson.Source, grand.RootElement.GetProperty("source").GetString());
        var unverified = grand.RootElement.GetProperty("unverified").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("roadValue", unverified);
        Assert.DoesNotContain("days", unverified);
        Assert.False(destination.TryGetProperty("days", out _));
        Assert.Equal((1, false), (destination.GetProperty("roadValue").GetInt32(), destination.GetProperty("camp").GetBoolean()));
        var route = grand.RootElement.GetProperty("routes")[0];
        Assert.Equal((0, 0, 901, 1), (route.GetProperty("from").GetInt32(), route.GetProperty("type").GetInt32(),
            route.GetProperty("roadMap").GetInt32(), route.GetProperty("roadValue").GetInt32()));
        Assert.Equal(TravelNetworkJson.OnePathTripDays, route.GetProperty("days").GetInt32());
        Assert.Equal("land", route.GetProperty("way").GetString());
        Assert.Equal(7201, route.GetProperty("needs")[0].GetInt32());
        using var index = JsonDocument.Parse(written["index.json"]);
        Assert.Equal(TravelNetworkJson.Build, index.RootElement.GetProperty("build").GetString());
        Assert.Equal(1, index.RootElement.GetProperty("regions")[0].GetProperty("destinations").GetInt32());
    }

    [Fact]
    public void FieldsByMapSkipsMapsWithNoField()
    {
        var fields = TravelNetworkCommand.FieldsByMap(
            """{"maps": [{"map": 0, "field": null}, {"map": 1, "field": "f_0001_001"}]}""");

        Assert.Equal("f_0001_001", Assert.Single(fields).Value);
    }
}
