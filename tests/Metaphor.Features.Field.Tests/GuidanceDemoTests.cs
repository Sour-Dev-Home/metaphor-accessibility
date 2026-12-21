using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Announcements;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;
using Metaphor.GuidanceDemo;

namespace Metaphor.Features.Field.Tests;

/// <summary>The guidance demo's API (#2408) against the production code built here directly: the same made-up level and
/// inputs give the same routes, beeps and lines through the JSON the browser reads as through
/// <see cref="NavRoutePlanner"/> and <see cref="Beacon"/>.</summary>
[Trait("Category", "Unit")]
public sealed class GuidanceDemoTests
{
    private static readonly string Folder =
        Path.Combine(ObjectiveDataTests.RepositoryRoot(), "tools", "Metaphor.GuidanceDemo", "levels");

    private static readonly string LevelJson = File.ReadAllText(Path.Combine(Folder, "courtyard.json"));

    private static readonly ModSettings Session = ModSettings.Defaults.WithTesting(true);

    public static TheoryData<float, float, float, string> Routes() => new()
    {
        // From the start: round the wall to the ladder and up it to the door; and to the chest on the ground.
        { 125, 0, 125, "tower-door" },
        { 125, 0, 125, "chest" },
        // From the platform: down the ladder to the chest.
        { 1075, 800, 175, "chest" },
        // From inside the wall, and from off the level.
        { 575, 0, 275, "chest" },
        { -2000, 0, -2000, "tower-door" },
    };

    [Theory]
    [MemberData(nameof(Routes))]
    public void TheApisRouteIsThePlannersRoute(float x, float y, float z, string id)
    {
        var level = DemoLevel.Parse(LevelJson);
        var thing = level.Thing(id)!;
        var expected = Planner(level).Plan(level.Map, new(x, y, z), new(thing.Unit.X, thing.Unit.Y, thing.Unit.Z));
        var api = new GuidanceApi();
        api.Load(LevelJson);

        using var answer = JsonDocument.Parse(api.Plan(x, y, z, id));
        var root = answer.RootElement;

        Assert.Equal(expected.Outcome.ToString(), root.GetProperty("outcome").GetString());
        Assert.Equal(expected.Corners, [.. root.GetProperty("corners").EnumerateArray().Select(Point)]);
        Assert.Equal(
            expected.Crossings.Select(c => (c.Corner, c.Reach, c.Kind.ToString())),
            root.GetProperty("crossings").EnumerateArray().Select(c => (c.GetProperty("corner").GetInt32(),
                c.GetProperty("reach").GetSingle(), c.GetProperty("kind").GetString()!)));
        Assert.Equal(expected.Edge, root.GetProperty("edge").ValueKind == JsonValueKind.Null
            ? null : Point(root.GetProperty("edge")));
    }

    [Fact]
    public void TheRouteToTheDoorGoesRoundTheWallAndUpTheLadderClearOfTheJumpOff()
    {
        var api = new GuidanceApi();
        api.Load(LevelJson);

        using var answer = JsonDocument.Parse(api.Plan(125, 0, 125, "tower-door"));
        var root = answer.RootElement;
        var corners = root.GetProperty("corners").EnumerateArray().Select(Point).ToList();

        Assert.Equal("Found", root.GetProperty("outcome").GetString());
        Assert.Equal("Ladder", Assert.Single(root.GetProperty("crossings").EnumerateArray()).GetProperty("kind").GetString());
        // Through the wall's gap (rows 11 to 14, z 550 to 750) before the ladder.
        Assert.Contains(corners, c => c.Z is > 550 and < 750 && c.X is > 500 and < 650);
        // Clear of the jump-off box (x 375 to 475, z 575 to 675) by the agent's radius.
        Assert.DoesNotContain(corners, c => c.X is > 345 and < 505 && c.Z is > 545 and < 705);
        Assert.Equal(new Vector3(1025, 800, 75), corners[^1]);
    }

