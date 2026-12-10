using System.Buffers.Binary;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;



namespace Metaphor.Features.Menus.Tests;

/// <summary>The camp Status page (#218, #156), which has no cursor record of its own: Y on Party opens it on the focused
/// row, LB and RB switch character, and each says the name, level and the five stats. Hook events in (pad reads,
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
    private const int Poison = 0x1;
    private const int SwordId = 0x0012;
    private const int RingId = 0x3004;

    private static readonly string[] MemberLabels =
        ["CharaName_PC02_Stroll", "CharaName_PC03_Hulkenberg", "CharaName_PC04_Haizame", "CharaName_PC11_Gallica"];
    private static readonly string[] MemberTexts = ["Strohl", "Hulkenberg", "Heismay", "Gallica"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private readonly FakeParty party = new();
    private readonly StatusPage page;
    private FakeItems? items = new();
    private bool menusOpen = true;
    private bool expToNext;
    private bool scripted;
    private LevelExpTable? levels;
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
            MillisecondsNow = () => Environment.TickCount64,
            ProtagonistName = () => "Will",
            PartySlots = party,
            StatusPageOpen = () => page!.Open,
        };
        page = new StatusPage(serials, announcer, cleaner, focus)
        {
            MenusOpen = () => menusOpen,
            Equipment = () => items,
            ConditionName = mask => mask == Poison ? "Poison" : null,
            ExpToNextOn = () => expToNext,
            LevelExp = () => levels,
            OpenedDirectlyOn = () => scripted,
        };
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
            new PartyMember(0, 1, 550, 550, 120, 0, Level: 60, Stats: [30, 25, 28, 27, 22],
                Conditions: 0, Equipment: [0, 0x1000, 0x2000, 0x3000]),
            new PartyMember(1, 3, 480, null, 90, 0, Level: 40, Stats: [20, 15, 18, 17, 12],
                Conditions: 0, Equipment: [0, 0x1000, 0x2000, 0x3000]),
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

        Assert.Equal(["Status, Hulkenberg, level 40, St 20, Ma 15, En 18, Ag 17, Lk 12"], Said());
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

        Assert.Equal(["Status, Will, level 60, St 30, Ma 25, En 28, Ag 27, Lk 22"], Said());
    }

    // Opens the page on Will, row 0, with his unit as given.
    private void OpenOnWill(PartyMember will)
    {
        party.Members = [will, party.Members[1]];
        OnParty(0);
        mark = announcer.Said.Count;
        Press(Y);
        StatNamesFetched(0);
    }

    private static PartyMember Will(int conditions = 0, int[]? equipment = null, int? exp = null) =>
        new(0, 1, 550, 550, 120, 0, Level: 60, Stats: [30, 25, 28, 27, 99], Conditions: conditions, Exp: exp,
            Equipment: equipment ?? [SwordId, 0x1000, 0x2000, RingId]);

    [Fact]
    public void TheStatsAddEachEquippedItemsBonusClampedTo99()
    {
        OpenOnWill(Will());

        // The sword adds St 3 and Lk 2, the ring Ma 1 and En -2.
        Assert.Equal(["Status, Will, level 60, St 33, Ma 26, En 26, Ag 27, Lk 99"], Said());
    }

    [Fact]
    public void AStatABonusTakesBelowOneIsSaidAsOne()
    {
        OpenOnWill(Will() with { Stats = [30, 25, 1, 27, 22] });

        Assert.Contains(", En 1, ", Assert.Single(Said()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, 0x0)]
    [InlineData(true, 0x2)]
    [InlineData(true, 0x0, 0x0099)]
    public void StatsThatCantBeKnownAreLeftOut(bool tables, int conditions, int unknownItem = SwordId)
    {
        items = tables ? items : null;
        OpenOnWill(Will(conditions, [unknownItem, 0x1000, 0x2000, RingId]));

        Assert.StartsWith("Status, Will, level 60", Assert.Single(Said()), StringComparison.Ordinal);
        Assert.DoesNotContain(", St ", Said()[0], StringComparison.Ordinal);
    }

    [Fact]
    public void TheExpAndEachConditionComeAfterTheStats()
    {
        OpenOnWill(Will(conditions: Poison | 0x4, equipment: [0, 0x1000, 0x2000, 0x3000], exp: 123456));

        Assert.Equal(["Status, Will, level 60, St 30, Ma 25, En 28, Ag 27, Lk 99, 123456 EXP, " +
            "Poison, condition 3"], Said());
    }

    // A level table where level n starts at n × 1000 EXP, for the protagonist only.
    private static LevelExpTable Levels()
    {
        var bytes = new byte[LevelExpTable.Start + (LevelExpTable.RowSize * LevelExpTable.MaxLevel)];
        for (var level = 1; level <= LevelExpTable.MaxLevel; level++)
        {
            var row = bytes.AsSpan(LevelExpTable.Start + ((level - 1) * LevelExpTable.RowSize));
            BinaryPrimitives.WriteUInt16LittleEndian(row, 1);
            BinaryPrimitives.WriteUInt16LittleEndian(row[2..], (ushort)level);
            BinaryPrimitives.WriteUInt32LittleEndian(row[4..], (uint)(level * 1000));
        }
        return LevelExpTable.Parse(bytes)!;
    }

    [Theory]
    [InlineData(true, 60500, ", Lk 99, 500 EXP to next level, Poison")]
    [InlineData(true, 99999, ", Lk 99, Poison")] // the read doesn't fit level 60: nothing, never a wrong number
    [InlineData(false, 60500, ", Lk 99, 60500 EXP, Poison")]
    public void WithTheSettingOnTheExpToTheNextLevelTakesTheTotalsPlace(bool on, int exp, string says)
    {
        expToNext = on;
        levels = Levels();
        OpenOnWill(Will(conditions: Poison, equipment: [0, 0x1000, 0x2000, 0x3000], exp: exp));

        Assert.EndsWith(says, Assert.Single(Said()), StringComparison.Ordinal);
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
            "Hulkenberg, level 40, St 20, Ma 15, En 18, Ag 17, Lk 12",
            "Strohl",
            "Will, level 60, St 30, Ma 25, En 28, Ag 27, Lk 22",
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

        Assert.Equal(["Status, Hulkenberg, level 40, St 20, Ma 15, En 18, Ag 17, Lk 12"], Said());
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

    // #1691: a field script (CampStatus_OpenWithFixCharacter) may open the page with no Party list before it, so its own
    // fetches open it: the stat names, then the character's name, whose PCnn names the member.
    [Fact]
    public void OpenedWithoutThePartyListItSaysTheCharacterItsNameFetchNames()
    {
        scripted = true;
        menusOpen = false;

        StatNamesFetched(1);

        Assert.Equal(["Status, Hulkenberg, level 40, St 20, Ma 15, En 18, Ag 17, Lk 12"], Said());
        Assert.True(page.Open);
    }

    [Fact]
    public void OpenedWithoutThePartyListOnAMemberItCantReadItSaysTheName()
    {
        scripted = true;

        StatNamesFetched(2);

        Assert.Equal(["Status, Heismay"], Said());
    }

    // The new-skill view's fetches (docs/raw-sources/new-skill-view-message-log-2026-12-01.md): the same stat names,
    // then a skill's text (flags 7) and name before a member's name, so it isn't the Status page.
    [Fact]
    public void TheNewSkillViewsFetchesDontOpenIt()
    {
        scripted = true;
        foreach (var serial in Enumerable.Range(SystemFirst, 5))
        {
            messages.Resolved(new SerialResolved(serial, StatusPage.StatNameFlags));
        }
        messages.Resolved(new SerialResolved(SystemFirst + 5, 7));

        messages.Resolved(new SerialResolved(1, 9));

        Assert.Empty(Said());
        Assert.False(page.Open);
    }

    [Fact]
    public void OpenedWithoutThePartyListWithTheSettingOffItSaysNothing()
    {
        StatNamesFetched(1);

        Assert.Empty(Said());
        Assert.False(page.Open);
    }

    [Fact]
    public void OpenedWithoutThePartyListShouldersDontSwitchAndACursorRecordEndsIt()
    {
        scripted = true;
        OnParty(0);
        Cursor(TacticsClass, 0);
        StatNamesFetched(1);
        mark = announcer.Said.Count;

        Press(RB);
        Assert.Empty(Said());

        Cursor(TacticsClass, 0);
        Assert.False(page.Open);
        messages.Resolved(new SerialResolved(1, 9));
        Assert.Empty(Said());
    }

    [Fact]
    public void WithTheSettingOnYOnPartyStillSaysTheRowOnce()
    {
        scripted = true;
        OnParty(2);
        mark = announcer.Said.Count;
        Press(Y);

        StatNamesFetched(1);

        Assert.Equal(["Status, Hulkenberg, level 40, St 20, Ma 15, En 18, Ag 17, Lk 12"], Said());
    }

    private sealed class FakeParty : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members { get; set; } = [];

        IReadOnlyList<PartyMember> IBattleParty.Members() => Members;
    }

    // A sword (St +3, Lk +2) and a ring (Ma +1, En -2); made-up IDs and bonuses.
    private sealed class FakeItems : IEquipmentItems
    {
        public EquipmentItem? ById(int id) => id switch
        {
            SwordId => new EquipmentItem(id, "00", []) { Bonuses = [3, 0, 0, 0, 2] },
            RingId => new EquipmentItem(id, "01", []) { Bonuses = [0, 1, -2, 0, 0] },
            _ => null,
        };

        public EquipmentItem? ByName(string labelHash) => null;
    }
}
