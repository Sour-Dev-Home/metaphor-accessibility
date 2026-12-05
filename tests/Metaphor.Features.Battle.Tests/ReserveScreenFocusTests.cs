using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The Party screen's reserve list (#922), as the 2026-11-24 log ran: each landing's own name fetched about
/// 75 ms after it, and a move fetching the row it leaves in its own millisecond, before the landing. Made-up names.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ReserveScreenFocusTests
{
    private const int NameFirst = 500;
    private const string ReserveClass = "BTL_OrderPartyReserve@ope@ui@app";
    private static readonly string[] Names = ["Ally One", "Ally Two", "Ally Three"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageSerials serials = new([new SerialRange(MessageSerials.CharacterNames, NameFirst, 3)]);
    private readonly ReserveScreenFocus focus;
    private long now = 10_000;

    public ReserveScreenFocusTests()
    {
        serials.Observe(new MessageFileCompiled("EN/message/CharaName.msg", 1, string.Join("\n\n",
            Names.Select((text, at) => $"//--------\n@CharaName_{at:000}\n{{\n{text}\n<WAIT>\n}}"))));
        focus = new ReserveScreenFocus(serials, new TextCleaner(TextCleanerRules.None), announcer, () => now);
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Cursor(ScreenChange change, int index, Screen? screen = null) =>
        focus.Observe(new ScreenEvent(change, screen ?? BattleScreens.Reserve, ReserveClass, index, Count: 3));

    private void Fetched(int position, int flags = ReserveScreenFocus.NameFlags) =>
        focus.Observe(new SerialResolved(NameFirst + position, flags));

    [Fact]
    public void EachLandingIsSaidThenNamedByTheNameFetchedAfterIt()
    {
        Cursor(ScreenChange.Entered, 0);
        now += 75;
        Fetched(0);
        now += 900;
        Fetched(0);
        now += 8;
        Cursor(ScreenChange.FocusMoved, 1);
        now += 76;
        Fetched(1);

        Assert.Equal(["Reserve, 1 of 3", "Reserve, Ally One, 1 of 3", "2 of 3", "Ally Two, 2 of 3"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void ARowNamedOnceKeepsItsNameUntilTheListOpensAgain()
    {
        Cursor(ScreenChange.Entered, 1);
        now += 70;
        Fetched(1);
        now += 1_000;
        Cursor(ScreenChange.FocusMoved, 0);
        now += 1_000;
        Cursor(ScreenChange.FocusMoved, 1);
        Cursor(ScreenChange.Left, 1);
        now += 5_000;
        Cursor(ScreenChange.Entered, 1);

        Assert.Equal(
            ["Reserve, 2 of 3", "Reserve, Ally Two, 2 of 3", "1 of 3", "Ally Two, 2 of 3", "Reserve, 2 of 3"],
            Said());
    }

    [Fact]
    public void AnotherScreenOrAnotherFileNamesNothing()
    {
        Cursor(ScreenChange.Entered, 0, BattleScreens.Party);
        Fetched(0);
        Cursor(ScreenChange.Entered, 0);
        Fetched(1, flags: 7);

        Assert.Equal(["Reserve, 1 of 3"], Said());
    }

    // #1102: with the health setting on, a named row adds its unit's HP, MP and row, read by its CharaName_PCnn label's
    // unit. Made-up names and values; labels as the game's (docs/raw-sources/camp-party-reserve-rows-message-log-2026-11-30.md).
    private (ReserveScreenFocus Focus, List<string> Logged) Health(bool on, params PartyMember[] reserves)
    {
        var labelled = new MessageSerials([new SerialRange(MessageSerials.CharacterNames, NameFirst, 3)]);
        labelled.Observe(new MessageFileCompiled("EN/message/CharaName.msg", 1, string.Join("\n\n",
            ["//--------\n@CharaName_PC02_One\n{\nAlly One\n<WAIT>\n}", "//--------\n@CharaName_PC03_Two\n{\nAlly Two\n<WAIT>\n}",
                "//--------\n@Other_Label\n{\nAlly Three\n<WAIT>\n}"])));
        List<string> logged = [];
        var healthy = new ReserveScreenFocus(labelled, new TextCleaner(TextCleanerRules.None), announcer, () => now)
        {
            Party = new Reserves(reserves),
            HealthOn = () => on,
            Log = logged.Add,
        };
        return (healthy, logged);
    }

    private void Land(ReserveScreenFocus on, ScreenChange change, int index, int position)
    {
        on.Observe(new ScreenEvent(change, BattleScreens.Reserve, ReserveClass, index, Count: 3));
        now += 75;
        on.Observe(new SerialResolved(NameFirst + position, ReserveScreenFocus.NameFlags));
    }

    [Fact]
    public void WithHealthOnANamedRowSaysItsUnitsHpMpAndRow()
    {
        var (healthy, logged) = Health(true,
            new PartyMember(-1, 2, 480, null, Mp: 210, Flags: PartyMember.BackRowBit),
            new PartyMember(-1, 3, 527, 527, Mp: 544, Flags: 0));

        Land(healthy, ScreenChange.Entered, 0, 0);
        now += 500;
        Land(healthy, ScreenChange.FocusMoved, 1, 1);

        Assert.Equal(
            ["Reserve, 1 of 3", "Reserve, Ally One, 480 HP, 210 MP, back row, 1 of 3", "2 of 3",
                "Ally Two, 527 max HP, 544 MP, front row, 2 of 3"],
            Said());
        Assert.Contains("reserve-row index=1 label=CharaName_PC03_Two unit=3 hp=527 mp=544 flags=0x0", logged);
    }

    [Fact]
    public void WithHealthOffOrNoUnitARowSaysItsNameOnly()
    {
        var reserve = new PartyMember(-1, 2, 480, null, Mp: 210, Flags: 0);
        var (off, _) = Health(false, reserve);
        Land(off, ScreenChange.Entered, 0, 0);
        var (on, _) = Health(true, reserve);
        now += 500;
        Land(on, ScreenChange.Entered, 2, 2);
        now += 500;
        Land(on, ScreenChange.FocusMoved, 1, 1);

        Assert.Equal(
            ["Reserve, 1 of 3", "Reserve, Ally One, 1 of 3", "Reserve, 3 of 3", "Reserve, Ally Three, 3 of 3", "2 of 3",
                "Ally Two, 2 of 3"],
            Said());
    }

    private sealed class Reserves(IReadOnlyList<PartyMember> reserves) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [];

        public PartyMember? Member(int unit) => reserves.FirstOrDefault(member => member.Unit == unit);
    }
}
