using System.Text.Json;
using Metaphor.Features.Field;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>When a door refuses and what opens it (#2208), from made-up door functions and flags.</summary>
[Trait("Category", "Unit")]
public sealed class DoorHoursTests
{
    private static readonly Dictionary<int, DoorDate> NoDays = [];

    // `if (GetCalendarTime() == 5 && BitGet(0x10) == 1) MSG() else DOOR_MAP_CHANGE()`.
    private static SquirrelFunction NightDoor() => new CalendarTests.Code()
        .Get(3, "GetCalendarTime").Compare(3, 5).And(3, 6)
        .Get(4, "BitGet", 0x10).Compare(4, 1)
        .Op(CalendarConditions.Move, 4, 3).IfFalse(3, 4)
        .Call("MSG", "made_up").Op(ScriptSteps.Jmp, 2)
        .Call("DOOR_MAP_CHANGE")
        .Op(ScriptSteps.Return)
        .Build("DOOR_A");

    // `if (BitGet(0x20) == 0) MSG() else DOOR_MAP_CHANGE()`, whatever the time.
    private static SquirrelFunction DateDoor() => new CalendarTests.Code()
        .Get(3, "BitGet", 0x20).Compare(3, 0).IfFalse(3, 4)
        .Call("MSG", "made_up").Op(ScriptSteps.Jmp, 2)
        .Call("DOOR_MAP_CHANGE")
        .Op(ScriptSteps.Return)
        .Build("DOOR_B");

    [Fact]
    public void ADoorThatRefusesAtOneSlotOpensAtTheOther()
    {
        var row = Assert.Single(DoorHours.Of("door/door_0001_001", NightDoor(), NoDays));

        Assert.Equal(("yoru", "hiru"), (row.Slot, row.Opens));
        Assert.Equal([0x10], row.On);
        Assert.Empty(row.Off);
    }

    [Fact]
    public void ADoorShutUntilAFlagTheCalendarTurnsOnSaysTheDay()
    {
        var days = new Dictionary<int, DoorDate> { [0x20] = new(0x20, 6, 11) };

        var rows = DoorHours.Of("door/door_0001_001", DateDoor(), days);

        Assert.Equal(["hiru", "yoru"], rows.Select(r => r.Slot));
        Assert.All(rows, r => Assert.Equal((11, (string?)null), (r.Date!.Day, r.Opens)));
        // Without a known day, a door shut at both slots claims nothing.
        Assert.Empty(DoorHours.Of("door/door_0001_001", DateDoor(), NoDays));
    }

    [Fact]
    public void OfTwoFlagsThatOpenADoorTheEarlierDayIsSaid()
    {
        // `if (BitGet(0x20) == 0 && BitGet(0x21) == 0) MSG() else DOOR_MAP_CHANGE()`.
        var door = new CalendarTests.Code()
            .Get(3, "BitGet", 0x20).Compare(3, 0).And(3, 6)
            .Get(4, "BitGet", 0x21).Compare(4, 0)
            .Op(CalendarConditions.Move, 4, 3).IfFalse(3, 4)
            .Call("MSG", "made_up").Op(ScriptSteps.Jmp, 2)
            .Call("DOOR_MAP_CHANGE")
            .Op(ScriptSteps.Return)
            .Build("DOOR_D");
        var days = new Dictionary<int, DoorDate> { [0x20] = new(0x20, 7, 1), [0x21] = new(0x21, 6, 11) };

        Assert.All(DoorHours.Of("door/door_0001_001", door, days), r => Assert.Equal((6, 11), (r.Date!.Month, r.Date.Day)));
        Assert.NotEmpty(DoorHours.Of("door/door_0001_001", door, days));
    }

    [Fact]
    public void AFlagAFieldScriptTurnsOnIsFound()
    {
        var script = new CalendarTests.Code().Call("BitOn", 0x21).Call("BitOff", 0x22).Build("made_up");

        Assert.Equal([0x21], CalendarRun.TurnedOn([script]));
    }

    [Fact]
    public void APathThatDoesMoreThanAMessageIsNotCalledShut()
    {
        var shop = new CalendarTests.Code()
            .Get(3, "GetCalendarTime").Compare(3, 5).IfFalse(3, 6)
            .Call("MSG", "made_up").Call("MadeUpShop").Op(ScriptSteps.Return)
            .Call("DOOR_MAP_CHANGE").Op(ScriptSteps.Return)
            .Build("DOOR_C");

        Assert.Empty(DoorHours.Of("door/door_0001_001", shop, NoDays));
    }

    [Fact]
    public void AFlagAScriptAlsoTurnsOnOrTheCalendarTurnsOnTwiceHasNoDay()
    {
        ScheduleSlot Slot(int day, params int[] on) => new("schedule_01_06", day, 0, [], on, [], null, [], []);

        var days = CalendarRun.FlagDays(
            [Slot(11, 0x20, 0x21, 0x22), Slot(12, 0x22), new("schedule_02_12", 1, 0, [], [0x23], [], null, [], [])],
            new HashSet<int> { 0x21 });

        Assert.Equal([0x20], days.Keys);
        Assert.Equal((6, 11), (days[0x20].Month, days[0x20].Day));
    }

    [Fact]
    public void TheFileHasALinePerRow()
    {
        using var d = JsonDocument.Parse(CalendarRun.DoorsJson(
            [new("door/door_0001_001", "DOOR_A", "yoru", [0x10], [], null, new DoorDate(0x20, 7, 5))]));

        var row = d.RootElement.GetProperty("doors")[0];
        Assert.Equal("DOOR_A", row.GetProperty("door").GetString());
        Assert.Equal(5, row.GetProperty("date").GetProperty("day").GetInt32());
    }
}
