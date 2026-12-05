using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>The Debug session probes (#1619 item 7): an area snapshot once a new map settles, the screen class on
/// change, and the EVT id at a scene start. Made-up maps, units and screen classes only.</summary>
[Trait("Category", "Unit")]
public sealed class SessionProbesTests
{
    private readonly StandInField field = new();
    private readonly PlaythroughEvents events = new();
    private readonly List<PlaythroughEvent> heard = [];
    private readonly SessionProbes probes;
    private long now = 1000;

    public SessionProbesTests()
    {
        events.Raised += heard.Add;
        probes = new SessionProbes(field, events, () => now);
    }

    private sealed class StandInField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; } = 3;

        public bool Throws { get; set; }

        public bool Unread { get; set; }

        public List<FieldUnit> Units { get; } = [];

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => Throws ? throw new InvalidOperationException("unreadable")
            : Unread ? null : new(0, 0, 0, 0, [.. Units]);

        public int? MapId() => Throws ? throw new InvalidOperationException("unreadable") : Map;

        public FieldPose? ReadPose() => Unread ? null : new FieldPose(0, 0, 0, 0, 1.5, -0.25);
    }

    private void Poll(int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            now += SessionProbes.PollMilliseconds;
            probes.Poll();
        }
    }

    private static string Data(PlaythroughEvent happened, string key) =>
        happened.Data!.Single(pair => pair.Key == key).Value;

    private IEnumerable<PlaythroughEvent> Areas => heard.Where(happened => happened.Why == "area");

    [Fact]
    public void AMapIsSnappedOnceItHasSettled()
    {
        field.Units.Add(new FieldUnit(FieldKind.Door, 10, 0, 20, Id: "door-4"));
        field.Units.Add(new FieldUnit(FieldKind.Enemy, 1.5f, 2, 3, Raw: "enemyRow=12 break=0"));

        probes.Poll();
        Assert.Empty(Areas);
        Poll(3);

        var area = Assert.Single(Areas);
        Assert.Equal("3", area.What);
        Assert.Equal("2", Data(area, "units"));
        Assert.Equal("door-4@10,0,20", Data(area, "door"));
        Assert.Equal("enemyRow=12@1.5,2,3", Data(area, "enemy"));
    }

    [Fact]
    public void TheSameMapIsSnappedOnlyOnceAndANewOneAgain()
    {
        Poll(6);
        field.Map = null;
        Poll(6);
        field.Map = 3;
        Poll(6);
        Assert.Single(Areas);

        field.Map = 4;
        Poll(6);

        Assert.Equal(["3", "4"], Areas.Select(area => area.What));
    }

    [Fact]
    public void AMapLeftWhileSettlingSettlesAfreshOnItsNextEntry()
    {
        Poll(6);
        field.Map = 4;
        Poll(3);
        field.Map = 3;
        Poll(4);
        field.Map = 4;
        Poll();

        Assert.Equal(["3"], Areas.Select(area => area.What));
    }

    [Fact]
    public void AGrowingUnitListWaitsForTheCountToHold()
    {
        Poll(3);
        field.Units.Add(new FieldUnit(FieldKind.Person, 0, 0, 0, Id: "npc-2-17"));
        Poll();
        Assert.Empty(Areas);

        Poll();

        Assert.Equal("npc-2-17@0,0,0", Data(Assert.Single(Areas), "person"));
    }

    [Fact]
    public void NoSnapshotOutsideFreeRoam()
    {
        field.Roaming = false;
        Poll(8);
        Assert.Empty(Areas);

        field.Roaming = true;
        Poll(2);

        Assert.Single(Areas);
    }

    [Fact]
    public void AKindPastTheLimitIsCountedAndEveryValueIsBounded()
    {
        var longId = new string('x', 500);
        for (var i = 0; i < SessionProbes.KindLimit + 7; i++)
        {
            field.Units.Add(new FieldUnit(FieldKind.Chest, -99999.9f, -99999.9f, -99999.9f, Id: longId));
        }

        var data = SessionProbes.Snapshot(field.Units);

        Assert.Equal("7", data.Single(pair => pair.Key == "chestMore").Value);
        var entries = data.Single(pair => pair.Key == "chest").Value.Split(';');
        Assert.Equal(SessionProbes.KindLimit, entries.Length);
        Assert.All(entries, entry => Assert.True(entry.Length <= SessionProbes.TextLimit + 32, entry));
    }

    [Fact]
    public void AnUnreadableFieldRaisesNothing()
    {
        field.Throws = true;
        Poll(8);
        probes.Observe(new MessageFileCompiled("message/event/e01_007_001.msg", 1, ""));
        Poll();
        field.Throws = false;
        field.Unread = true;
        Poll(8);

        Assert.DoesNotContain(heard, happened => happened.Why == "area");
    }

    [Fact]
    public void ASceneStartRaisesItsEvtIdWithTheMapAndCamera()
    {
        probes.Observe(new MessageFileCompiled("data/message/event/e01_007_001.msg", 1, ""));
        probes.Observe(new MessageFileCompiled("data/message/field/f_0150.msg", 2, ""));
        probes.Poll();

        var evt = Assert.Single(heard, happened => happened.Why == "evt");
        Assert.Equal("e01_007_001", evt.What);
        Assert.Equal("3", Data(evt, "map"));
        Assert.Equal("1.5", Data(evt, "cameraHeading"));
        Assert.Equal("-0.25", Data(evt, "cameraPitch"));
    }

    [Fact]
    public void TheScreenClassIsRaisedOnChangeOnly()
    {
        var shop = new Screen("Shop", "ShopChoice@ope@ui@app");
        probes.Observe(new ScreenEvent(ScreenChange.Entered, shop, shop.ScreenClass, 0));
        probes.Observe(new ScreenEvent(ScreenChange.Entered, shop, shop.ScreenClass, 2));
        probes.Observe(new ScreenEvent(ScreenChange.Left, shop, shop.ScreenClass, 2));
        probes.Observe(new ScreenEvent(ScreenChange.Entered, null, new string('C', 300), 0));

        var screens = heard.Where(happened => happened.Why == "screen").ToList();
        Assert.Equal(2, screens.Count);
        Assert.Equal("ShopChoice@ope@ui@app", screens[0].What);
        Assert.Equal("Shop", Data(screens[0], "name"));
        Assert.Equal(SessionProbes.TextLimit, screens[1].What!.Length);
    }
}