    [Fact]
    public void TheApisBeaconIsTheBeaconOnEveryTickOfTheWalk()
    {
        var level = DemoLevel.Parse(LevelJson);
        var walk = Walk();
        var thing = level.Thing(walk.Target)!;
        var field = new WalkField(level.Map, level.Start);
        var cues = new RecordingCues();
        var announcer = new RecordingAnnouncer();
        long now = 0;
        var beacon = new Beacon(
            field, cues, announcer, () => now, routes: Planner(level), run: plan => Task.FromResult(plan()),
            pauseOn: () => Session.IsOn(FieldFeature.GuidancePause), placement: Placement(),
            resumeOn: () => Session.IsOn(FieldFeature.GuidanceResume));
        var api = new GuidanceApi();
        api.Load(LevelJson);
        now = (long)walk.Poses[0][0];

        // As GuideControl starts guiding to a thing in the nearby list.
        beacon.Start(new BeaconTarget(thing.Unit, null));
        using (var started = JsonDocument.Parse(api.Guide(walk.Target, walk.Poses[0][0])))
        {
            Assert.Equal(Texts(announcer.Said), Texts(started.RootElement));
        }
        var spoken = new List<string>();
        var pulses = 0;
        foreach (var pose in walk.Poses)
        {
            var (held, silenced, said) = (cues.Held.Count, cues.Silenced, announcer.Said.Count);
            now = (long)pose[0];
            field.Pose = new FieldPose((float)pose[1], (float)pose[2], (float)pose[3], pose[4]);
            var target = beacon.Target;
            beacon.Tick();
            using var tick = JsonDocument.Parse(api.Tick(pose[0], pose[1], pose[2], pose[3], pose[4]));
            var frame = tick.RootElement;

            Assert.Equal(beacon.Active, frame.GetProperty("active").GetBoolean());
            Assert.Equal(cues.Silenced > silenced, frame.GetProperty("silenced").GetBoolean());
            Assert.Equal(beacon.Bearing, Number(frame, "bearing"));
            var far = beacon.Active && target is not null ? Nearby.Measure(field.Pose, target.Unit, null).Distance : (double?)null;
            Assert.Equal(far, Number(frame, "distance"));
            Assert.Equal(far is { } d ? Beacon.IntervalMilliseconds(d) : null, Number(frame, "intervalMs"));
            if (cues.Held.Count > held)
            {
                var tone = cues.Held[^1];
                var pulse = frame.GetProperty("pulse");
                Assert.Equal(tone.Hertz, pulse.GetProperty("hertz").GetDouble());
                Assert.Equal(tone.Pan, pulse.GetProperty("pan").GetDouble());
                Assert.Equal(tone.Volume, pulse.GetProperty("volume").GetInt32());
                Assert.Equal(tone.Muffled, pulse.GetProperty("muffled").GetBoolean());
                Assert.Equal(tone.Hrtf, pulse.GetProperty("hrtf").GetBoolean());
                Assert.Equal(tone.Bearing, pulse.GetProperty("bearing").GetDouble());
                Assert.Equal(tone.Elevation, pulse.GetProperty("elevation").GetDouble());
                pulses++;
            }
            else
            {
                Assert.Equal(JsonValueKind.Null, frame.GetProperty("pulse").ValueKind);
            }
            var lines = announcer.Said.Skip(said).ToList();
            Assert.Equal(Texts(lines), Texts(frame));
            spoken.AddRange(lines.Select(l => l.Text));
        }

        // The walk heard the beep, took the ladder when told and arrived.
        Assert.True(pulses > 3);
        Assert.Equal([Beacon.LadderText, "Reached Tower door"], spoken);
        Assert.False(beacon.Active);
    }

    [Fact]
    public void TheTranscriptIsTheApisAnswersInOrder()
    {
        var walkJson = File.ReadAllText(Path.Combine(Folder, "courtyard-walk.json"));
        var walk = Walk();
        var api = new GuidanceApi();
        var p = walk.Poses[0];
        List<string> expected =
        [
            api.Load(LevelJson), api.Plan(p[1], p[2], p[3], walk.Target), api.Guide(walk.Target, p[0]),
            .. walk.Poses.Select(q => api.Tick(q[0], q[1], q[2], q[3], q[4])),
        ];

        Assert.Equal(string.Concat(expected.Select(line => line + "\n")), GuidanceTranscript.Run(LevelJson, walkJson));
    }

