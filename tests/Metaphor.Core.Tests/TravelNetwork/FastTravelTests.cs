using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Metaphor.TravelNetwork;

namespace Metaphor.Core.Tests.TravelNetwork;

/// <summary>The fast travel list (#2195): the map shortcut table's rows and the file the tool writes from them.
/// Made-up rows, flags and maps.</summary>
[Trait("Category", "Unit")]
public sealed class FastTravelTests
{
    // A map shortcut row as the game stores it: ten u16 cells, four limit bytes, 16 bytes of id, a 32-byte name.
    private static byte[] Row(int map, int needs, int gate, int off1, int off2, string check, byte limit = 0)
    {
        var row = new byte[FastTravelTable.RowSize];
        ushort[] cells = [(ushort)map, 1, 0xffff, 0, 0, 0, (ushort)needs, (ushort)gate, (ushort)off1, (ushort)off2];
        for (var i = 0; i < cells.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(row.AsSpan(2 * i), cells[i]);
        }
        row[0x14] = limit;
        Encoding.ASCII.GetBytes(check).CopyTo(row, 0x28);
        return row;
    }

    private static byte[] Table(params byte[][] rows)
    {
        var bytes = new byte[FastTravelTable.HeaderSize + (rows.Length * FastTravelTable.RowSize)];
        "MAPSC"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), rows.Length);
        for (var i = 0; i < rows.Length; i++)
        {
            rows[i].CopyTo(bytes, FastTravelTable.HeaderSize + (i * FastTravelTable.RowSize));
        }
        return bytes;
    }

    [Fact]
    public void ARowHasItsMapItsFlagsItsGateAndItsCheck()
    {
        var points = FastTravelTable.Parse(Table(
                Row(27, 0xffff, 7, 4616, 0xffff, ""),
                Row(2, 7103, 0xffff, 0xffff, 4520, "check_town")),
            map => map == 2 ? "f_0001_002" : null, f => f == "f_0001_002");

        Assert.NotNull(points);
        Assert.Equal(2, points.Count);
        var first = points[0];
        Assert.Equal((0, 27, null, false), (first.Id, first.Map, first.Field, first.Released));
        Assert.Empty(first.Needs);
        Assert.Equal([4616], first.NeedsOff);
        Assert.Equal(7, first.Gate);
        Assert.Null(first.Check);
        var second = points[1];
        Assert.Equal((1, 2, "f_0001_002", true), (second.Id, second.Map, second.Field, second.Released));
        Assert.Equal([7103], second.Needs);
        Assert.Equal([4520], second.NeedsOff);
        Assert.Equal(-1, second.Gate);
        Assert.Equal("check_town", second.Check);
        Assert.False(second.Limited);
    }

    [Fact]
    public void ARowWithALimitByteSetIsLimited()
    {
        var points = FastTravelTable.Parse(Table(Row(1, 0xffff, 0xffff, 0xffff, 0xffff, "", limit: 1)), _ => null, _ => false);

        Assert.True(Assert.Single(points!).Limited);
    }

    [Theory]
    [InlineData("MAPSX", 1, 1)]
    [InlineData("MAPSC", 2, 1)]
    [InlineData("MAPSC", -1, 0)]
    public void ATableWithAnotherMagicOrACountItsBytesDontHoldIsRefused(string magic, int count, int rows)
    {
        var bytes = Table([.. Enumerable.Range(0, rows).Select(_ => Row(1, 0xffff, 0xffff, 0xffff, 0xffff, ""))]);
        Encoding.ASCII.GetBytes(magic).CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), count);

        Assert.Null(FastTravelTable.Parse(bytes, _ => null, _ => false));
    }

    [Fact]
    public void TheFileListsEachPointAndTheFlagsThatGateTheWholeList()
    {
        var points = FastTravelTable.Parse(Table(Row(2, 7103, 0xffff, 0xffff, 0xffff, "check_town")),
            _ => "f_0001_002", _ => true)!;

        using var json = JsonDocument.Parse(TravelNetworkJson.FastTravel(points));

        var root = json.RootElement;
        Assert.Equal(TravelNetworkJson.Format, root.GetProperty("format").GetInt32());
        Assert.Equal(TravelNetworkJson.Build, root.GetProperty("build").GetString());
        Assert.Equal(FastTravelTable.UnlockFlag, root.GetProperty("needs")[0].GetInt32());
        Assert.Equal(FastTravelTable.OffFlag, root.GetProperty("offWhen").GetInt32());
        var point = root.GetProperty("points")[0];
        Assert.Equal((0, 2, "f_0001_002", true), (point.GetProperty("id").GetInt32(), point.GetProperty("map").GetInt32(),
            point.GetProperty("field").GetString(), point.GetProperty("released").GetBoolean()));
        Assert.Equal(7103, point.GetProperty("needs")[0].GetInt32());
        Assert.Equal(0, point.GetProperty("needsOff").GetArrayLength());
        Assert.Equal("check_town", point.GetProperty("check").GetString());
        Assert.False(point.TryGetProperty("gate", out _));
        Assert.False(point.TryGetProperty("limited", out _));
    }

    [Fact]
    public void GenerateWritesTheFastTravelFileAndCountsItInTheIndex()
    {
        var table = Table(Row(2, 0xffff, 0xffff, 0xffff, 0xffff, ""), Row(3, 0xffff, 0xffff, 0xffff, 0xffff, ""));
        var written = new Dictionary<string, string>();

        TravelNetworkCommand.Generate(p => p == TravelNetworkCommand.FastTravelPath ? table : null, _ => null, _ => false,
            (name, json) => written[name] = json);

        using var file = JsonDocument.Parse(written[TravelNetworkJson.FastTravelFile]);
        Assert.Equal(2, file.RootElement.GetProperty("points").GetArrayLength());
        using var index = JsonDocument.Parse(written["index.json"]);
        var fast = index.RootElement.GetProperty("fastTravel");
        Assert.Equal(("parsed", 2), (fast.GetProperty("status").GetString(), fast.GetProperty("points").GetInt32()));
    }

    [Fact]
    public void AMissingTableIsAFailedFastTravelEntry()
    {
        var written = new Dictionary<string, string>();

        TravelNetworkCommand.Generate(_ => null, _ => null, _ => false, (name, json) => written[name] = json);

        Assert.False(written.ContainsKey(TravelNetworkJson.FastTravelFile));
        using var index = JsonDocument.Parse(written["index.json"]);
        Assert.Equal("failed", index.RootElement.GetProperty("fastTravel").GetProperty("status").GetString());
    }
}
