using System.Text.Json;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>The Debug trail (#652): a JSON line where the player has gone, on moving a set distance or changing map and
/// on each interaction, and a waypoint candidate from the spot before each scene starts. Made-up maps, flags and
/// positions only.</summary>
[Trait("Category", "Unit")]
public sealed class FieldTrailTests : IDisposable
{
    private readonly StandInField field = new();
    private readonly StringWriter written = new();
    private readonly List<string> noted = [];
    private readonly HashSet<int> set = [0x1166];
    private readonly FieldTrail trail;
    private long now = 1000;

    public FieldTrailTests() => trail = new FieldTrail(
        field,
        new ObjectiveGuide(
            flag => set.Contains(flag), () => [new(0x1165, "A0"), new(0x1166, "A1")],
            map => map == 3 ? (1, 1) : null,
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline), FittedMapToWorld.Empty, []),
        written, noted.Add, () => now, () => 300);

    private sealed class StandInField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 3;

        public FieldPose? Pose { get; set; }

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public FieldPose? ReadPose() => Pose;
    }

    public void Dispose() => written.Dispose();

    private void At(float x, float z)
    {
        field.Pose = new FieldPose(x, 7, z, 0);
        now += FieldTrail.SampleMilliseconds;
        trail.Poll();
    }

    private List<JsonElement> Lines() => [.. written.ToString()
        .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
        .Select(line => JsonDocument.Parse(line).RootElement)];

    private List<string> Whys() => [.. Lines().Select(line => line.GetProperty("why").GetString()!)];

    [Fact]
    public void TheFirstSpotIsWrittenWithTheObjectivesTerms()
    {
        set.Add(0x3c98);

        At(120.54f, -340.2f);

        var line = Lines()[^1];
        Assert.Equal(["start", "move"], Whys());
        Assert.Equal(3, line.GetProperty("map").GetInt32());
        Assert.Equal("f_0001_001", line.GetProperty("field").GetString());
        Assert.Equal(1, line.GetProperty("row").GetInt32());
        Assert.Equal("0x1166", line.GetProperty("flag").GetString());
        Assert.Equal("0x3c98", line.GetProperty("dungeonFlags").GetString());
        Assert.Equal(120.5, line.GetProperty("x").GetDouble());
        Assert.Equal(7, line.GetProperty("y").GetDouble());
        Assert.Equal(-340.2, line.GetProperty("z").GetDouble());
    }

    [Fact]
    public void ASpotIsWrittenOnlyPastTheDistanceOrOnANewMap()
    {
        At(0, 0);
        At(200, 0);
        At(299, 0);
        At(301, 0);
        field.Map = 4;
        At(301, 0);

        Assert.Equal(["start", "move", "move", "map"], Whys());
        Assert.Equal(301, Lines()[2].GetProperty("x").GetDouble());
        Assert.Equal(JsonValueKind.Null, Lines()[3].GetProperty("field").ValueKind);
    }

    // #1586: a map change names the map left and its last spot, so the tool can draw the link.
    [Fact]
    public void AMapLineNamesTheMapLeftAndItsLastSpot()
    {
        At(0, 0);
        At(100, 50);
        field.Map = 4;
        At(-20, 9);

        var line = Lines()[^1];
        Assert.Equal("map", line.GetProperty("why").GetString());
        Assert.Equal("3", line.GetProperty("data").GetProperty("from").GetString());
        Assert.Equal("100,7,50", line.GetProperty("data").GetProperty("exit").GetString());
        Assert.Equal(-20, line.GetProperty("x").GetDouble());
    }

    // #1586: a flag that changes is a line of its own where it was seen, with the old values.
    [Fact]
    public void AChangedFlagIsALineWithItsOldValues()
    {
        At(0, 0);
        set.Add(0x3c98);
        At(1, 0);
        At(2, 0);

        Assert.Equal(["start", "move", "flags"], Whys());
        var line = Lines()[^1];
        Assert.Equal("0x3c98", line.GetProperty("dungeonFlags").GetString());
        Assert.Equal("none", line.GetProperty("data").GetProperty("fromDungeonFlags").GetString());
        Assert.Equal("1", line.GetProperty("data").GetProperty("fromRow").GetString());
        Assert.Equal("0x1166", line.GetProperty("data").GetProperty("fromFlag").GetString());
    }

    // #1586: a flag set as a door is crossed comes after the map line, so the crossing is drawn from the map line.
    [Fact]
    public void AFlagChangedAtACrossingComesAfterTheMapLine()
    {
        At(0, 0);
        set.Add(0x3c98);
        field.Map = 4;
        At(1, 0);

        Assert.Equal(["start", "move", "map", "flags"], Whys());
    }

    // #1586: another feature's event is a line at the last spot, with its details.
    [Fact]
    public void AnotherFeaturesEventIsALineWithItsData()
    {
        At(5, 6);
        trail.Heard(new PlaythroughEvent("battle", "ambush", [new("wipe", "910")]));
        now += 10;
        trail.Poll();

        var line = Lines()[^1];
        Assert.Equal("battle", line.GetProperty("why").GetString());
        Assert.Equal("ambush", line.GetProperty("what").GetString());
        Assert.Equal("910", line.GetProperty("data").GetProperty("wipe").GetString());
        Assert.Equal(5, line.GetProperty("x").GetDouble());
    }

    // #1870: the title menu has no map, so its line and the next one carry none, not the game left.
    [Fact]
    public void TheTitleScreenForgetsTheMapAndTheNextSpotStartsAfresh()
    {
        At(5, 6);
        trail.Heard(new PlaythroughEvent("screen", "TitleChoice@ope@ui@app"));
        now += 10;
        trail.Poll();

        var title = Lines()[^1];
        Assert.Equal("screen", title.GetProperty("why").GetString());
        Assert.Equal(JsonValueKind.Null, title.GetProperty("map").ValueKind);
        Assert.Equal(JsonValueKind.Null, title.GetProperty("field").ValueKind);

        field.Map = null;
        trail.Heard(new PlaythroughEvent("evt", "e00_002_001"));
        now += 10;
        trail.Poll();

        Assert.Equal(JsonValueKind.Null, Lines()[^1].GetProperty("field").ValueKind);
    }

    [Fact]
    public void NothingIsSampledOutOfFreeRoamOrBetweenSamples()
    {
        At(0, 0);
        field.Roaming = false;
        At(1000, 0);
        field.Roaming = true;
        field.Pose = new FieldPose(2000, 7, 0, 0);
        trail.Poll();

        Assert.Equal(["start", "move"], Whys());
    }

    // #652: walking onto a trigger starts a scene before F9 can be pressed, so the spot before it is logged as F9 would.
    [Fact]
    public void ASceneStartLogsACandidateFromTheSpotBeforeIt()
    {
        At(120.5f, -340.2f);
        field.Roaming = false;
        field.Pose = new FieldPose(9000, 0, 9000, 0);
        now += 40;

        trail.Observe(new MessageFileCompiled("EN/message/event/e01_004_001.msg", 1, ""));
        trail.Poll();

        Assert.Equal(["waypoint-candidate why=scene scene=e01_004_001 age=40 map=3 field=f_0001_001 row=1 flag=0x1166 " +
            "dungeonFlags=none player=(120.5,7,-340.2) entry={ \"field\": \"f_0001_001\", \"row\": 1, \"x\": 120.5, " +
            "\"z\": -340.2 }"], noted);
        var line = Lines()[^1];
        Assert.Equal("scene", line.GetProperty("why").GetString());
        Assert.Equal("e01_004_001", line.GetProperty("what").GetString());
        Assert.Equal(40, line.GetProperty("age").GetInt64());
        Assert.Equal(120.5, line.GetProperty("x").GetDouble());
    }

    [Fact]
    public void AMessageFileThatIsNoSceneLogsNothing()
    {
        At(0, 0);

        trail.Observe(new MessageFileCompiled("EN/message/field/f_0001.msg", 1, ""));
        trail.Poll();

        Assert.Empty(noted);
        Assert.Equal(["start", "move"], Whys());
    }

    [Fact]
    public void ASceneWithNoSpotYetLogsACandidateWithNoEntry()
    {
        trail.Observe(new MessageFileCompiled("EN/message/event/e01_004_001.msg", 1, ""));
        field.Roaming = false;
        trail.Poll();

        Assert.Equal(["waypoint-candidate why=scene scene=e01_004_001 age=? map=? field=? row=1 flag=0x1166 " +
            "dungeonFlags=none player=? entry=none"], noted);
    }

    [Fact]
    public void InteractionsAreMarkedAtTheLastSpot()
    {
        At(10, 20);
        now += 5;

        trail.Mark("reach", "Door, in reach");
        trail.ItemWindowOpened();
        trail.Waypoint("waypoint map=3");
        trail.Poll();

        Assert.Equal(["waypoint map=3"], noted);
        var lines = Lines();
        Assert.Equal(["start", "move", "reach", "item", "f9"], Whys());
        Assert.Equal("Door, in reach", lines[2].GetProperty("what").GetString());
        Assert.Equal(5, lines[3].GetProperty("age").GetInt64());
        Assert.Equal(10, lines[4].GetProperty("x").GetDouble());
    }

    // A scene loading can hold off the next read; the age is to the compile, not to the read.
    [Fact]
    public void TheAgeIsToTheEventNotToTheRead()
    {
        At(10, 20);
        now += 30;
        trail.Observe(new MessageFileCompiled("EN/message/event/e01_004_001.msg", 1, ""));
        now += 5000;
        field.Roaming = false;
        trail.Poll();

        Assert.Contains(" age=30 ", noted[0], StringComparison.Ordinal);
        Assert.Equal(30, Lines()[^1].GetProperty("age").GetInt64());
    }

    // Marks with no read for a while stop at a limit rather than grow.
    [Fact]
    public void MarksWaitingForAReadStopAtALimit()
    {
        for (var i = 0; i < 100; i++)
        {
            trail.Mark("reach");
        }
        trail.Poll();

        Assert.Equal(64, Whys().Count);
    }

    // Spots are buffered and flushed every few seconds; an interaction is flushed at once.
    [Fact]
    public void SpotsAreFlushedLateAndInteractionsAtOnce()
    {
        using var buffer = new FlushCounter();
        var buffered = new FieldTrail(
            field, new ObjectiveGuide(_ => false, () => null, _ => null,
                new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline), FittedMapToWorld.Empty, []),
            buffer, _ => { }, () => now, () => 300);

        field.Pose = new FieldPose(0, 0, 0, 0);
        buffered.Poll();
        var afterStart = buffer.Flushes;
        now += FieldTrail.SampleMilliseconds;
        field.Pose = new FieldPose(1000, 0, 0, 0);
        buffered.Poll();
        Assert.Equal(afterStart, buffer.Flushes);

        now += FieldTrail.FlushMilliseconds;
        buffered.Poll();
        Assert.Equal(afterStart + 1, buffer.Flushes);

        buffered.Mark("reach");
        buffered.Poll();
        Assert.Equal(afterStart + 2, buffer.Flushes);
    }

    [Fact]
    public void AWriterThatThrowsNeverReachesTheGame()
    {
        using var writer = new ThrowingWriter();
        var broken = new FieldTrail(
            field, new ObjectiveGuide(_ => false, () => null, _ => null,
                new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline), FittedMapToWorld.Empty, []),
            writer, _ => { }, () => now, () => 300);
        field.Pose = new FieldPose(0, 0, 0, 0);

        broken.Mark("reach");
        broken.Poll();
    }

    private sealed class FlushCounter : StringWriter
    {
        public int Flushes { get; private set; }

        public override void Flush() => Flushes++;
    }

    private sealed class ThrowingWriter : StringWriter
    {
        public override void WriteLine(string? value) => throw new IOException("disk full");
    }
}