    [Theory]
    [InlineData("{}", "missing map")]
    [InlineData("not json", null)]
    [InlineData(/*lang=json,strict*/ """{"map":1,"origin":[0,0,0],"cellSize":50,"climb":5,"floors":[{"height":0,"rows":["..."]}],"world":{"fields":[{"field":"f_0001_001"}]},"things":[],"start":{"at":[0,0,0],"heading":0}}""", "climb must be a number over 10")]
    [InlineData(/*lang=json,strict*/ """{"map":1,"origin":[0,0,0],"cellSize":50,"floors":[{"height":0,"rows":["..."]}],"world":{"fields":[{"field":"bad"}]},"things":[],"start":{"at":[0,0,0],"heading":0}}""", "the field's name must be f_<4 digits>_<3 digits>")]
    public void ALevelThatDoesNotReadGivesAnErrorAndNoLevel(string json, string? error)
    {
        var api = new GuidanceApi();

        using var loaded = JsonDocument.Parse(api.Load(json));
        using var planned = JsonDocument.Parse(api.Plan(0, 0, 0, "chest"));

        var message = loaded.RootElement.GetProperty("error").GetString();
        if (error is not null)
        {
            Assert.Equal(error, message);
        }
        Assert.Equal("no level loaded", planned.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public void TheLevelsFloorsAreTheWalkGraphsCells()
    {
        var level = DemoLevel.Parse(LevelJson);
        using var json = JsonDocument.Parse(LevelJson);
        var floors = json.RootElement.GetProperty("floors").EnumerateArray()
            .Select(f => (Height: f.GetProperty("height").GetSingle(),
                Rows: f.GetProperty("rows").EnumerateArray().Select(r => r.GetString()!).ToList()))
            .ToList();

        foreach (var (height, rows) in floors)
        {
            for (var z = 0; z < rows.Count; z++)
            {
                for (var x = 0; x < rows[z].Length; x++)
                {
                    // A cell's middle, 50 units a cell from the origin at 0, looked for within a step of its floor.
                    var cell = level.Graph.CellAt(new Vector3((x * 50) + 25, height, (z * 50) + 25), 5);
                    Assert.Equal(rows[z][x] == '.', cell is not null);
                    if (cell is { } walkable)
                    {
                        Assert.Equal(new Vector3((x * 50) + 25, height, (z * 50) + 25), level.Graph.Centre(walkable));
                    }
                }
            }
        }
        // The floors join only where the world model says: no walkable step from the ground onto the platform.
        var below = level.Graph.CellAt(new Vector3(825, 0, 125), 5)!.Value;
        Assert.DoesNotContain(level.Graph.Neighbours(below), n => level.Graph.Centre(n.Cell).Y > 0);
    }

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.PositiveInfinity)]
    [InlineData(1e300, 0)]
    public void ANumberThatIsNotFiniteIsAnError(double x, double heading)
    {
        var api = new GuidanceApi();
        api.Load(LevelJson);
        api.Guide("chest", 0);

        using var ticked = JsonDocument.Parse(api.Tick(50, x, 0, 125, heading));
        using var planned = JsonDocument.Parse(api.Plan(x, 0, heading, "chest"));

        Assert.Equal("every number must be finite", ticked.RootElement.GetProperty("error").GetString());
        Assert.Equal("every number must be finite", planned.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public void AThingTheLevelHasNotIsAnError()
    {
        var api = new GuidanceApi();
        api.Load(LevelJson);

        using var planned = JsonDocument.Parse(api.Plan(125, 0, 125, "well"));
        using var guided = JsonDocument.Parse(api.Guide("well", 0));

        Assert.Equal("no thing well", planned.RootElement.GetProperty("error").GetString());
        Assert.Equal("no thing well", guided.RootElement.GetProperty("error").GetString());
    }

    // The planner as FieldWiring makes it in a by-ear session (gap bridges, crossings and ladders on), on the level's
    // own file, with its jump-off spots blocked.
    private static NavRoutePlanner Planner(DemoLevel level)
    {
        var file = (level.FileA, level.FileB);
        var read = Task.FromResult<WalkGraph?>(level.Graph);
        var floors = new JumpOffGraphs((a, b) => (a, b) == file ? read : null, (_, _) => level.Links.JumpOffs);
        return new NavRoutePlanner(
            map => map == level.Map ? file : null, floors.Load, (_, _) => level.Links, () => true, (_, _) => level.Links,
            flag => flag is null, shut => shut is null);
    }

    private static CuePlacement Placement() => new(
        () => Session.IsOn(SoundFeature.BehindMuffle), () => CuePlacement.MuffleDegrees.From(Session),
        () => Session.IsOn(SoundFeature.HeightPan), () => Session.IsOn(SoundFeature.NearFieldPan),
        () => Session.IsOn(SoundFeature.SharpCentrePan), () => Session.IsOn(SoundFeature.HeadShadow),
        () => Session.IsOn(SoundFeature.Hrtf));

    private static (string Target, List<double[]> Poses) Walk()
    {
        using var walk = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "courtyard-walk.json")));
        var root = walk.RootElement;
        return (root.GetProperty("target").GetString()!, [.. root.GetProperty("poses").EnumerateArray()
            .Select(p => p.EnumerateArray().Select(v => v.GetDouble()).ToArray())]);
    }

    private static Vector3 Point(JsonElement at) => new(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle());

    private static double? Number(JsonElement row, string name) =>
        row.GetProperty(name) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : null;

    private static List<(string, bool)> Texts(IEnumerable<Announcement> lines) => [.. lines.Select(l => (l.Text, l.Interrupt))];

    private static List<(string, bool)> Texts(JsonElement answer) => [.. answer.GetProperty("lines").EnumerateArray()
        .Select(l => (l.GetProperty("text").GetString()!, l.GetProperty("interrupt").GetBoolean()))];

    private sealed class WalkField(int map, FieldPose start) : IFieldReads
    {
        public FieldPose Pose { get; set; } = start;

        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => map;

        public FieldPose? ReadPose() => Pose;
    }
}
