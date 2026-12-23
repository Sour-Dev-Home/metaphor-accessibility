using Metaphor.Core;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.gateWaits</c> (#2223, testing): what a locked door, lift or switch waits for, from
/// <c>data/fields/mechanisms.json</c> (docs/findings/dungeon-mechanisms-static.md). Made-up fields, flags and
/// positions only.</summary>
[Trait("Category", "Unit")]
public sealed class GateWaitsTests
{
    private const int Map = 7;

    // One field on map 7, the player at the origin facing +Z (north). A door at z 100 waits for flag 0x100, which the
    // switch 12 steps north sets; one at x 400 waits for 0x200, which only a person's talk sets; one at x -400 for
    // 0x300, which a chest of this field sets; one at x 800 for 0x400, which no script sets, 0x500, which it sets
    // itself, and 0x800, which its own field's start sets; a warp at (800, 800) for 0x700, which another field sets;
    // one at x -800 opens from one side; one at z -400 waits for an item, a quest, and 0x600, which a walk-in spot 5
    // steps behind sets.
    private const string Json = """
        {"format": 1, "build": "test", "unverified": ["needs"],
         "fields": [
          {"field": "f_0001_001", "maps": [7], "mechanisms": [
            {"kind": "lock", "source": "door", "name": "door_0001", "at": [0.0, 0.0, 100.0], "area": 0,
             "script": "door/door_0001_001", "function": "door_0001",
             "needs": {"flags": ["0x100"], "items": [], "quests": [], "side": false}, "sets": [], "targets": [], "maps": []},
            {"kind": "switch", "source": ".gmk", "name": "s_1", "at": [0.0, 0.0, 1200.0], "area": 0,
             "script": "collision/f_0001_001", "function": "s_1",
             "needs": {"flags": [], "items": [], "quests": [], "side": false}, "sets": ["0x100"], "targets": ["t_1"], "maps": []},
            {"kind": "lock", "source": "door", "name": "door_0002", "at": [400.0, 0.0, 0.0], "area": 0,
             "script": "door/door_0001_001", "function": "door_0002",
             "needs": {"flags": ["0x200"], "items": [], "quests": [], "side": false}, "sets": [], "targets": [], "maps": []},
            {"kind": "lock", "source": "door", "name": "door_0003", "at": [-400.0, 0.0, 0.0], "area": 0,
             "script": "door/door_0001_001", "function": "door_0003",
             "needs": {"flags": ["0x300"], "items": [], "quests": [], "side": false}, "sets": [], "targets": [], "maps": []},
            {"kind": "lock", "source": "door", "name": "door_0004", "at": [800.0, 0.0, 0.0], "area": 0,
             "script": "door/door_0001_001", "function": "door_0004",
             "needs": {"flags": ["0x400", "0x500", "0x800"], "items": [], "quests": [], "side": false}, "sets": ["0x500"], "targets": [], "maps": []},
            {"kind": "warp", "source": "door", "name": "door_0007", "at": [800.0, 0.0, 800.0], "area": 0,
             "script": "door/door_0001_001", "function": "door_0007",
             "needs": {"flags": ["0x700"], "items": [], "quests": [], "side": false}, "sets": [], "targets": [], "maps": []},
            {"kind": "lock", "source": "door", "name": "door_0005", "at": [-800.0, 0.0, 0.0], "area": 0,
             "script": "door/door_0001_001", "function": "door_0005",
             "needs": {"flags": [], "items": [], "quests": [], "side": true}, "sets": [], "targets": [], "maps": []},
            {"kind": "lock", "source": "door", "name": "door_0006", "at": [0.0, 0.0, -400.0], "area": 0,
             "script": "door/door_0001_001", "function": "door_0006",
             "needs": {"flags": ["0x600"], "items": [1], "quests": [2], "side": false}, "sets": [], "targets": [], "maps": []},
            {"kind": "trigger", "source": ".hit", "name": "e_1", "at": [0.0, 0.0, -500.0], "area": 0,
             "script": "collision/f_0001_001", "function": "e_1",
             "needs": {"flags": [], "items": [], "quests": [], "side": false}, "sets": ["0x600"], "targets": ["COL"], "maps": []},
            {"kind": "warp", "source": "door", "name": "door_0008", "at": null, "area": null,
             "script": "door/door_0001_001", "function": "door_0008",
             "needs": {"flags": [], "items": [], "quests": [], "side": true}, "sets": [], "targets": [], "maps": []},
            {"kind": "lock", "source": "door", "name": "door_0009", "at": [100.0, 0.0, 0.0], "area": 0,
             "script": "door/door_0001_001", "function": "door_0009",
             "needs": {"flags": ["0x900"], "items": [], "quests": [], "side": false}, "sets": [], "targets": [], "maps": []},
            {"kind": "switch", "source": "tbox", "name": "tbox_001", "at": [60.0, 0.0, 0.0], "area": 0,
             "script": "tbox/tbox_0001_001", "function": "tbox_001",
             "needs": {"flags": [], "items": [], "quests": [], "side": false}, "sets": ["0x900"], "targets": [], "maps": []},
            {"kind": "switch", "source": ".gmk", "name": "boss", "at": [0.0, 0.0, 0.0], "area": 0,
             "script": "collision/f_0001_001", "function": "boss",
             "needs": {"flags": [], "items": [], "quests": [], "side": true}, "sets": [], "targets": [], "maps": []},
            {"kind": "drop", "source": ".act", "name": "down_1", "at": [5.0, 0.0, 5.0], "area": 0, "land": [5.0, -100.0, 5.0], "landArea": 0, "flag": null}
          ]}],
         "setters": {"0x100": ["collision/f_0001_001 s_1"], "0x200": ["npc/npc_T01_01 talk01"],
                     "0x300": ["tbox/tbox_0001_001 tbox_first"], "0x400": [], "0x500": ["door/door_0001_001 door_0004"],
                     "0x600": ["collision/f_0001_001 e_1"], "0x700": ["init/fini_0001_002 post_fadein_init"],
                     "0x800": ["init/fini_0001_001 post_fadein_init", "DNG_G_Start (28 scripts)"]}}
        """;

    internal static readonly FieldMechanisms Data = FieldMechanisms.Parse(Json);

    private static string? Waits(
        FieldUnit unit, Func<int, bool?>? flag = null, bool on = true, bool compass = false, int? map = Map) =>
        new GateWaits(Data, flag ?? (_ => false), () => on, () => compass)
            .For(new FieldView(0, 0, 0, 0, [unit], MapId: map), unit);

    private static GateWaits Gates() => new(Data, _ => false, () => true, () => false);

    private sealed class ViewField : IFieldReads
    {
        public FieldView? View { get; init; }

        public bool InFreeRoam() => true;

        public FieldView? Read() => View;

        public int? MapId() => View?.MapId;

        public FieldPose? ReadPose() => View?.Pose;
    }

    private static FieldUnit Door(float x, float z, DoorState? state = null) =>
        new(FieldKind.Door, x, 0, z, Door: state ?? new DoorState(0, 0, false));

    [Fact]
    public void ASwitchGatedDoorNamesTheSwitchWithTheNearbyListsWording()
    {
        Assert.Equal("Waits for a switch, 12 steps ahead", Waits(Door(0, 110)));
        Assert.Equal("Waits for a switch, 12 steps north", Waits(Door(0, 110), compass: true));
    }

    [Fact]
    public void WithClockHoursTheWaitSaysTheHour()
    {
        var unit = Door(0, 110);
        var waits = new GateWaits(Data, _ => false, () => true, () => false, () => true)
            .For(new FieldView(0, 0, 0, 0, [unit], MapId: Map), unit);

        Assert.Equal("Waits for a switch, 12 o'clock, 12 steps", waits);
    }

    [Fact]
    public void AFlagGatedDoorSaysWhatSetsTheFlag()
    {
        Assert.Equal("Waits for a talk with someone", Waits(Door(400, 0)));
        Assert.Equal("Waits for a chest", Waits(Door(-400, 0)));
        // 0x700's only setter is another field's script.
        Assert.Equal("Waits for something in another area", Waits(Door(800, 800)));
        // A chest that works a switch, one step to the left facing north.
        Assert.Equal("Waits for a chest, 1 step left", Waits(Door(100, 0)));
    }

    [Fact]
    public void AGateTheDataCannotExplainSaysNothing()
    {
        // 0x400 has no setter, 0x500 is the door's own, and 0x800 is set by its own field's start and a shared helper,
        // so none explains it.
        Assert.Null(Waits(Door(800, 0)));
        // A door with no mechanism near it.
        Assert.Null(Waits(Door(3000, 3000)));
    }

    [Fact]
    public void ASwitchAlreadyPressedIsNoLongerWaitedFor()
    {
        Assert.Null(Waits(Door(0, 110), flag => flag == 0x100));
    }

    [Fact]
    public void AnUnreadFlagSaysNothing()
    {
        Assert.Null(Waits(Door(0, 110), _ => null));
    }

    [Fact]
    public void SidesItemsQuestsAndSpotsAreSaidInOneLine()
    {
        Assert.Equal("Opens from one side only", Waits(Door(-800, 0)));
        Assert.Equal("Needs an item, opens after a quest, waits for you to pass a spot, 5 steps behind",
            Waits(Door(0, -400)));
    }

    [Fact]
    public void AnOpenOrUnlockedDoorSaysNothing()
    {
        Assert.Null(Waits(Door(-800, 0, new DoorState(1, 0, false))));
        Assert.Null(Waits(Door(-800, 0, new DoorState(0, 2, false))));
    }

    [Fact]
    public void OffAnotherMapOrForAPersonItSaysNothing()
    {
        Assert.Null(Waits(Door(-800, 0), on: false));
        Assert.Null(Waits(Door(-800, 0), map: 8));
        Assert.Null(Waits(Door(-800, 0), map: null));
        Assert.Null(Waits(new FieldUnit(FieldKind.Person, -800, 0, 0)));
    }

    [Fact]
    public void TheReachCalloutSaysItAfterTheDoor()
    {
        var announcer = new RecordingAnnouncer();
        var field = new ViewField { View = new FieldView(-750, 0, 0, -Math.PI / 2, [Door(-800, 0)], MapId: Map) };
        var reach = new ReachCallouts(field, announcer, () => 1000) { Gates = Gates() };

        reach.Check();

        Assert.Equal(["Door, in reach. Opens from one side only"], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void ASteppedRowSaysItAfterTheRowAndTheWholeListDoesNot()
    {
        var announcer = new RecordingAnnouncer();
        var field = new ViewField { View = new FieldView(0, 0, 0, 0, [Door(0, -400)], MapId: Map) };
        var place = new FieldPlace(new TextCleaner(TextCleanerRules.None));
        var reach = new ReachCallouts(field, new RecordingAnnouncer(), () => 1000) { Gates = Gates() };
        var controls = new FieldControls(
            FieldBindings.Default, field, place, announcer, new RecordingCues(), () => 1000, reach: reach);

        controls.Keys([0x4B]);
        controls.Keys([]);
        controls.Keys([0x4E]);

        Assert.Equal(
        [
            "1 of 1. Door, 4 steps behind. Needs an item, opens after a quest, waits for you to pass a spot, 5 steps behind",
            "1 nearby. Door, 4 steps behind",
        ], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void ABrokenFileIsRefused()
    {
        Assert.Throws<FormatException>(() => FieldMechanisms.Parse("""{"fields": [{"field": "f", "maps": [1]}]}"""));
        Assert.Throws<FormatException>(() => FieldMechanisms.Parse("not json"));
    }

    [Fact]
    public void TheShippedFileHasGates()
    {
        var problems = new List<string>();
        var shipped = FieldMechanisms.Shipped(problems.Add);
        Assert.Empty(problems);
        // Map 158's door_0013 asks which side the player is on (docs/findings/dungeon-mechanisms-static.md).
        Assert.Contains(shipped.OnMap(158), gate => gate is { Name: "door_0013", Kind: "lock", Side: true });
        Assert.DoesNotContain(Data.OnMap(Map), gate => gate.Name is "door_0008" or "down_1" or "boss");
    }
}
