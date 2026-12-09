namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The chapter 1 similarity score's pieces (#1871): a session's trail cut into stretches of one row on one map,
/// and the overlap of two traces.</summary>
[Trait("Category", "Unit")]
public sealed class SimilarityTests
{
    [Fact]
    public void ATrailIsCutAtEachChangeOfRowOrMapAndShortOrUnwantedStretchesAreDropped()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-trail-").FullName;
        try
        {
            var session = Directory.CreateDirectory(Path.Combine(folder, "2026-12-05 23.10.15")).FullName;
            var lines = new List<string> { """{"ms":1,"why":"start","map":null,"row":null,"x":null,"y":null,"z":null}""" };
            lines.AddRange(Enumerable.Range(0, 6).Select(i => Line(100 + i, row: 2, map: 1, x: i * 100)));
            lines.AddRange(Enumerable.Range(0, 6).Select(i => Line(200 + i, row: 2, map: 3, x: i * 100)));
            lines.AddRange(Enumerable.Range(0, 2).Select(i => Line(300 + i, row: 2, map: 1, x: 0)));
            lines.AddRange(Enumerable.Range(0, 6).Select(i => Line(400 + i, row: 4, map: 1, x: 0)));
            File.WriteAllLines(Path.Combine(session, "trail.txt"), lines);

            var stretches = Similarity.Stretches(folder, new HashSet<int> { 2 });

            Assert.Equal([(2, 1), (2, 3)], stretches.Select(stretch => (stretch.Row, stretch.Map)));
            Assert.Equal(("2026-12-05 23.10.15", 5, 500.0), (stretches[0].Session, stretches[0].Milliseconds, stretches[0].Length));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void OverlapIsTheShareOfPointsNearTheOtherTrace()
    {
        (float, float)[] real = [(0, 0), (0, 1000), (0, 2000), (0, 3000)];
        (float, float)[] walked = [(100, 0), (100, 1000), (2000, 2000)];

        Assert.Equal(2 / 3.0, Similarity.Covered(walked, real), 6);
        Assert.Equal(0.5, Similarity.Covered(real, walked), 6);
        Assert.Equal(0, Similarity.Covered([], real));
    }

    private static string Line(long ms, int row, int map, float x) => string.Create(
        System.Globalization.CultureInfo.InvariantCulture,
        $$"""{"ms":{{ms}},"why":"move","map":{{map}},"row":{{row}},"x":{{x}},"y":0,"z":0}""");
}
