using System.Text;
using Metaphor.Core;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.doorHours</c> (#2208, testing): when a door the calendar shuts opens, from
/// <c>data/calendar/door-hours.json</c> (docs/findings/door-opening-times-static.md). Made-up fields, doors, flags and
/// days only.</summary>
[Trait("Category", "Unit")]
public sealed class DoorOpenTimesTests
{
    private const int Map = 7;

    // Day count 0 is month 6, day 1.
    private const int Hiru = 3;
    private const int Yoru = 5;

    private static readonly FieldLinks Field = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes($$$"""
        {"fields": [{"field": "f_0001_001", "maps": [{{{Map}}}], "gaps": [], "doors": [
          {"id": 1, "name": "NIGHT", "label": null, "at": [0.0, 0.0, 100.0], "to": null},
          {"id": 2, "name": "DATE", "label": null, "at": [0.0, 0.0, 500.0], "to": null}
        ]}]}
        """)))["f_0001_001"];

    private const string Json = """
        {"doors": [
          {"script": "door/door_0001_001", "door": "NIGHT", "shut": "yoru", "on": ["0x10"], "off": ["0x11"], "opens": "hiru", "date": null},
          {"script": "door/door_0001_001", "door": "DATE", "shut": "hiru", "on": [], "off": ["0x20"], "opens": null,
           "date": {"flag": "0x20", "month": 6, "day": 12}}
        ]}
        """;

    private static DoorOpenTimes Times(
        int day = 0, int slot = Yoru, Func<int, bool?>? flag = null, bool on = true) =>
        DoorOpenTimes.Parse(
            Json, name => name == "f_0001_001" ? Field : null, () => GameDate.From(day, day % 5, slot),
            flag ?? (id => id == 0x10), () => on);

    private static FieldUnit Door(float z, DoorState? state = null) =>
        new(FieldKind.Door, 0, 0, z, Door: state ?? new DoorState(0, 0, false));

    private static FieldView View(FieldUnit unit) => new(0, 0, 0, 0, [unit], MapId: Map);

    private static string? Says(DoorOpenTimes times, FieldUnit unit) => times.For(View(unit), unit);

    [Fact]
    public void ADoorShutForTheNightOpensInTheDaytime()
    {
        Assert.Equal("opens in the daytime", Says(Times(), Door(100)));
    }

    [Fact]
    public void ADoorShutUntilADaySaysIt()
    {
        Assert.Equal("opens on the 12th", Says(Times(slot: Hiru), Door(500)));
        // Month 7, day 1 is past it: a flag still off says nothing rather than a day gone by.
        Assert.Null(Says(Times(day: 30, slot: Hiru), Door(500)));
    }

    [Fact]
    public void NothingIsSaidWhenTheDataDoesNotShowTheCalendarShuttingIt()
    {
        Assert.Null(Says(Times(on: false), Door(100)));
        Assert.Null(Says(Times(slot: Hiru), Door(100)));
        Assert.Null(Says(Times(flag: _ => true), Door(100)));
        Assert.Null(Says(Times(flag: _ => null), Door(100)));
        Assert.Null(Says(Times(), Door(2000)));
        Assert.Null(Says(Times(), Door(100, new DoorState(1, null, null))));
    }

    [Fact]
    public void TheDoorLineSaysItIsShutAndWhenItOpens()
    {
        var gates = new GateWaits(FieldMechanisms.Empty, _ => false, () => false, () => false) { Opening = Times() };
        var door = Door(100);

        Assert.Equal("Shut. Opens in the daytime", gates.For(View(door), door));
        Assert.Equal("Opens in the daytime", gates.For(View(door), door, shutSaid: true));
    }

    [Fact]
    public void TheBuiltInFileReads()
    {
        var problems = new List<string>();

        DoorOpenTimes.Shipped(() => null, _ => null, () => true, problems.Add);

        Assert.Empty(problems);
    }
}
