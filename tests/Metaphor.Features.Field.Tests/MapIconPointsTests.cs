namespace Metaphor.Features.Field.Tests;

/// <summary>A field map's icon-point file (#652): a <c>0x14</c>-byte header with the count at <c>+0xc</c> and the first
/// entry at <c>+0x10</c>, then <c>0x34</c>-byte entries with a <c>u16</c> position, a kind and an index. Made-up bytes
/// only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class MapIconPointsTests
{
    internal static byte[] File(params (int X, int Y, int Kind, int Index)[] points) => File(0x14, points);

    internal static byte[] File(int first, params (int X, int Y, int Kind, int Index)[] points)
    {
        var bytes = new byte[first + (points.Length * MapIconPoints.EntrySize)];
        BitConverter.GetBytes(1).CopyTo(bytes, 0);
        BitConverter.GetBytes(1).CopyTo(bytes, 4);
        BitConverter.GetBytes(points.Length).CopyTo(bytes, 0xc);
        BitConverter.GetBytes(first).CopyTo(bytes, 0x10);
        for (var i = 0; i < points.Length; i++)
        {
            var at = first + (i * MapIconPoints.EntrySize);
            BitConverter.GetBytes(1).CopyTo(bytes, at);
            BitConverter.GetBytes((ushort)points[i].X).CopyTo(bytes, at + 4);
            BitConverter.GetBytes((ushort)points[i].Y).CopyTo(bytes, at + 6);
            BitConverter.GetBytes(points[i].Kind).CopyTo(bytes, at + 0xc);
            BitConverter.GetBytes(points[i].Index).CopyTo(bytes, at + 0x10);
            "Made_Up_Name"u8.ToArray().CopyTo(bytes, at + 0x14);
        }
        return bytes;
    }

    [Fact]
    public void ParseReadsEachEntrysPositionKindAndIndex()
    {
        var points = MapIconPoints.Parse(File((1478, 1025, 4, 9), (60000, 94, 5, 0)));

        Assert.Equal([new MapIconPoint(1478, 1025, 4, 9), new MapIconPoint(60000, 94, 5, 0)], points);
    }

    [Fact]
    public void ParseStartsAtTheHeadersFirstEntryOffset()
    {
        var points = MapIconPoints.Parse(File(0x20, (7, 8, 4, 2)));

        Assert.Equal([new MapIconPoint(7, 8, 4, 2)], points);
    }

    [Fact]
    public void AnEmptyFileHasNoPoints() => Assert.Empty(MapIconPoints.Parse(File())!);

    [Fact]
    public void ParseRefusesWhatIsntAnIconPointFile()
    {
        Assert.Null(MapIconPoints.Parse(new byte[0x13]));
        Assert.Null(MapIconPoints.Parse(File(0x10, (1, 2, 4, 3))));
        var shortened = File((1, 2, 4, 3));
        Assert.Null(MapIconPoints.Parse(shortened.AsSpan(0, shortened.Length - 1)));
        var huge = File();
        BitConverter.GetBytes(uint.MaxValue).CopyTo(huge, 0xc);
        Assert.Null(MapIconPoints.Parse(huge));
        var past = File();
        BitConverter.GetBytes(0x1000).CopyTo(past, 0x10);
        Assert.Null(MapIconPoints.Parse(past));
    }

    [Fact]
    public void PathsAndNamesFollowTheExesFormat()
    {
        Assert.Equal("COMMON/field/source/layout/map_icon_point/mip_0001_002_000.dat", MapIconPoints.ArchivePath(1, 2, 0));
        Assert.Equal("COMMON/field/source/layout/map_icon_point/mip_0030_001_001.dat", MapIconPoints.ArchivePath(30, 1, 1));
        Assert.Equal("f_0153_002", MapIconPoints.FieldName(153, 2));
    }

    [Fact]
    public void DescribeWritesNumbersOnly()
    {
        Assert.Equal("(1478,1025 k=4 i=9) (7,8 k=5 i=0)",
            MapIconPoints.Describe([new(1478, 1025, 4, 9), new(7, 8, 5, 0)]));
        Assert.Equal("none", MapIconPoints.Describe([]));
    }

    // exist_mipoint.dat: a 0xc-byte header (1, the count, the first entry's offset), then u16 triples a, b, c.
    internal static byte[] Existing(params (int A, int B, int C)[] files)
    {
        var bytes = new byte[0xc + (files.Length * 6)];
        BitConverter.GetBytes(1).CopyTo(bytes, 0);
        BitConverter.GetBytes(files.Length).CopyTo(bytes, 4);
        BitConverter.GetBytes(0xc).CopyTo(bytes, 8);
        for (var i = 0; i < files.Length; i++)
        {
            BitConverter.GetBytes((ushort)files[i].A).CopyTo(bytes, 0xc + (i * 6));
            BitConverter.GetBytes((ushort)files[i].B).CopyTo(bytes, 0xc + (i * 6) + 2);
            BitConverter.GetBytes((ushort)files[i].C).CopyTo(bytes, 0xc + (i * 6) + 4);
        }
        return bytes;
    }

    [Fact]
    public void TheVariantListGroupsEachFieldsVariantsInFileOrder()
    {
        var list = MapIconPoints.ParseExisting(Existing((1, 1, 0), (150, 2, 0), (150, 2, 2), (153, 4, 3)));

        Assert.Equal([0, 2], list![(150, 2)]);
        Assert.Equal([3], list[(153, 4)]);
        Assert.Equal(3, list.Count);
        Assert.Null(MapIconPoints.ParseExisting(new byte[0xb]));
        var past = Existing((1, 1, 0));
        BitConverter.GetBytes(2).CopyTo(past, 4);
        Assert.Null(MapIconPoints.ParseExisting(past));
    }

    [Fact]
    public void TheSourceReadsEveryListedVariantOnceAndNoOther()
    {
        // #652: the fort keeps dungeon row 2 in _000 and rows 3 and 4 in _002; the game loads both.
        var reads = new List<string>();
        var lines = new List<string>();
        var archive = new Dictionary<string, byte[]>
        {
            [MapIconPoints.ExistingPath] = Existing((150, 2, 0), (150, 2, 2), (153, 3, 2)),
            [MapIconPoints.ArchivePath(150, 2, 0)] = File((824, 1145, 5, 2)),
            [MapIconPoints.ArchivePath(150, 2, 1)] = File((1, 1, 5, 9)),
            [MapIconPoints.ArchivePath(150, 2, 2)] = File((1108, 698, 5, 3), (1588, 762, 5, 4)),
            [MapIconPoints.ArchivePath(153, 3, 2)] = File((1563, 319, 5, 14)),
            [MapIconPoints.ArchivePath(1, 1, 0)] = File((1, 1, 4, 1)),
        };
        var source = new MapIconPointSource(path =>
        {
            reads.Add(path);
            return archive.GetValueOrDefault(path);
        }, lines.Add, run: Inline);

        var fort = source.For(150, 2);
        var again = source.For(150, 2);
        var noZero = source.For(153, 3);
        var unlisted = source.For(1, 1);

        Assert.Equal([new MapIconPoint(824, 1145, 5, 2), new(1108, 698, 5, 3, 2), new(1588, 762, 5, 4, 2)], fort!.Points);
        Assert.Equal([0, 2], fort.Variants);
        Assert.Same(fort, again);
        Assert.Equal([new MapIconPoint(1563, 319, 5, 14, 2)], noZero!.Points);
        Assert.Empty(unlisted!.Points);
        Assert.Equal(
            [MapIconPoints.ExistingPath, MapIconPoints.ArchivePath(150, 2, 0), MapIconPoints.ArchivePath(150, 2, 2),
                MapIconPoints.ArchivePath(153, 3, 2)],
            reads);
        Assert.Contains(lines, line => line.StartsWith("objective: f_0150_002: 3 icon points (variants 0,2)", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("objective: f_0001_001: 0 icon points (no file)", StringComparison.Ordinal));
    }

    [Fact]
    public void AnUnreadableVariantLosesOnlyItsOwnPoints()
    {
        var lines = new List<string>();
        var archive = new Dictionary<string, byte[]>
        {
            [MapIconPoints.ExistingPath] = Existing((150, 2, 0), (150, 2, 2)),
            [MapIconPoints.ArchivePath(150, 2, 0)] = [1, 2, 3],
            [MapIconPoints.ArchivePath(150, 2, 2)] = File((1108, 698, 5, 3)),
        };
        var source = new MapIconPointSource(path => archive.GetValueOrDefault(path), lines.Add, run: Inline);

        Assert.Equal([new MapIconPoint(1108, 698, 5, 3, 2)], source.For(150, 2)!.Points);
        Assert.Equal([2], source.For(150, 2)!.Variants);
        Assert.Contains("objective: f_0150_002: variant 0 unreadable", lines);
    }

    [Fact]
    public void AVariantListThatThrowsFallsBackToVariantZero()
    {
        var lines = new List<string>();
        var source = new MapIconPointSource(
            path => path == MapIconPoints.ExistingPath ? throw new IOException("locked") : File((1, 2, 4, 3)), lines.Add,
            run: Inline);

        Assert.Equal([0], source.For(1, 1)!.Variants);
        Assert.Contains("objective: can't read the variant list: IOException", lines);
    }

    [Fact]
    public void WithoutAVariantListOnlyVariantZeroIsRead()
    {
        var reads = new List<string>();
        var lines = new List<string>();
        var source = new MapIconPointSource(path =>
        {
            reads.Add(path);
            return path.EndsWith("_000.dat", StringComparison.Ordinal) ? File((1, 2, 4, 3)) : File();
        }, lines.Add, run: Inline);

        Assert.Equal([new MapIconPoint(1, 2, 4, 3)], source.For(1, 1)!.Points);
        Assert.Equal([0], source.For(1, 1)!.Variants);
        Assert.Equal([MapIconPoints.ExistingPath, MapIconPoints.ArchivePath(1, 1, 0)], reads);
        Assert.Contains("objective: no readable variant list, reading variant 0 only", lines);
    }

    [Fact]
    public void AFieldWithNoFileHasNoPointsAndAnUnreadableOneNone()
    {
        var lines = new List<string>();
        var source = new MapIconPointSource(
            path => path.Contains("0002_", StringComparison.Ordinal) ? [1, 2, 3] : null, lines.Add, run: Inline);

        Assert.Empty(source.For(1, 1)!.Points);
        Assert.Null(source.For(2, 1));
        Assert.Contains("objective: f_0002_001: icon points unreadable", lines);
    }

    [Fact]
    public void AReadStillRunningIsNullAndLoading()
    {
        var gate = new TaskCompletionSource<FieldIconPoints?>();
        var source = new MapIconPointSource(_ => File(), _ => { }, run: _ => gate.Task);

        Assert.False(source.Loading(1, 1));
        Assert.Null(source.For(1, 1));
        Assert.True(source.Loading(1, 1));

        gate.SetResult(new FieldIconPoints([], []));

        Assert.False(source.Loading(1, 1));
        Assert.NotNull(source.For(1, 1));
    }

    [Fact]
    public void AReadThatThrowsIsLoggedAndLeavesTheFieldWithout()
    {
        var lines = new List<string>();
        var source = new MapIconPointSource(_ => throw new IOException("locked"), lines.Add, run: Inline);

        Assert.Null(source.For(1, 1));
        Assert.Contains("objective: f_0001_001: can't read the archive: IOException", lines);
    }

    internal static Task<FieldIconPoints?> Inline(Func<FieldIconPoints?> load) => Task.FromResult(load());
}
