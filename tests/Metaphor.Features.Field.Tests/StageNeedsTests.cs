using System.Text.Json;

namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.objectiveNeeds</c> (#2410, testing): while a stage's ending event still needs levers,
/// talks or sneak enemies on this map, the objective key leads to the nearest one and says how many are left. Made-up
/// maps, flags and positions, except the shipped file's bounds.</summary>
[Trait("Category", "Unit")]
public sealed class StageNeedsTests
{
    private const int Map = 7;

    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1")];
    private readonly HashSet<int> set = [0x1165, 0x3c3c];
    private readonly List<string> problems = [];
    private bool on = true;
    private int? unreadable;

    private static string Table(string kind) => $$"""
        {"format": 1, "needs": [
          {"map": 7, "kind": "{{kind}}", "on": ["0x3c3c"], "off": ["0x3c3d"], "things": [
            {"flag": "0x2d30", "at": [1000, 0, 0]}, {"flag": "0x2d31", "at": [3000, 0, 0]}]}]}
        """;

    private ObjectiveGuide Guide(string kind = "lever") => new(
        flag => flag == unreadable ? null : set.Contains(flag), () => rows, map => map is Map or 8 ? (1, 2) : null,
        new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>()), [new("f_0001_002", 0, -5000, 0)],
        needs: new StageNeeds(() => Table(kind), () => on, problems.Add));

    private (string? Name, float X) Target(string kind = "lever", int map = Map, float x = 0)
    {
        var unit = Guide(kind).Find(map, new FieldPose(x, 0, 0, 0)).Target!.Unit;
        return (unit.Name, unit.X);
    }

    [Theory]
    [InlineData("lever", "Lever, 2 left")]
    [InlineData("talk", "Talk to everyone here, 2 left")]
    [InlineData("sneak", "Sneak enemies left: 2")]
    public void TheNearestThingStillNeededIsNamedWithHowManyAreLeft(string kind, string name) =>
        Assert.Equal((name, 1000f), Target(kind));

    [Fact]
    public void AThingDoneIsLeftOutAndTheCountDrops()
    {
        set.Add(0x2d30);

        Assert.Equal(("Lever, 1 left", 3000f), Target());
    }

    [Fact]
    public void TheNearestFromWhereThePlayerStandsWins() => Assert.Equal(3000f, Target(x: 2400).X);

    [Fact]
    public void WithEveryThingDoneTheObjectiveLeadsAsBefore()
    {
        set.UnionWith([0x2d30, 0x2d31]);

        Assert.Equal((ObjectiveGuide.TargetName, -5000f), Target());
    }

    [Theory]
    [InlineData(0x3c3d, true)]
    [InlineData(0x3c3c, false)]
    public void ANeedOutsideItsStageLeadsNowhere(int flag, bool isSet)
    {
        _ = isSet ? set.Add(flag) : set.Remove(flag);

        Assert.Equal(ObjectiveGuide.TargetName, Target().Name);
    }

    [Theory]
    [InlineData(0x3c3c)]
    [InlineData(0x3c3d)]
    public void AStageFlagThatCantBeReadOpensNoNeed(int flag)
    {
        unreadable = flag;

        Assert.Equal(ObjectiveGuide.TargetName, Target().Name);
    }

    [Fact]
    public void AnotherMapAndTheSettingOffLeadAsBefore()
    {
        Assert.Equal(ObjectiveGuide.TargetName, Target(map: 8).Name);
        on = false;
        Assert.Equal(ObjectiveGuide.TargetName, Target().Name);
    }

    [Fact]
    public void StandingAtTheThingSaysSoWithItsName() =>
        Assert.Equal("Already at the objective: Lever, 2 left", Guide().Find(Map, new FieldPose(1000, 0, 0, 0)).Text);

    [Fact]
    public void ABrokenFileSaysSoAndLeadsAsBefore()
    {
        var needs = new StageNeeds(() => """{"needs": [{"map": 7}]}""", () => true, problems.Add);

        Assert.Null(needs.Nearest(Map, _ => true, new FieldPose(0, 0, 0, 0)));
        Assert.StartsWith(StageNeeds.FileName, Assert.Single(problems), StringComparison.Ordinal);
    }

    [Fact]
    public void TheShippedFileReadsAndHoldsNothingOfChapter1()
    {
        var json = StageNeeds.Shipped()!;
        new StageNeeds(() => json, () => true, problems.Add).Nearest(Map, _ => false, new FieldPose(0, 0, 0, 0));

        Assert.Empty(problems);
        using var document = JsonDocument.Parse(json);
        var needs = document.RootElement.GetProperty("needs").EnumerateArray().ToList();
        Assert.Equal(["lever", "sneak", "sneak", "sneak", "talk"],
            needs.Select(need => need.GetProperty("kind").GetString()).Order(StringComparer.Ordinal));
        // Chapter 1's dungeon maps end at 176.
        Assert.All(needs, need => Assert.True(need.GetProperty("map").GetInt32() > 176));
    }
}
