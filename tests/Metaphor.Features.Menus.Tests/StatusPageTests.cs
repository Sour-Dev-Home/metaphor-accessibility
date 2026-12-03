using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;



namespace Metaphor.Features.Menus.Tests;

/// <summary>The camp Status page (#218, #156), which has no cursor record of its own: Y on Party opens it on the focused
/// row, LB and RB switch character, and each says the name, level, HP, MP and the five stats. Hook events in (pad reads,
/// cursor input, fetches by serial), announcements out, in the shapes of
/// docs/raw-sources/camp-status-page-message-log-2026-11-29.md; made-up file text, serials and values only.</summary>
[Trait("Category", "Unit")]
public sealed class StatusPageTests
{
    private const string PartyClass = "StatusCharaSelChoice@ope@ui@app";
    private const string TacticsClass = "TacticalChangeChoice@ope@ui@app";
    private const int Y = 0x1000;
    private const int LB = 0x0400;
    private const int RB = 0x0800;
    private const int SystemFirst = 100;
    private const int Count = 5;

    private static readonly string[] MemberLabels =
        ["CharaName_PC02_Stroll", "CharaName_PC03_Hulkenberg", "CharaName_PC04_Haizame", "CharaName_PC11_Gallica"];
    private static readonly string[] MemberTexts = ["Strohl", "Hulkenberg", "Heismay", "Gallica"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private readonly FakeParty party = new();
    private readonly StatusPage page;
    private bool menusOpen = true;
    private int mark;

    // Each cursor read a second after the last, so the Party list back from the page is told again (#557).
    private long now;

    public StatusPageTests()
    {
        cursors = new CursorEvents(() => now += 1000);
        var serials = new MessageSerials([
            new SerialRange(MessageSerials.CharacterNames, 0, 4),
            new SerialRange("message/system/System_Message.msg", SystemFirst, 6),
        ]);
        var cleaner = new TextCleaner(TextCleanerRules.None);
        var focus = new PartyFocus(serials, announcer, cleaner)
        {
            ProtagonistName = () => "Will",
            PartySlots = party,
            StatusPageOpen = () => page!.Open,
        };
        page = new StatusPage(serials, announcer, cleaner, focus) { MenusOpen = () => menusOpen };
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(focus);
        cursors.Observe(page);
        cursors.Observe(screens);
        screens.Observe(focus);
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        messages.ObserveSerials(page);
        messages.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 21,
            Source(MemberLabels.Zip(MemberTexts))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 22, Source([
            ("System_General_05", "St"), ("System_General_06", "Ma"), ("System_General_07", "En"),
            ("System_General_08", "Ag"), ("System_General_09", "Lk"), ("MainMenu_Party_05", "Royal Virtues"),
        ])));
        party.Members =
        [
            new PartyMember(0, 1, 550, 550, 120, 0, Level: 60, Stats: [30, 25, 28, 27, 22]),
            new PartyMember(1, 3, 480, null, 90, 0, Level: 40, Stats: [20, 15, 18, 17, 12]),
        ];
    }

    private static string Source(IEnumerable<(string Label, string Text)> messages) => string.Join("\n\n",
        messages.Select(each => $"//--------\n@{each.Label}\n{{\n{each.Text}\n<WAIT>\n}}"));

    // The Party list's names in one run, then its settled cursor on row.
    private void OnParty(int row)
    {
        foreach (var serial in Enumerable.Range(0, 4))
        {
            messages.Resolved(new SerialResolved(serial, 9));
        }
        Cursor(PartyClass, row);
    }

    // The page's opening fetches: the five stat names (flags 8), a heading (flags 6), then the character's name.
    private void StatNamesFetched(int nameSerial)
    {
        foreach (var serial in Enumerable.Range(SystemFirst, 5))
        {
            messages.Resolved(new SerialResolved(serial, StatusPage.StatNameFlags));
        }
        messages.Resolved(new SerialResolved(SystemFirst + 5, 6));
        messages.Resolved(new SerialResolved(nameSerial, 9));
    }

    private void Cursor(string screenClass, int index) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, 0x1, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, Count));

    // One press: the read with the button down, then the read with it let go.
    private void Press(int button)
    {
        page.Pad(0, button, made: true);
        page.Pad(0, 0, made: true);
    }

    private List<Announcement> Lines() => [.. announcer.Said.Skip(mark)];

    private List<string> Said() => [.. Lines().Select(said => said.Text)];

    [Fact]
    public void YOnPartySaysTheCharacterAndTheirStatsOnceTheStatNamesAreFetched()
    {
        OnParty(2);
        mark = announcer.Said.Count;
        Press(Y);
        Assert.Empty(Said());

        StatNamesFetched(1);

        Assert.Equal(["Status, Hulkenberg, level 40, 480 HP, 90 MP, St 20, Ma 15, En 18, Ag 17, Lk 12"], Said());
        Assert.Equal(SpeechKind.Navigation, Assert.Single(Lines()).Kind);
        Assert.True(Lines()[0].Interrupt);
    }

    [Fact]
    public void FullHpIsSaidAsMax()
    {
        OnParty(0);
        mark = announcer.Said.Count;
        Press(Y);
        StatNamesFetched(0);

        Assert.Equal(["Status, Will, level 60, 550 max HP, 120 MP, St 30, Ma 25, En 28, Ag 27, Lk 22"], Said());
    }

    [Fact]
    public void RbAndLbSwitchToTheNextAndPreviousCharacterWrappingAround()
    {
        OnParty(1);
        Press(Y);
        StatNamesFetched(0);
        mark = announcer.Said.Count;

        Press(RB);
        Press(LB);
        Press(LB);
        Press(LB);

        Assert.Equal(
        [
            "Hulkenberg, level 40, 480 HP, 90 MP, St 20, Ma 15, En 18, Ag 17, Lk 12",
            "Strohl",
            "Will, level 60, 550 max HP, 120 MP, St 30, Ma 25, En 28, Ag 27, Lk 22",
            "Gallica",
        ], Said());
        Assert.All(Lines(), said => Assert.Equal(SpeechKind.Navigation, said.Kind));
    }

    [Fact]
    public void AHeldShoulderSwitchesOnce()
    {
        OnParty(2);
        Press(Y);
        StatNamesFetched(1);
        mark = announcer.Said.Count;

        page.Pad(0, RB, made: true);
        page.Pad(0, RB, made: true);
        page.Pad(0, RB, made: false);

        Assert.Equal(["Heismay"], Said());
    }

    [Fact]
    public void ASecondOpeningSpeaksAtOnceWithTheStatNamesKnown()
    {
        OnParty(2);
        Press(Y);
        StatNamesFetched(1);
        Cursor(PartyClass, 2);
        mark = announcer.Said.Count;

        Press(Y);

        Assert.Equal(["Status, Hulkenberg, level 40, 480 HP, 90 MP, St 20, Ma 15, En 18, Ag 17, Lk 12"], Said());
    }

    [Fact]
    public void ACursorRecordEndsThePage()
    {
        OnParty(2);
        Press(Y);
        StatNamesFetched(1);
        Cursor(PartyClass, 2);
        mark = announcer.Said.Count;

        Press(RB);

        Assert.Empty(Said());
    }

    [Fact]
    public void YElsewhereOrWithTheMenusClosedSaysNothing()
    {
        OnParty(2);
        StatNamesFetched(1);
        Cursor(TacticsClass, 0);
        mark = announcer.Said.Count;
        Press(Y);
        Cursor(PartyClass, 2);
        mark = announcer.Said.Count;
        menusOpen = false;
        Press(Y);

        Assert.Empty(Said());
        Assert.False(page.Open);
    }

    [Fact]
    public void ThePagesNameFetchesLeaveThePartyRowsNamed()
    {
        OnParty(1);
        Press(Y);
        StatNamesFetched(1);
        Press(RB);
        messages.Resolved(new SerialResolved(2, 9));
        Cursor(PartyClass, 1);
        mark = announcer.Said.Count;
        Cursor(PartyClass, 2);

        Assert.Equal(["Hulkenberg, 480 HP, 90 MP, front row, 3 of 5"], Said());
    }

    private sealed class FakeParty : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members { get; set; } = [];

        IReadOnlyList<PartyMember> IBattleParty.Members() => Members;
    }
}
