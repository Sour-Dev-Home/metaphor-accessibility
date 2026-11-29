using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The battle Order menu's Party screen (#258): each row says the member's name, as the screen fetched it by
/// serial, and HP and MP from the party read, as the 2026-11-23 evening log ran (a name fetched as the screen opened,
/// one on the first landing on a row, none for the protagonist). Made-up names and numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class PartyScreenFocusTests
{
    private const int NameFirst = 500;
    private const string PartyClass = "BTL_OrderPartyBattleMember@ope@ui@app";
    private static readonly string[] Names = ["Hero", "Ally Two", "Ally Three"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly Party party = new();
    private readonly MessageSerials serials = new([new SerialRange(MessageSerials.CharacterNames, NameFirst, 3)]);
    private readonly PartyScreenFocus focus;
    private long now = 10_000;

    public PartyScreenFocusTests()
    {
        serials.Observe(new MessageFileCompiled("EN/message/CharaName.msg", 1, string.Join("\n\n",
            Names.Select((text, at) => $"//--------\n@CharaName_{at:000}\n{{\n{text}\n<WAIT>\n}}"))));
        party.Now =
        [
            new PartyMember(0, PartyScreenFocus.Protagonist, 200, 250, 30),
            new PartyMember(1, 5, 120, null, 40),
            new PartyMember(2, 8, 90, null, null),
        ];
        focus = new PartyScreenFocus(serials, new TextCleaner(TextCleanerRules.None), party, announcer, () => now)
        {
            ProtagonistName = () => "Typed",
        };
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Cursor(ScreenChange change, int index, Screen? screen = null) =>
        focus.Observe(new ScreenEvent(change, screen ?? BattleScreens.Party, PartyClass, index, Count: 4));

    private void Fetched(int position, int flags = PartyScreenFocus.NameFlags) =>
        focus.Observe(new SerialResolved(NameFirst + position, flags));

    [Fact]
    public void ANameFetchedAsTheScreenOpensNamesTheRowItLandsOn()
    {
        Fetched(1);
        now += 20;
        Cursor(ScreenChange.Entered, 1);

        Assert.Equal(["Party, Ally Two, 120 HP, 40 MP, 2 of 4"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void ANameFetchedJustAfterALandingSaysTheRowAgainWithIt()
    {
        Cursor(ScreenChange.Entered, 1);
        now += 500;
        Cursor(ScreenChange.FocusMoved, 2);
        now += 20;
        Fetched(2);

        Assert.Equal(["Party, 120 HP, 40 MP, 2 of 4", "90 HP, 3 of 4", "Ally Three, 90 HP, 3 of 4"], Said());
    }

    [Fact]
    public void ARowKeepsItsNameOnTheNextVisitAndTheProtagonistIsSaidByHisTypedName()
    {
        Cursor(ScreenChange.Entered, 2);
        Fetched(2);
        now += 500;
        Cursor(ScreenChange.FocusMoved, 0);
        Cursor(ScreenChange.Left, 0);
        now += 5_000;
        Cursor(ScreenChange.Entered, 2);

        Assert.Equal(
            ["Party, 90 HP, 3 of 4", "Party, Ally Three, 90 HP, 3 of 4", "Typed, 200 of 250 HP, 30 MP, 1 of 4",
             "Party, Ally Three, 90 HP, 3 of 4"],
            Said());
    }

    [Fact]
    public void ALateFetchAnotherFileOrAnotherScreenNamesNothing()
    {
        Cursor(ScreenChange.Entered, 1);
        now += 1_000;
        Fetched(1);
        Fetched(2, flags: 7);
        Cursor(ScreenChange.Entered, 0, new Screen("Orders", "BTL_OrderTop@ope@ui@app", OutsideMenus: true));

        Assert.Equal(["Party, 120 HP, 40 MP, 2 of 4"], Said());
        Assert.Null(focus.NameOf(5));
    }

    [Fact]
    public void TheLeftRowsNameFetchedWithAMoveNeverNamesTheRowLandedOn()
    {
        // The 2026-11-24 log (#922): a move fetches the row left behind in the same millisecond, 8 ms before the
        // landing; the landed row's own name follows 77 ms after it.
        Fetched(1);
        Cursor(ScreenChange.Entered, 1);
        now += 2_700;
        Fetched(1);
        now += 8;
        Cursor(ScreenChange.FocusMoved, 2);
        now += 77;
        Fetched(2);
        now += 1_000;
        Cursor(ScreenChange.FocusMoved, 1);
        now += 500;
        Fetched(1);
        now += 8;
        Cursor(ScreenChange.FocusMoved, 2);

        Assert.Equal(
            ["Party, Ally Two, 120 HP, 40 MP, 2 of 4", "90 HP, 3 of 4", "Ally Three, 90 HP, 3 of 4",
             "Ally Two, 120 HP, 40 MP, 2 of 4", "Ally Three, 90 HP, 3 of 4"],
            Said());
        Assert.Equal("Ally Three", focus.NameOf(8));
    }

    [Fact]
    public void ALandingsOwnNameReplacesAWrongOneKept()
    {
        Cursor(ScreenChange.Entered, 1);
        now += 20;
        Fetched(2);
        now += 1_000;
        Cursor(ScreenChange.FocusMoved, 1);
        now += 70;
        Fetched(1);

        Assert.Equal("Ally Two", focus.NameOf(5));
        Assert.Equal("Ally Two, 120 HP, 40 MP, 2 of 4", Said()[^1]);
    }

    [Fact]
    public void ARowWithNoMemberIsSaidByItsPosition()
    {
        Cursor(ScreenChange.Entered, 3);

        Assert.Equal(["Party, 4 of 4"], Said());
    }

    // #922: picking a member to swap said nothing of their row. The Formation bit set is the back row, unverified.
    [Fact]
    public void AMemberWhoseFormationBitIsReadSaysTheirRow()
    {
        party.Now =
        [
            new PartyMember(0, PartyScreenFocus.Protagonist, 200, 250, 30, Flags: 0),
            new PartyMember(1, 5, 120, null, 40, Flags: PartyMember.BackRowBit | 0x1),
        ];

        Cursor(ScreenChange.Entered, 0);
        now += 1_000;
        Cursor(ScreenChange.FocusMoved, 1);

        Assert.Equal(["Party, Typed, 200 of 250 HP, 30 MP, front row, 1 of 4", "120 HP, 40 MP, back row, 2 of 4"],
            Said());
    }

    // #922's session probe: a row said logs its Formation bit beside the name and row word it said when that changed,
    // as when the row is said again with a late name.
    [Fact]
    public void EachRowSaidLogsItsFormationBitBesideTheNameAndRowItSaid()
    {
        var logged = new List<string>();
        var logging = new PartyScreenFocus(serials, new TextCleaner(TextCleanerRules.None), party, announcer, () => now)
        {
            Log = logged.Add,
        };
        party.Now =
        [
            new PartyMember(0, PartyScreenFocus.Protagonist, 200, 250, 30),
            new PartyMember(1, 5, 120, null, 40, Flags: PartyMember.BackRowBit),
        ];

        logging.Observe(new ScreenEvent(ScreenChange.Entered, BattleScreens.Party, PartyClass, 0, Count: 4));
        now += 1_000;
        logging.Observe(new ScreenEvent(ScreenChange.FocusMoved, BattleScreens.Party, PartyClass, 1, Count: 4));
        now += 20;
        logging.Observe(new SerialResolved(NameFirst + 1, PartyScreenFocus.NameFlags));
        now += 1_000;
        logging.Observe(new ScreenEvent(ScreenChange.FocusMoved, BattleScreens.Party, PartyClass, 0, Count: 4));
        now += 1_000;
        logging.Observe(new ScreenEvent(ScreenChange.FocusMoved, BattleScreens.Party, PartyClass, 1, Count: 4));

        // Revisiting rows whose bit, row and name are unchanged logs nothing more.
        Assert.Equal(
            [
                "formation-row index=0 unit=1 rowBit=? says=? name=?",
                "formation-row index=1 unit=5 rowBit=1 says=\"back row\" name=?",
                "formation-row index=1 unit=5 rowBit=1 says=\"back row\" name=\"Ally Two\"",
            ],
            logged.Where(line => line.StartsWith("formation-row", StringComparison.Ordinal)));
    }

    private sealed class Party : IBattleParty
    {
        public IReadOnlyList<PartyMember> Now { get; set; } = [];

        public IReadOnlyList<PartyMember> Members() => Now;
    }
}
