using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The guidance report's enemy areas and sight flags (#2212), over a made-up field.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceEnemiesTests
{
    // Two walkable areas; enemy_000 to enemy_002 and enemy_004 on the first, enemy_003 on the second.
    private const string Model = """
        {"fields": [{"field": "f_0001_001", "maps": [1], "nav": {"cells": 100},
          "areas": [{"id": 0, "cells": 90, "min": [-9000, 0, -9000], "max": [9000, 0, 9000]},
            {"id": 1, "cells": 10, "min": [-9000, 2000, -9000], "max": [9000, 2000, 9000]}],
          "volumes": [], "arrivals": [], "doors": [],
          "objects": [{"kind": "enemy", "name": "enemy_000", "at": [0, 0, 0], "area": 0},
            {"kind": "enemy", "name": "enemy_001", "at": [5000, 0, 0], "area": 0},
            {"kind": "enemy", "name": "enemy_002", "at": [-5000, 0, 0], "area": 0},
            {"kind": "enemy", "name": "enemy_003", "at": [0, 2000, 0], "area": 1},
            {"kind": "enemy", "name": "enemy_004", "at": [0, 0, 8000], "area": 0}],
          "markers": [{"kind": 4, "index": 3, "variant": 0, "x": 0, "z": 300, "ground": true, "areas": [0], "levels": 1}]}]}
        """;

    // enemy_000 faces +z with a 90 degree cone of 1,000; enemy_001 roams (kind 10, no anchor); enemy_002 has no row;
    // enemy_003 stands a floor up; enemy_004 is kind 10 but anchored, so it stands.
    private const string Enemies = """
        {"fields": [{"field": "f_0001_001", "spawns": [
          {"id": 0, "name": "enemy_000", "at": [0, 0, 0], "facing": 0, "variants": [{"encounter": 1, "ai": 7, "kind": 0, "anchor": -1}]},
          {"id": 1, "name": "enemy_001", "at": [5000, 0, 0], "facing": 0, "variants": [{"encounter": 2, "ai": 8, "kind": 10, "anchor": -1}]},
          {"id": 2, "name": "enemy_002", "at": [-5000, 0, 0], "facing": 0, "variants": []},
          {"id": 3, "name": "enemy_003", "at": [0, 2000, 0], "facing": 0, "variants": [{"encounter": 2, "ai": 8, "kind": 0, "anchor": -1}]},
          {"id": 4, "name": "enemy_004", "at": [0, 0, 8000], "facing": 90, "variants": [{"encounter": 0, "ai": 7, "kind": 10, "anchor": 4}]}
        ], "unplaced": []}],
          "sight": [{"ai": 7, "radius": 1000, "angle": 90}, {"ai": 8, "radius": 2000, "angle": 360}],
          "encounters": [{"id": 0, "enemies": []}, {"id": 1, "enemies": [11, 12]}, {"id": 2, "enemies": [13]}],
          "enemies": [{"id": 11, "level": 3}, {"id": 12, "level": 5}, {"id": 13, "level": 9}]}
        """;

    private static GuidanceInputs Inputs(params string[] waypoints) => new(
        new Dictionary<string, string> { ["f_0001_001"] = Model },
        $$"""{"waypoints": [{{string.Join(", ", waypoints)}}]}""",
        """{"chapters": [{"chapter": 1, "maps": [{"map": 1, "field": "f_0001_001"}]}]}""", null, null,
        FieldEnemies: Enemies);

    private static string Waypoint(float x, float z, float? y = 0) => FormattableString.Invariant(
        $$"""{"field": "f_0001_001", "row": 2, "x": {{x}}, {{(y is { } h ? FormattableString.Invariant($"\"y\": {h}, ") : "")}}"z": {{z}}}""");

    private static List<string> Flags(GuidanceInputs inputs) => [.. GuidanceReport.Build(inputs)
        .Where(l => l.Check == GuidanceReport.EnemySight && l.Detail.Contains("waypoint", StringComparison.Ordinal))
        .Select(l => l.Detail)];

    [Fact]
    public void SpawnsAreGroupedByWalkableAreaWithTheirSightAndLevels()
    {
        var areas = GuidanceEnemies.Areas(Inputs());

        Assert.Equal(2, areas.Count);
        var (low, high) = (areas[0], areas[1]);
        Assert.Equal(("f_0001_001", 0, 1), (low.Field, low.Area, low.Chapter));
        Assert.Equal(["enemy_000", "enemy_004"], low.Standing);
        Assert.Equal(["enemy_001"], low.Roaming);
        Assert.Equal(["enemy_002"], low.Unfilled);
        Assert.Equal((1000, 2000), low.Sight);
        Assert.Equal((3, 9), low.Levels);
        Assert.Equal(1, high.Area);
        Assert.Equal(["enemy_003"], high.Standing);
        Assert.Equal((9, 9), high.Levels);
    }

    [Fact]
    public void AWaypointInAStandingEnemysConeIsFlagged()
    {
        var flag = Assert.Single(Flags(Inputs(Waypoint(0, 500))));

        Assert.Equal("row 2 waypoint at (0, 500) inside the sight radius of 1 standing: enemy_000 500 of 1000, in its cone", flag);
    }

    [Fact]
    public void AWaypointBehindAStandingEnemyWithinItsRadiusSaysSo() => Assert.EndsWith(
        "enemy_000 500 of 1000, outside its cone", Assert.Single(Flags(Inputs(Waypoint(0, -500)))), StringComparison.Ordinal);

    [Fact]
    public void AWaypointWithoutAHeightIsMatchedAcrossTheGroundOnly() =>
        Assert.Contains("of 2 standing", Assert.Single(Flags(Inputs(Waypoint(0, 500, null)))), StringComparison.Ordinal);

    [Theory]
    [InlineData(0, 1500)] // past the radius
    [InlineData(5000, 100)] // by a roaming enemy
    [InlineData(-5000, 100)] // by a spawn no row fills
    public void NoFlagAwayFromAStandingEnemy(float x, float z) => Assert.Empty(Flags(Inputs(Waypoint(x, z))));

    [Fact]
    public void AnObjectiveMarkerInSightIsFlagged() => Assert.Contains(GuidanceReport.Build(Inputs()),
        l => l.Check == GuidanceReport.EnemySight && l.Detail.StartsWith("kind 4 #3 marker at (0, 300)", StringComparison.Ordinal));

    [Theory]
    [InlineData("false", "1 standing: enemy_003")] // its own floor only
    [InlineData("true", "2 standing")] // the lowest floor reaches down without limit
    public void AMarkerWithAFloorIsSeenOnlyFromThatFloor(string lowest, string seen)
    {
        var inputs = Inputs();
        inputs = inputs with
        {
            Models = new Dictionary<string, string>
            {
                ["f_0001_001"] = Model.Replace("\"levels\": 1",
                    $"\"levels\": 2, \"floor\": 1500, \"floorTop\": 2500, \"lowest\": {lowest}", StringComparison.Ordinal),
            },
        };

        var line = Assert.Single(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.EnemySight);

        Assert.Contains(seen, line.Detail, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(100, 2000)] // enemy_000 is below the floor, enemy_003 on the next one up
    [InlineData(-2000, 0)] // enemy_000 stands where the next floor starts
    public void AMarkersFloorEndsWhereTheNextStarts(int floor, int top)
    {
        var inputs = Inputs() with
        {
            Models = new Dictionary<string, string>
            {
                ["f_0001_001"] = Model.Replace("\"levels\": 1",
                    FormattableString.Invariant($"\"levels\": 2, \"floor\": {floor}, \"floorTop\": {top}"), StringComparison.Ordinal),
            },
        };

        Assert.DoesNotContain(GuidanceReport.Build(inputs), l => l.Check == GuidanceReport.EnemySight);
    }

    [Fact]
    public void ALineNamesThreeEnemiesAndCountsTheRest()
    {
        var spawns = string.Join(", ", Enumerable.Range(0, 5).Select(i => FormattableString.Invariant(
            $$"""{"id": {{i}}, "name": "enemy_00{{i}}", "at": [{{i * 10}}, 0, 0], "facing": 0, "variants": [{"encounter": 1, "ai": 7, "kind": 0, "anchor": -1}]}""")));
        var enemies = $$"""
            {"fields": [{"field": "f_0001_001", "spawns": [{{spawns}}]}], "sight": [{"ai": 7, "radius": 1000, "angle": 360}],
              "encounters": [], "enemies": []}
            """;

        var flag = Assert.Single(Flags(Inputs(Waypoint(0, 500)) with { FieldEnemies = enemies }));

        Assert.Contains("of 5 standing: enemy_000 ", flag, StringComparison.Ordinal);
        Assert.DoesNotContain("enemy_003", flag, StringComparison.Ordinal);
        Assert.EndsWith("; 2 more", flag, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReportFileListsTheEnemyAreas()
    {
        using var doc = JsonDocument.Parse(GuidanceReportRun.Text(Inputs()).Json);

        var area = doc.RootElement.GetProperty("enemyAreas")[0];
        Assert.Equal("enemy_000", area.GetProperty("standing")[0].GetString());
        Assert.Equal(2000, area.GetProperty("sightRadius")[1].GetInt32());
        Assert.Equal(3, area.GetProperty("levels")[0].GetInt32());
    }
}
