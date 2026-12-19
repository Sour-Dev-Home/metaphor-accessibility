using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>In a story dungeon the mission box's objective is the dungeon mission row of the top set flag (#1698): the
/// flag sequence of the 2026-12-05 run 3 at the fort, with its flags and rows but made-up labels and text.</summary>
[Trait("Category", "Unit")]
public sealed class MissionLineDungeonTests
{
    private const string Source = """
        @MissionText_Test_01
        {
        The Test Day
        <WAIT>
        }

        @MissionText_Field_Test_04
        {
        Rest for the test
        <WAIT>
        }

        @MissionText_Dungeon_Test_00
        {
        Reach the test town
        <WAIT>
        }

        @MissionText_Dungeon_Test_01
        {
        Look around the test fort
        <WAIT>
        }

        @MissionText_Dungeon_Test_02
        {
        Go deeper into the test fort
        <WAIT>
        }
        """;

    private readonly RecordingAnnouncer announcer = new();
    private readonly HashSet<int> set = [0x1165, 0x1166, 0x1168, 0x116a, 0x116c, 0x116e, 0x3c0c, 0x3c0d, 0x3c0e];
    private readonly MessageLibrary library = new();
    private long now = 5000;
    private bool inDungeon = true;

    // The fort's rows as the game's tables hold them: field row 5 starts with 0x116e, dungeon rows 0 to 3 with 0x3c0c
    // to 0x3c0f.
    private static readonly IReadOnlyList<MainMissionRow> FieldRows =
    [
        new(0x1165, MessageLibrary.LabelHash("MissionText_Field_Test_00")),
        new(0x116e, MessageLibrary.LabelHash("MissionText_Field_Test_04")),
    ];

    private static readonly IReadOnlyList<MainMissionRow> DungeonRows =
    [
        new(0x3c0c, MessageLibrary.LabelHash("MissionText_Dungeon_Test_00")),
        new(0x3c0d, MessageLibrary.LabelHash("MissionText_Dungeon_Test_00")),
        new(0x3c0e, MessageLibrary.LabelHash("MissionText_Dungeon_Test_01")),
        new(0x3c0f, MessageLibrary.LabelHash("MissionText_Dungeon_Test_02")),
    ];

    public MissionLineDungeonTests() => library.Compiled(Source);

    private MissionLine Line(IReadOnlyList<MainMissionRow>? dungeonRows = null) => new(
        flag => set.Contains(flag), () => [new(0x1165, MessageLibrary.LabelHash("MissionText_Test_01"))], library,
        new TextCleaner(TextCleanerRules.None), announcer, () => now, new FreeRoamGate(new Roaming()),
        objectives: () => FieldRows,
        dungeon: new DungeonObjectives(() => dungeonRows ?? DungeonRows, () => inDungeon));

    [Fact]
    public void OnArrivingAtTheFortTheObjectiveIsTheDungeonRowNotTheFieldRow()
    {
        Assert.Equal("The Test Day. Look around the test fort", Line().Current);
    }

    [Fact]
    public void TheNextDungeonFlagIsSpokenAsANewObjective()
    {
        var line = Line();
        Assert.Null(line.Poll());

        set.Add(0x3c0f);
        now += MissionLine.PollMilliseconds;

        Assert.Equal("Mission: The Test Day. Go deeper into the test fort", line.Poll());
    }

    [Fact]
    public void EnteringTheDungeonIsANewObjective()
    {
        inDungeon = false;
        var line = Line();
        Assert.Equal("The Test Day. Rest for the test", line.Current);
        Assert.Null(line.Poll());

        inDungeon = true;
        now += MissionLine.PollMilliseconds;

        Assert.Equal("Mission: The Test Day. Look around the test fort", line.Poll());
    }

    // In town the dungeon flags stay set (run 3, f_0001_001 with 0x3c0d), and the box shows the field row.
    [Fact]
    public void OutsideADungeonTheFieldRowStays()
    {
        inDungeon = false;

        Assert.Equal("The Test Day. Rest for the test", Line().Current);
    }

    [Fact]
    public void WithNoDungeonTableOrNoSetDungeonFlagTheFieldRowStays()
    {
        Assert.Equal("The Test Day. Rest for the test", Line(dungeonRows: []).Current);

        set.ExceptWith([0x3c0c, 0x3c0d, 0x3c0e]);
        Assert.Equal("The Test Day. Rest for the test", Line().Current);
    }

    [Fact]
    public void TheCurrentDungeonRowIsTheTopSetFlagWithARow()
    {
        Assert.True(DungeonMissionFlags.TryCurrent(flag => set.Contains(flag), DungeonRows, out var row));
        Assert.Equal(DungeonRows[2], row);
        Assert.True(DungeonMissionFlags.TryCurrent(_ => false, DungeonRows, out row));
        Assert.Null(row);
        Assert.False(DungeonMissionFlags.TryCurrent(flag => flag == 0x3c0f ? null : set.Contains(flag), DungeonRows, out _));
    }

    // One unreadable dungeon flag must not swap the objective to the field row and back, saying it twice.
    [Fact]
    public void AnUnreadableDungeonFlagIsNotAChange()
    {
        var unreadable = false;
        var line = new MissionLine(
            flag => unreadable && flag == 0x3c0f ? null : set.Contains(flag),
            () => [new(0x1165, MessageLibrary.LabelHash("MissionText_Test_01"))], library,
            new TextCleaner(TextCleanerRules.None), announcer, () => now, new FreeRoamGate(new Roaming()),
            objectives: () => FieldRows, dungeon: new DungeonObjectives(() => DungeonRows, () => inDungeon));
        Assert.Null(line.Poll());

        unreadable = true;
        now += MissionLine.PollMilliseconds;
        Assert.Null(line.Poll());
        unreadable = false;
        now += MissionLine.PollMilliseconds;
        Assert.Null(line.Poll());

        Assert.Empty(announcer.Said);
    }

    [Theory]
    [InlineData(150, true)]
    [InlineData(159, true)]
    // Chapter 10's dungeon (#2236): f_0161's kind-5 points are dungeon rows 72 to 83, whose flags its scripts set
    // (docs/findings/chapter10-story-steps-static.md, game build 548ddc95).
    [InlineData(161, true)]
    [InlineData(160, false)]
    // Chapter 11's dungeon (#2237): f_0162's kind-5 points are dungeon rows 84 and 85, whose flags its scripts set
    // (docs/findings/chapter11-story-steps-static.md, game build 548ddc95).
    [InlineData(162, true)]
    [InlineData(163, false)]
    [InlineData(1, false)]
    [InlineData(11, false)]
    [InlineData(178, false)]
    public void StoryDungeonsAreTheF015xFields(int fileA, bool dungeon) =>
        Assert.Equal(dungeon, DungeonMissionFlags.IsStoryDungeon(fileA));

    private sealed class Roaming : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }
}
