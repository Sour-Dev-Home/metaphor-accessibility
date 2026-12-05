using System.Text;
using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.doorDestinations</c> (#1619, testing): a door the game gives no label is named from the
/// chapter 1 data's door standing there, its own label or its script's map's name, and said as "Door to" that place;
/// a door the data doesn't place stays "Door" (docs/findings/field-door-positions-static.md). Made-up labels, maps and
/// positions only.</summary>
[Trait("Category", "Unit")]
public sealed class DoorDestinationsGateTests
{
    private const int Map = 7;
    private const int OtherMap = 9;
    private static readonly string Barracks = new('A', 32);
    private static readonly string Square = new('B', 32);

    private static readonly Dictionary<string, GameMessage> Messages = new()
    {
        [Barracks] = new("AccessPointName_Door_Test_01", null, "the barracks"),
        [Square] = new("MapName_Test_02", null, "Old Square"),
    };

    // One field on map 7: a labelled door at z 100, a door at z 500 whose script loads map 9, one at z 900 that loads
    // map 7 itself, and an unplaced one.
    private static readonly FieldLinks Field = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes($$$"""
        {"fields": [{"field": "f_0001_001", "maps": [{{{Map}}}], "gaps": [], "doors": [
          {"id": 1, "name": "a", "label": "{{{Barracks}}}", "at": [0.0, 0.0, 100.0], "to": null},
          {"id": 2, "name": "b", "label": null, "at": [0.0, 0.0, 500.0], "to": {"map": {{{OtherMap}}}, "position": 0}},
          {"id": 3, "name": "c", "label": null, "at": [0.0, 0.0, 900.0], "to": {"map": {{{Map}}}, "position": 1}},
          {"id": 4, "name": "d", "label": null, "at": null, "to": {"map": {{{OtherMap}}}, "position": 0}}
        ]}]}
        """)))["f_0001_001"];

    private static IReadOnlyList<string> Spoken(FieldView view, bool on = true)
    {
        var gate = new GameNamesGate(
            new DoorDestinationsGate(new ViewField(view), map => map == Map ? Field : null,
                map => map == OtherMap ? Square : null, () => on),
            key => Messages.GetValueOrDefault(key), text => text, () => false, () => true);
        return [.. gate.Read()!.Units.Select(unit => unit.Spoken)];
    }

    private static FieldView At(params float[] doors) =>
        new(0, 0, 0, 0, [.. doors.Select(z => new FieldUnit(FieldKind.Door, 0, 0, z))], MapId: Map);

    [Fact]
    public void APlacedDoorIsNamedByItsLabelOrItsScriptsMap()
    {
        Assert.Equal(["Door to the barracks", "Door to Old Square"], Spoken(At(110, 480)));
    }

    [Fact]
    public void ADoorTheDataDoesNotPlaceOrThatLeadsToItsOwnMapStaysDoor()
    {
        Assert.Equal(["Door", "Door", "Door"], Spoken(At(300, 900, 2000)));
    }

    [Fact]
    public void OffOrOnAnotherMapEveryDoorStaysDoor()
    {
        Assert.Equal(["Door"], Spoken(At(100), on: false));
        Assert.Equal(["Door"], Spoken(At(100) with { MapId = OtherMap }));
    }

    [Fact]
    public void ALabelFromMemoryOrANameIsKept()
    {
        var view = At(100) with
        {
            Units = [new FieldUnit(FieldKind.Door, 0, 0, 100, NameKey: Square), new FieldUnit(FieldKind.Door, 0, 0, 100, Name: "Gate")],
        };

        Assert.Equal(["Door to Old Square", "Gate"], Spoken(view));
    }

    [Fact]
    public void TheReachLineSaysWhereTheDoorLeadsOrJustDoor()
    {
        var announcer = new RecordingAnnouncer();
        var view = new ViewField(At(100));
        long now = 1000;
        var named = new GameNamesGate(new DoorDestinationsGate(view, _ => Field, _ => null, () => true),
            key => Messages.GetValueOrDefault(key), text => text, () => false, () => true);
        var reach = new ReachCallouts(named, announcer, () => now);

        now += ReachCallouts.CheckIntervalMilliseconds;
        reach.Check();
        view.View = At(2000, 100) with { X = 0, Z = 1950 };
        now += ReachCallouts.CheckIntervalMilliseconds;
        reach.Check();

        Assert.Equal(["Door to the barracks, in reach", "Door, in reach"], announcer.Said.Select(said => said.Text));
    }

    private sealed class ViewField(FieldView view) : IFieldReads
    {
        public FieldView View { get; set; } = view;

        public bool InFreeRoam() => true;

        public FieldView? Read() => View;

        public int? MapId() => View.MapId;

        public FieldPose? ReadPose() => new FieldPose(View.X, View.Y, View.Z, View.Heading);
    }
}
