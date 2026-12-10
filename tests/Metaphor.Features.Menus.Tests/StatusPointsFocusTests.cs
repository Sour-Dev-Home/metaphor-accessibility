using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Status menu's point screen (#1917's census): entering says the screen, the member and the points to
/// spend, each row the stat's value now and after the points put in, a point put in the stat's values and the points
/// left, and the details key the stat's description. Hook events in, announcements out; made-up file text and stats
/// only.</summary>
[Trait("Category", "Unit")]
public sealed class StatusPointsFocusTests
{
    private const int First = 1700;
    private const int Count = 60;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly StatusPointsFocus focus;
    private readonly MenuScreens screens = new(KnownScreens.All);
    private bool on = true;

    public StatusPointsFocusTests()
    {
        var serials = new MessageSerials([new SerialRange("message/system/System_Message.msg", First, Count)]);
        var messages = new MessageEvents();
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 6, string.Join("\n\n",
            Enumerable.Range(0, Count).Select(at => $"//--------\n@System_{at:00}\n{{\nText {First + at}\n<WAIT>\n}}"))));
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        focus = new StatusPointsFocus(serials, announcer, new TextCleaner(TextCleanerRules.None), () => on)
        {
            ProtagonistName = () => "Hero",
            MemberName = character => character == 3 ? "Strohl" : null,
            BaseStats = character => character == 1 ? [20, 15, 12, 99, 9] : null,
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
            LevelUpPoints.StatusScreenClass, Count: 5, LevelUp: points));
        return seen!;
    }

    // The choice's bytes from +0x3e0 as the Status screen leaves them: member, the five-counts, the points put in, the
    // shown values never written (0) and the points left; its mode byte clear.
    private static LevelUpPoints Points(int member, int[] added, int pointsLeft)
    {
        var bytes = new byte[LevelUpPoints.Length];
        BitConverter.GetBytes(member).CopyTo(bytes, 0x0);
        BitConverter.GetBytes(5).CopyTo(bytes, 0x50);
        BitConverter.GetBytes(5).CopyTo(bytes, 0x78);
        for (var stat = 0; stat < 5; stat++)
        {
            BitConverter.GetBytes(added[stat]).CopyTo(bytes, 0x58 + (4 * stat));
        }
        BitConverter.GetBytes(pointsLeft).CopyTo(bytes, 0xb0);
        return LevelUpPoints.Of(bytes)!;
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // The census listed the screen as unhandled: only "n of total" was said.
    [Fact]
    public void ItSaysTheMemberThePointsAndEachStatNowAndAfterThePointsPutIn()
    {
        Cursor(0, Points(1, [0, 0, 0, 0, 0], 2));
        Cursor(1, Points(1, [0, 0, 0, 0, 0], 2));
        Cursor(1, Points(1, [0, 1, 0, 0, 0], 1));
        Cursor(1, Points(1, [0, 2, 0, 0, 0], 0));
        Cursor(3, Points(1, [0, 2, 0, 0, 0], 0));

        Assert.Equal(
            ["Distribute points, Hero, 2 points to spend, Strength, 20, 1 of 5", "Magic, 15, 2 of 5",
                "Magic, 15 to 16, 1 point left", "Magic, 15 to 17, 0 points left", "Agility, 99, 4 of 5"],
            Said());
    }

    [Fact]
    public void AStatAtTheTopStaysThere()
    {
        Cursor(3, Points(1, [0, 0, 0, 1, 0], 1));

        Assert.Equal(["Distribute points, Hero, 1 point to spend, Agility, 99, 4 of 5"], Said());
    }

    [Fact]
    public void AMemberWhoseStatsArentReadIsNamedWithoutValues()
    {
        Cursor(0, Points(3, [0, 0, 0, 0, 0], 1));

        Assert.Equal(["Distribute points, Strohl, 1 point to spend, Strength, 1 of 5"], Said());
    }

    [Fact]
    public void TheDetailsKeyReadsTheStatsDescription()
    {
        var focused = Cursor(4, Points(1, [0, 0, 0, 0, 0], 1));

        Assert.Equal("Text 1756", focus.Details(focused));
    }

    [Fact]
    public void OffTheScreenSaysItsNameAndPositionsOnly()
    {
        on = false;
        var focused = Cursor(0, Points(1, [0, 0, 0, 0, 0], 2));
        Cursor(1, Points(1, [0, 0, 0, 0, 0], 2));
        Cursor(1, Points(1, [0, 1, 0, 0, 0], 1));

        Assert.Equal(["Distribute points, 1 of 5", "2 of 5"], Said());
        Assert.Null(focus.Details(focused));
    }

    private sealed class Watcher(Action<ScreenEvent> seen) : IScreenObserver
    {
        public void Observe(ScreenEvent change) => seen(change);
    }
}
