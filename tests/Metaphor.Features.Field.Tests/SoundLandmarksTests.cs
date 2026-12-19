namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.objectiveSoundLandmarks</c> (#2259, testing): the objective key's target within
/// <see cref="SoundLandmarks.Reach"/> of a looping fire or water emitter of <c>data/fields/ambient/ambient.json</c> says
/// so after the target, "the objective, by the fire". Made-up fields, cues and positions only.</summary>
[Trait("Category", "Unit")]
public sealed class SoundLandmarksTests
{
    private const int Map = 7;
    private const string Field = "f_0001_002";

    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1")];
    private readonly HashSet<int> set = [0x1165];
    private bool on = true;

    // The objective's waypoint is at (1000, 1000); the emitters are made up around it.
    private string emitters = Emitter("fire", true, "[1300.0, 0.0, 1000.0]");

    private static string Emitter(string kind, bool loops, string at, string field = Field) => $$"""
        {"field": "{{field}}", "unplaced": 0, "bed": null, "emitters": [
          {"model": [1, 2], "from": "scene", "src": "asx", "cue": 1, "kind": "{{kind}}", "loops": {{(loops ? "true" : "false")}},
           "at": {{at}}, "spot": null, "near": -1.0, "far": -1.0, "mode": 1, "slots": [0]}
        ], "crowds": []}
        """;

    private SoundLandmarks Landmarks() => new(() => SoundEmitters.Parse($$"""
        {"format": 2, "build": "test", "source": "test", "unverified": [], "fields": [{{emitters}}]}
        """), () => on);

    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, map => map == Map ? (1, 2) : null,
        new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>()), [new(Field, 0, 1000, 1000)], sounds: Landmarks());

    private string? Name() => Guide().Find(Map, new FieldPose(-6000, 0, 0, 0)).Target!.Unit.Name;

    [Fact]
    public void ATargetNearALoopingFireSaysByTheFire() =>
        Assert.Equal("the objective, by the fire", Name());

    [Fact]
    public void ATargetNearLoopingWaterSaysByTheWater()
    {
        emitters = Emitter("water", true, "[1000.0, 0.0, 1400.0]");

        Assert.Equal("the objective, by the water", Name());
    }

    [Fact]
    public void TheNearestOfTwoKindsWins() =>
        Assert.Equal("the water", SoundEmitters.Parse("""
            {"format": 2, "fields": [{"field": "f_0001_002", "emitters": [
              {"kind": "fire", "loops": true, "at": [1450.0, 0.0, 1000.0]},
              {"kind": "water", "loops": true, "at": [1100.0, 0.0, 1000.0]}], "crowds": []}]}
            """).Near(Field, 1000, 1000, SoundLandmarks.Reach));

    [Fact]
    public void AFireBeyondTheReachSaysNothingExtra()
    {
        emitters = Emitter("fire", true, $"[{1000 + SoundLandmarks.Reach + 1}.0, 0.0, 1000.0]");

        Assert.Equal(ObjectiveGuide.TargetName, Name());
    }

    [Fact]
    public void AFireJustInsideTheReachCounts()
    {
        emitters = Emitter("fire", true, $"[{1000 + SoundLandmarks.Reach}.0, 0.0, 1000.0]");

        Assert.Equal("the objective, by the fire", Name());
    }

    [Fact]
    public void HeightDoesNotCountOnlyTheGround()
    {
        emitters = Emitter("fire", true, "[1000.0, 5000.0, 1000.0]");

        Assert.Equal("the objective, by the fire", Name());
    }

    [Theory]
    [InlineData("fire", false, "[1100.0, 0.0, 1000.0]")]
    [InlineData("machinery", true, "[1100.0, 0.0, 1000.0]")]
    [InlineData("cooking", true, "[1100.0, 0.0, 1000.0]")]
    [InlineData("fire", true, "null")]
    public void AOneShotAQuietKindOrAnUnplacedEmitterSaysNothingExtra(string kind, bool loops, string at)
    {
        emitters = Emitter(kind, loops, at);

        Assert.Equal(ObjectiveGuide.TargetName, Name());
    }

    [Fact]
    public void AFireOnAnotherFieldSaysNothingExtra()
    {
        emitters = Emitter("fire", true, "[1100.0, 0.0, 1000.0]", field: "f_0001_003");

        Assert.Equal(ObjectiveGuide.TargetName, Name());
    }

    [Fact]
    public void WithTheSettingOffTheTargetIsAsBefore()
    {
        on = false;

        Assert.Equal(ObjectiveGuide.TargetName, Name());
    }

    [Fact]
    public void TheSettingOffNeverReadsTheData()
    {
        var read = false;
        var landmarks = new SoundLandmarks(() =>
        {
            read = true;
            return SoundEmitters.Parse("""{"format": 2, "fields": []}""");
        }, () => false);

        Assert.Null(landmarks.Near(Field, 0, 0));
        Assert.False(read);
    }

    [Theory]
    [InlineData("""{"format": 1, "fields": []}""")]
    [InlineData("""{"format": 2}""")]
    [InlineData("""{"format": 2, "fields": [{"emitters": []}]}""")]
    [InlineData("""{"format": 2, "fields": [{"field": "f_0001_002", "emitters": [{"kind": "fire", "loops": true, "at": [1.0]}]}]}""")]
    [InlineData("not json")]
    public void AFileBreakingTheFormatIsRefused(string json) =>
        Assert.Throws<FormatException>(() => SoundEmitters.Parse(json));

    [Fact]
    public void TheShippedFileLoadsAndHasFireAndWater()
    {
        var problems = new List<string>();

        var shipped = SoundEmitters.Shipped(problems.Add);

        Assert.Empty(problems);
        Assert.Contains(shipped.Kinds, kind => kind == "fire");
        Assert.Contains(shipped.Kinds, kind => kind == "water");
    }
}
