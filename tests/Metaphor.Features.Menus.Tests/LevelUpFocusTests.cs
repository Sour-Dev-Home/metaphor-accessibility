using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The level-up point screen (#624): entering says the game's heading and the stat, each move the stat and its
/// position, and the details key the stat's description; it is told while the menus read closed, after a battle. Hook
/// events in, announcements out; made-up file text only.</summary>
[Trait("Category", "Unit")]
public sealed class LevelUpFocusTests
{
    private const string PointsClass = "ResultDistributionPointChoice@ope@ui@app";
    private const int First = 1700;
    private const int Count = 200;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly LevelUpFocus focus;
    private readonly MenuScreens screens = new(KnownScreens.All);
    private bool on = true;

    public LevelUpFocusTests()
    {
        var serials = new MessageSerials([new SerialRange("message/system/System_Message.msg", First, Count)]);
        var messages = new MessageEvents();
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 6, string.Join("\n\n",
            Enumerable.Range(0, Count).Select(at => $"//--------\n@System_{at:00}\n{{\nText {First + at}\n<WAIT>\n}}"))));
        // After a battle: the menus read closed.
        screens.MenusRead(open: false);
        cursors.Observe(screens);
        focus = new LevelUpFocus(serials, announcer, new TextCleaner(TextCleanerRules.None), () => on)
        {
            ProtagonistName = () => "Hero",
            MemberName = character => character == 3 ? "Strohl" : null,
        };
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private ScreenEvent Cursor(int index, LevelUpPoints? points = null)
    {
        ScreenEvent? seen = null;
        var watcher = new Watcher(change => seen = change);
        screens.Observe(watcher);
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0, Flags: 0x47,
            PointsClass, Count: 5, LevelUp: points));
        return seen!;
    }

    // The choice's bytes from +0x3e0 as the static reading lays them out: member, mode, the two five-counts, the points
    // put in, the shown values and the points left.
    private static LevelUpPoints Points(int member, int[] values, int pointsLeft, bool distributing = true)
    {
        var bytes = new byte[LevelUpPoints.Length];
        BitConverter.GetBytes(member).CopyTo(bytes, 0x0);
        bytes[0x45] = distributing ? (byte)1 : (byte)0;
        BitConverter.GetBytes(5).CopyTo(bytes, 0x50);
        BitConverter.GetBytes(5).CopyTo(bytes, 0x78);
        for (var stat = 0; stat < 5; stat++)
        {
            BitConverter.GetBytes(values[stat]).CopyTo(bytes, 0x80 + (4 * stat));
        }
        BitConverter.GetBytes(pointsLeft).CopyTo(bytes, 0xb0);
        return LevelUpPoints.Of(bytes)!;
    }

    // #624's grilling of 2026-11-22: the member and the points on opening, each stat's value, and after a change the
    // stat's new value and the points left.
    [Fact]
    public void ItSaysTheMemberThePointsAndEachStatsValue()
    {
        Cursor(0, Points(1, [12, 9, 10, 8, 7], 2));
        Cursor(1, Points(1, [12, 9, 10, 8, 7], 2));
        Cursor(1, Points(1, [12, 10, 10, 8, 7], 1));
        Cursor(1, Points(1, [12, 11, 10, 8, 7], 0));

        Assert.Equal(
            ["Text 1747, Hero, 2 points to spend, Strength, 12, 1 of 5", "Magic, 9, 2 of 5", "Magic, 10, 1 point left",
                "Magic, 11, 0 points left"],
            Said());
    }

    [Fact]
    public void AnotherMemberIsNamedByTheirCharacterAndNoPointsAreSaidOutsideDistributing()
    {
        Cursor(0, Points(3, [12, 9, 10, 8, 7], 0, distributing: false));

        Assert.Equal(["Text 1882, Strohl, Strength, 12, 1 of 5"], Said());
    }

    // #2101: the game heads the screen "Stats increased." as it opens and "Distribute Remaining Points" once Confirm
    // brings the points; the mod said the second while there was nothing to distribute.
    [Fact]
    public void TheHeadingIsTheOneTheGameDrawsForTheStatsAndThenForThePoints()
    {
        Cursor(0, Points(1, [12, 9, 10, 8, 7], 0, distributing: false));
        Cursor(0, Points(1, [12, 9, 10, 8, 7], 2));
        Cursor(0, Points(1, [13, 9, 10, 8, 7], 1));

        Assert.Equal(
            ["Text 1882, Hero, Strength, 12, 1 of 5", "Text 1747, Hero, 2 points to spend, Strength, 12",
                "Strength, 13, 1 point left"],
            Said());
    }

    [Fact]
    public void FieldsFirstReadAfterEnteringSayTheMemberAndPointsThen()
    {
        Cursor(0);
        Cursor(0, Points(1, [12, 9, 10, 8, 7], 2));

        Assert.Equal(["Text 1747, Strength, 1 of 5", "Hero, 2 points to spend, Strength, 12"], Said());
        Assert.False(announcer.Said[1].Interrupt);
    }

    [Fact]
    public void AnotherMemberOnTheSameChoiceIsNamed()
    {
        Cursor(0, Points(1, [12, 9, 10, 8, 7], 2));
        Cursor(0, Points(3, [12, 9, 10, 8, 7], 2));

        Assert.Equal(["Text 1747, Hero, 2 points to spend, Strength, 12, 1 of 5", "Strohl, 2 points to spend, Strength, 12"],
            Said());
    }

    // This choice writes its shown values on each refresh; a read without them (as the Status menu's sibling screen
    // holds, #1917's census) isn't taken as its fields.
    [Fact]
    public void AReadWithoutShownValuesIsNoRead()
    {
        Cursor(0, Points(1, [0, 0, 0, 0, 0], 2));

        Assert.Equal(["Text 1747, Strength, 1 of 5"], Said());
    }

    [Fact]
    public void OffTheValuesAreNotSaid()
    {
        on = false;
        Cursor(0, Points(1, [12, 9, 10, 8, 7], 2));
        Cursor(0, Points(1, [13, 9, 10, 8, 7], 1));

        Assert.Equal(["Level up, 1 of 5"], Said());
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // #624: nothing was said on the point screen.
    [Fact]
    public void EnteringSaysTheHeadingThenTheStat()
    {
        Cursor(0);
        Cursor(3);

        Assert.Equal(["Text 1747, Strength, 1 of 5", "Agility, 4 of 5"], Said());
    }

    [Fact]
    public void TheDetailsKeyReadsTheStatsDescription()
    {
        var focused = Cursor(2);

        Assert.Equal("Text 1754", focus.Details(focused));
    }

    [Fact]
    public void OffTheScreenSaysItsNameAndPositionsOnly()
    {
        on = false;
        var focused = Cursor(0);
        Cursor(1);

        Assert.Equal(["Level up, 1 of 5", "2 of 5"], Said());
        Assert.Null(focus.Details(focused));
    }

    private sealed class Watcher(Action<ScreenEvent> seen) : IScreenObserver
    {
        public void Observe(ScreenEvent change) => seen(change);
    }
}
