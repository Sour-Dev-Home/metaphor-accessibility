using System.Text;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The Calendar's day events (#193): the day table's index, a day's label fields, the main-quest gate and the
/// labels' text (docs/findings/calendar-day-events-static.md). Made-up bytes and messages only.</summary>
[Trait("Category", "Unit")]
public sealed class CalendarEventsTests
{
    [Theory]
    [InlineData(10, 27, 146)] // 27 + 365 + 300 + 549 = 1241, less 1095
    [InlineData(6, 1, 0)]
    [InlineData(12, 35, 214)]
    public void TheDayIndexIsTheGamesFormula(int month, int day, int index) =>
        Assert.Equal(index, CalendarEvents.DayIndex(month, day));

    [Theory]
    [InlineData(5, 30)] // 30 + 365 + 150 + 549 = 1094: past the plain records
    [InlineData(1, 1)]
    [InlineData(0, 1)]
    [InlineData(13, 1)]
    [InlineData(10, 0)]
    [InlineData(10, 36)]
    public void AnIndexPastThePlainRecordsOrOutOfRangeIsNone(int month, int day) =>
        Assert.Null(CalendarEvents.DayIndex(month, day));

    private static byte[] Fields(params string[] labels)
    {
        var bytes = new byte[CalendarEvents.PerDay * CalendarEvents.LabelSize];
        for (var i = 0; i < labels.Length; i++)
        {
            Encoding.ASCII.GetBytes(labels[i]).CopyTo(bytes, i * CalendarEvents.LabelSize);
        }
        return bytes;
    }

    [Fact]
    public void ADaysLabelsAreItsNonEmptyFieldsInOrder() =>
        Assert.Equal(
            ["Calendar_Message_Scenario_05", "Calendar_Message_Event_06"],
            CalendarEvents.Labels(Fields("Calendar_Message_Scenario_05", "", "Calendar_Message_Event_06")));

    [Fact]
    public void ADayWithNoLabelsHasNone() => Assert.Empty(CalendarEvents.Labels(Fields())!);

    [Fact]
    public void AFieldWithOtherBytesOrNoTerminatorIsUnread()
    {
        Assert.Null(CalendarEvents.Labels(Fields("Calendar Message")));
        var unterminated = Fields();
        Array.Fill(unterminated, (byte)'A', 0, CalendarEvents.LabelSize);
        Assert.Null(CalendarEvents.Labels(unterminated));
        Assert.Null(CalendarEvents.Labels(new byte[CalendarEvents.LabelSize]));
    }

    private static byte[] GateRow(short flag, string label)
    {
        var row = new byte[CalendarEvents.GateRowSize];
        BitConverter.TryWriteBytes(row.AsSpan(0, 2), flag);
        Convert.FromHexString(MessageLibrary.LabelHash(label)).CopyTo(row, 2);
        return row;
    }

    [Fact]
    public void TheGateMapsEachLabelHashToItsFlagFirstRowWinning()
    {
        var gate = CalendarEvents.Gate(
        [
            .. GateRow(0x1234, "Calendar_Message_Event_00"), .. GateRow(-1, "Calendar_Message_Event_01"),
            .. GateRow(0x55, "Calendar_Message_Event_00"),
        ]);
        Assert.Equal(0x1234, gate![MessageLibrary.LabelHash("Calendar_Message_Event_00")]);
        Assert.Single(gate);
    }

    [Fact]
    public void PartRowsAreUnread() => Assert.Null(CalendarEvents.Gate(new byte[CalendarEvents.GateRowSize + 1]));

    [Fact]
    public void ALabelIsShownUngatedOrWithItsFlagSet()
    {
        var gate = new Dictionary<string, int>
        {
            [MessageLibrary.LabelHash("Locked")] = 7,
            [MessageLibrary.LabelHash("Unlocked")] = 8,
            [MessageLibrary.LabelHash("Unknown")] = 9,
        };
        bool? Flag(int flag) => flag switch { 7 => false, 8 => true, _ => null };
        Assert.Equal(
            ["Free", "Unlocked"],
            CalendarEvents.Shown(["Free", "Locked", "Unlocked", "Unknown"], gate, Flag));
    }

    [Fact]
    public void UnknownLabelsOrGateShowNothingKnown()
    {
        Assert.Null(CalendarEvents.Shown(null, new Dictionary<string, int>(), _ => true));
        Assert.Null(CalendarEvents.Shown(["Free"], null, _ => true));
    }

    [Fact]
    public void TheNamesAreTheLabelsCleanedTextSkippingUnknownOnes()
    {
        var library = new MessageLibrary();
        library.Compiled("@Calendar_Message_Scenario_05\n{\nDay of the Hero\n<WAIT>\n}\n");
        Assert.Equal(
            ["Day of the Hero"],
            CalendarEvents.Names(
                ["Calendar_Message_Scenario_05", "Calendar_Message_Event_09"], library,
                text => text.Replace("<WAIT>", "", StringComparison.Ordinal)));
    }
}
