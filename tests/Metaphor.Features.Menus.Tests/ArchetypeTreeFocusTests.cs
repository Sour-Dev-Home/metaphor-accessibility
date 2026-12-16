using System.Buffers.Binary;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Archetype Tree (#220): the character pick says "Archetype Tree" and each row's character, and the tree,
/// which has no cursor, says each archetype it fetches with flags 10 with the rank the character has earned in it
/// (docs/findings/class-name-and-battle-item-tab-serials.md). Hook events in, announcements out; made-up file text
/// only.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeTreeFocusTests
{
    private const string PickClass = "AcademiaClassGetCharaSel@ope@ui@app";
    private const string DetailsClass = "AcademiaClassDetailChoice@ope@ui@app";
    private const string RootClass = "RootMenuChoice@ope@ui@app";
    private const int FirstLine = 9441;
    private const int FirstClass = 1082;
    private const int Strohl = 1;
    private const int Hulkenberg = 2;
    private const int Hacker = FirstClass + 1;
    private const int Unused = FirstClass + 2;
    private const int Brute = FirstClass + 3;

    private const int FirstSystem = 1600;
    private const int Requirement = FirstSystem;
    private const int Studied = FirstSystem + 1;
    private const int Secret = FirstSystem + 2;
    private const int FirstHelp = 1700;
    private static readonly ScreenEvent PickFocus = new(ScreenChange.FocusMoved, ArchetypeTreeFocus.CharacterPick, PickClass, 0, 7);

    private readonly RecordingAnnouncer announcer = new();
    private long now;
    private readonly CursorEvents cursors;
    private readonly MessageEvents messages = new();
    private readonly ArchetypeTreeFocus focus;
    private bool on = true;
    private bool describe;
    private bool values;
    private FakeShown shown = new(Character: 2);

    public ArchetypeTreeFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([
            new SerialRange(MessageSerials.CharacterNames, 0, 3),
            new SerialRange(MessageSerials.ArchetypeNames, FirstLine, 3),
            new SerialRange(MessageSerials.ClassNames, FirstClass, 4),
            new SerialRange("message/system/System_Message.msg", FirstSystem, 4),
            new SerialRange(MessageSerials.ArchetypeHelp, FirstHelp, 4),
        ]);
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 21, string.Join("\n\n",
            Entry("System_Academy_02", "Requires"), Entry("System_Academy_24", "Studied"),
            Entry("System_secret_ClassName", "Inconnu"), Entry("System_Academy_22", "Condition"))));
        messages.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 1, string.Join("\n\n",
            Entry("CharaName_PC01_Hero", "Hero"), Entry("CharaName_PC02_Stroll", "Strohl"),
            Entry("CharaName_PC03_Hulkenberg", "Hulkenberg"))));
        messages.Compiled(new MessageFileCompiled("EN/message/ATCategoryName.msg", 30, string.Join("\n\n",
            Entry("ATCategoryName_01", "Seeker"), Entry("ATCategoryName_02", "Mage"), Entry("ATCategoryName_03", "Warrior"))));
        messages.Compiled(new MessageFileCompiled("EN/message/ClassName.msg", 5, string.Join("\n\n",
            Entry("ClassName_01_01", "Seeker"), Entry("ClassName_01_03", "Hacker"),
            Entry("ClassName_01_04", "@ClassName_01_04"), Entry("ClassName_03_02", "Brute"))));
        CompileHelp("Academy_Text_HELP_CLASS02");
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        focus = new ArchetypeTreeFocus(serials, announcer, new TextCleaner(TextCleanerRules.None), () => on)
        {
            ProtagonistName = () => "Will",
            Describe = () => describe,
            Tables = new FakeTables(),
            ValuesOn = () => values,
            Units = new FakeUnits(),
            Shown = () => shown,
            Visited = screens.Interlude,
        };
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        messages.ObserveSerials(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    // The archetype descriptions, one per ClassName position; the Hacker's under the label and with the body given.
    private void CompileHelp(string hackerLabel, string hackerText = "Hacker help") =>
        messages.Compiled(new MessageFileCompiled("EN/message/system/Academy_Message_2.msg", 134, string.Join("\n\n",
            Entry("Academy_Text_HELP_CLASS01", "Seeker help"), Entry(hackerLabel, hackerText),
            Entry("Academy_Text_HELP_CLASS03", "@Academy_Text_HELP_CLASS03"), Entry("Academy_Text_HELP_CLASS04", "Brute help"))));

    private void Cursor(string screenClass, int index, int count = 7) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0, Flags: 0x66,
            screenClass, count));

    // The pick's opening, as on 2026-11-23: the protagonist's archetype, then the members' names in row order.
    private void OpenPick()
    {
        messages.Resolved(new SerialResolved(Hacker, 9));
        messages.Resolved(new SerialResolved(Strohl, 9));
        messages.Resolved(new SerialResolved(Hulkenberg, 9));
        Cursor(PickClass, 0);
    }

    private void Node(int serial) => messages.Resolved(new SerialResolved(serial, ArchetypeTreeFocus.NodeFlags));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // #220: the pick said positions only, as an unknown screen.
    [Fact]
    public void ThePickSaysItsNameThenEachCharacter()
    {
        OpenPick();
        Cursor(PickClass, 2);

        Assert.Equal(["Archetype Tree, Will, 1 of 7", "Hulkenberg, 3 of 7"], Said());
    }

    // #2026: the tree's nodes come from fetches, not a cursor, so the pick's cursor reporting again said nothing.
    [Fact]
    public void BackOnThePickAfterTheTreeSaysItsRowAgain()
    {
        OpenPick();
        Node(Hacker);
        now += 1000;
        Cursor(PickClass, 0);

        Assert.Equal(["Archetype Tree, Will, 1 of 7", "Hacker, rank 17", "Archetype Tree, Will, 1 of 7"], Said());
    }

    [Fact]
    public void ThePickRedrawnWithoutTheTreeBetweenSaysNothingAgain()
    {
        OpenPick();
        now += 1000;
        Cursor(PickClass, 0);

        Assert.Equal(["Archetype Tree, Will, 1 of 7"], Said());
    }

    [Fact]
    public void ANodeFetchedOverAnotherScreenLeavesThatScreenAlone()
    {
        OpenPick();
        Cursor(DetailsClass, 0, count: 6);
        Node(Hacker);
        now += 1000;
        var before = Said().Count();
        Cursor(DetailsClass, 0, count: 6);

        Assert.Equal(before, Said().Count());
    }

    [Fact]
    public void BackOnThePickAtAnotherRowSaysOneLine()
    {
        OpenPick();
        Node(Hacker);
        now += 1000;
        Cursor(PickClass, 2);

        Assert.Equal(["Archetype Tree, Will, 1 of 7", "Hacker, rank 17", "Archetype Tree, Hulkenberg, 3 of 7"], Said());
    }

    // #1995: "Pugilist, Brawler, rank 2" said the line and the place in it, not the rank the character has.
    [Fact]
    public void EachArchetypeTheTreeFocusesIsSaidWithTheRankTheCharacterHasEarned()
    {
        OpenPick();
        Node(Hacker);
        Node(Brute);

        Assert.Equal(["Hacker, rank 17", "Brute, not studied"], Said().Skip(1));
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void TheTreeSpeaksAgainAfterDetailsCloses()
    {
        OpenPick();
        Cursor(DetailsClass, 0, count: 6);
        Node(Brute);

        Assert.Equal("Brute, not studied", Said().Last());
    }

    // #1973: a details view is named by what it fetches, not by its class, and the tree went silent after it.
    [Fact]
    public void TheTreeSpeaksAndGivesDetailsAgainAfterDetailsNamedByTheirFetches()
    {
        OpenPick();
        Cursor(SkillGetScreens.ScreenClass, 0, count: 5);
        var details = new ScreenEvent(ScreenChange.Entered, NewSkillFocus.Screen, SkillGetScreens.ScreenClass, 0, 5);
        Assert.False(focus.OnNode);
        Assert.Null(focus.Details(details));

        Node(Brute);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Brute, not studied", Said().Last());
        Assert.True(focus.OnNode);
        Assert.Equal("Studied", focus.Details(details));
    }

    [Fact]
    public void DetailsOpenedOutsideTheTreeStartNoVisit()
    {
        shown = new(Character: null, IsShown: false, TakesInput: false);
        Cursor(RootClass, 0, count: 9);
        Cursor(SkillGetScreens.ScreenClass, 0, count: 5);
        var before = announcer.Said.Count;
        Node(Brute);

        Assert.Equal(before, announcer.Said.Count);
    }

    [Fact]
    public void ANodeFetchOutsideTheTreesVisitIsNotSaid()
    {
        shown = new(Character: null, IsShown: false, TakesInput: false);
        OpenPick();
        Cursor(RootClass, 0, count: 9);
        var before = announcer.Said.Count;
        Node(Brute);

        Assert.Equal(before, announcer.Said.Count);
    }

    [Fact]
    public void AnUnusedSlotIsNotSaid()
    {
        OpenPick();
        Node(Unused);

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void OffThePickSaysPositionsAndTheTreeNothing()
    {
        on = false;
        OpenPick();
        Cursor(PickClass, 1);
        Node(Brute);

        Assert.Equal(["Archetype Tree, 1 of 7", "2 of 7"], Said());
    }

    [Fact]
    public void ThePickIsAKnownScreen() => Assert.Contains(ArchetypeTreeFocus.CharacterPick, KnownScreens.All);

    // #933: the details key on the tree said "No more details". Descriptions are off here, though their file is kept.
    [Fact]
    public void TheDetailsOfAStudiedNodeSayStudied()
    {
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Studied", focus.Details(PickFocus));
    }

    [Fact]
    public void TheDetailsOfANodeNotStudiedSayTheRequirementAndTheArchetypesItNeeds()
    {
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));
        Node(Brute);
        messages.Resolved(new SerialResolved(Requirement, 6));
        messages.Resolved(new SerialResolved(Hacker, ArchetypeTreeFocus.MemberFlags));

        Assert.Equal("Requires, Hacker", focus.Details(PickFocus));
    }

    // Class IDs are ClassName positions from 1: Seeker 1, Hacker 2, Brute 4. Brute needs Hacker at rank 20 and Seeker
    // at 10, costs 8000 before discounts and is weak to Fire.
    private sealed class FakeTables : IArchetypeTables
    {
        public IReadOnlyList<AffinityEntry>? Affinities(int classId) => classId switch
        {
            4 => [.. Enumerable.Range(0, 19).Select(at => at == (int)AffinityElement.Fire
                ? new AffinityEntry(30, AffinityFlags.Weak)
                : at == (int)AffinityElement.Dark ? new AffinityEntry(10, AffinityFlags.Resist) : new AffinityEntry(20, AffinityFlags.None))],
            _ => null,
        };

        public int? NeededRank(int classId, int prerequisite) =>
            Prerequisites(classId).FirstOrDefault(need => need.ClassId == prerequisite) is { ClassId: > 0 } found
                ? found.Rank
                : null;

        public IReadOnlyList<ArchetypePrerequisite> Prerequisites(int classId) =>
            classId == 4 ? [new(2, 20), new(1, 10)] : [];

        public int? StudyCost(int classId) => classId == 4 ? 8000 : null;
    }

    private void FocusBruteNeedingHacker()
    {
        OpenPick();
        Node(Brute);
        messages.Resolved(new SerialResolved(Requirement, 6));
        messages.Resolved(new SerialResolved(Hacker, ArchetypeTreeFocus.MemberFlags));
    }

    // #933 and #160: the tree named the archetypes a node needs but not their ranks, and showed affinities as icons.
    [Fact]
    public void WithValuesOnTheDetailsSayEachNeededRankThenTheAffinities()
    {
        values = true;
        FocusBruteNeedingHacker();

        Assert.Equal("Requires, Hacker rank 20, Seeker rank 10, 8000 MAG before discounts, weak to Fire, resists Dark",
            focus.Details(PickFocus));
    }

    // #933 by ear: Pugilist and Magic Knight said "Study Requirements, <MAG>" with no archetype, since the tree fetched
    // none of their names; the study record lists them all.
    [Fact]
    public void WithValuesOnEveryNeededArchetypeIsSaidThoughTheTreeFetchedNone()
    {
        values = true;
        OpenPick();
        Node(Brute);
        messages.Resolved(new SerialResolved(Requirement, 6));

        Assert.Equal("Requires, Hacker rank 20, Seeker rank 10, 8000 MAG before discounts, weak to Fire, resists Dark",
            focus.Details(PickFocus));
    }

    // #933 by ear: the screen showed 6900 MAG for Pugilist, the mod the table's 9200; a follower's ability lowers it.
    [Fact]
    public void TheGamesOwnCostIsSaidOverTheTables()
    {
        values = true;
        FocusBruteNeedingHacker();
        focus.GameCost(4, 6000);

        Assert.Equal("Requires, Hacker rank 20, Seeker rank 10, 6000 MAG, weak to Fire, resists Dark", focus.Details(PickFocus));
    }

    [Fact]
    public void AGameCostForAnotherArchetypeIsNotSaid()
    {
        values = true;
        focus.GameCost(2, 6000);
        FocusBruteNeedingHacker();

        Assert.Contains("8000 MAG before discounts", focus.Details(PickFocus), StringComparison.Ordinal);
    }

    [Fact]
    public void AGameCostOfNothingSaysNoMag()
    {
        values = true;
        FocusBruteNeedingHacker();
        focus.GameCost(4, 0);

        Assert.DoesNotContain("MAG", focus.Details(PickFocus), StringComparison.Ordinal);
    }

    [Fact]
    public void TheListAsksForTheGamesCostOnlyWhileTheDetailsSayValues()
    {
        Assert.False(focus.WantsCost);
        values = true;
        Assert.True(focus.WantsCost);
        on = false;
        Assert.False(focus.WantsCost);
    }

    // #933: the tree shows "MAG needed" beside the requirements; ACADEMIA.bin's record gives the amount.
    [Fact]
    public void WithValuesOnANodeWithNoStudyStateSaysItsMagCost()
    {
        values = true;
        OpenPick();
        Node(Brute);

        Assert.Equal("Hacker rank 20, Seeker rank 10, 8000 MAG before discounts, weak to Fire, resists Dark",
            focus.Details(PickFocus));
    }

    [Fact]
    public void AStudiedNodeSaysItsAffinitiesAfterStudied()
    {
        values = true;
        OpenPick();
        Node(Brute);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Studied, weak to Fire, resists Dark", focus.Details(PickFocus));
    }

    [Fact]
    public void WithValuesOffTheDetailsSayNeitherRankNorAffinities()
    {
        FocusBruteNeedingHacker();

        Assert.Equal("Requires, Hacker", focus.Details(PickFocus));
    }

    [Fact]
    public void ACursorInputEndsTheNodesDetails()
    {
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));
        Cursor(PickClass, 1);

        Assert.Null(focus.Details(PickFocus));
    }

    [Fact]
    public void OffTheTreeHasNoDetails()
    {
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));
        on = false;

        Assert.Null(focus.Details(PickFocus));
    }

    // #933: the details key said the study state only, not the description under the archetype's name.
    [Fact]
    public void WithDescriptionsOnTheDetailsSayTheDescriptionThenStudied()
    {
        describe = true;
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Hacker help, Studied", focus.Details(PickFocus));
    }

    // #2019: "weak points., Study Requirements" was said, a comma right after the description's full stop.
    [Fact]
    public void ADescriptionThatEndsASentenceIsFollowedByASpaceNotAComma()
    {
        describe = true;
        CompileHelp("Academy_Text_HELP_CLASS02", "Hacker help.");
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Hacker help. Studied", focus.Details(PickFocus));
    }

    [Fact]
    public void WithDescriptionsOnTheDetailsSayTheDescriptionThenTheRequirements()
    {
        describe = true;
        OpenPick();
        Node(Brute);
        messages.Resolved(new SerialResolved(Requirement, 6));
        messages.Resolved(new SerialResolved(Hacker, ArchetypeTreeFocus.MemberFlags));

        Assert.Equal("Brute help, Requires, Hacker", focus.Details(PickFocus));
    }

    [Fact]
    public void ANodeWithNoStudyStateFetchedSaysItsDescription()
    {
        describe = true;
        OpenPick();
        Node(Hacker);

        Assert.Equal("Hacker help", focus.Details(PickFocus));
    }

    [Fact]
    public void ADescriptionUnderAnotherLabelIsNotSaid()
    {
        describe = true;
        CompileHelp("Academy_Text_HELP_CLASS09");
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Studied", focus.Details(PickFocus));
    }

    // An archetype with a name but no description: its help body is its own label.
    [Fact]
    public void AnUnusedDescriptionSlotIsNotSaid()
    {
        describe = true;
        CompileHelp("Academy_Text_HELP_CLASS02", "@Academy_Text_HELP_CLASS02");
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Studied", focus.Details(PickFocus));
    }

    // Another count means another build's file, which isn't kept: the study state alone.
    [Fact]
    public void WithoutTheDescriptionsFileTheDetailsSayTheStudyState()
    {
        describe = true;
        messages.Compiled(new MessageFileCompiled("EN/message/system/Academy_Message_2.msg", 134,
            Entry("Academy_Text_HELP_CLASS01", "Seeker help")));
        OpenPick();
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Studied", focus.Details(PickFocus));
    }

    [Fact]
    public void WithDescriptionsOffANodeWithNoStudyStateHasNoDetails()
    {
        OpenPick();
        Node(Hacker);

        Assert.Null(focus.Details(PickFocus));
    }

    // #1728: the list's step says the archetype itself, by class id (ClassName position from 1).
    [Fact]
    public void TheListGetsEachArchetypesLineByClassId()
    {
        Assert.Equal("Hacker, rank 17", focus.Line(2));
        Assert.Equal("Brute, not studied", focus.Line(4));
        Assert.Null(focus.Line(3));
        Assert.Null(focus.Line(0));
    }

    [Fact]
    public void TheListGetsEachArchetypesNameAndPlace()
    {
        Assert.Equal(new ArchetypeNodeName("Hacker", 1, 3), focus.Name(2));
        Assert.Null(focus.Name(3));
    }

    // By ear 2026-12-07: the cursor's way to the step's archetype crossed another, whose focus line was said.
    [Fact]
    public void AQuietSilencesEveryFocusOnTheWayToItsArchetype()
    {
        OpenPick();
        focus.Quiet(2, others: true);
        Node(Brute);
        Node(Hacker);
        Node(Brute);

        Assert.Equal(["Brute, not studied"], Said().Skip(1));
    }

    // After the step spoke, only its own archetype's late focus is kept quiet; a move by hand to another is said.
    [Fact]
    public void AQuietForItsArchetypeAloneLetsOthersBeSaid()
    {
        OpenPick();
        focus.Quiet(2, others: false);
        Node(Brute);
        Node(Hacker);
        Node(Brute);

        Assert.Equal(["Brute, not studied", "Brute, not studied"], Said().Skip(1));
    }

    // Review of this change: a quiet left when the tree closed muted the next visit's first focus.
    [Fact]
    public void ANewPickEndsAQuietLeftBehind()
    {
        OpenPick();
        focus.Quiet(2, others: true);
        Cursor(RootClass, 0);
        OpenPick();
        Node(Brute);

        Assert.Equal("Brute, not studied", Said().Last());
    }

    [Fact]
    public void AQuietedArchetypesNextFocusIsNotSaidButItsDetailsAreKept()
    {
        OpenPick();
        focus.Quiet(2, others: true);
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Single(Said());
        Assert.Equal("Studied", focus.Details(PickFocus));
    }

    // Unit 2 has the Hacker (class 2) at rank 17 and the Seeker at an unread rank; unit 3's archetypes can't be read.
    private sealed class FakeUnits : IUnitArchetypes
    {
        public int LastUnit => 3;

        public byte[]? Read(int unit)
        {
            if (unit == 3)
            {
                return null;
            }
            var bytes = new byte[ArchetypeRank.Length];
            if (unit == 2)
            {
                Slot(bytes, 0, 1, 0);
                Slot(bytes, 1, 2, 17);
            }
            return bytes;
        }

        private static void Slot(byte[] bytes, int index, int classId, byte rank)
        {
            var slot = bytes.AsSpan(LearnClassCall.SlotsOffset - ArchetypeRank.Offset + (index * LearnClassCall.SlotSize));
            slot[0] = 1;
            BinaryPrimitives.WriteInt32LittleEndian(slot[LearnClassCall.SlotClassOffset..], classId);
            slot[ArchetypeRank.RankOffset] = rank;
        }
    }

    private sealed record FakeShown(int? Character, bool IsShown = true, bool TakesInput = true, int? Focused = null)
        : IArchetypeTreeShown
    {
        public int[] Unnamed { get; init; } = [];

        public bool IsUnnamed(int id) => Unnamed.Contains(id);
    }

    // #2011: the game fetches its "Unknown" message for a secret archetype, not the archetype's name, so a move by hand
    // said nothing and the details key still answered for the archetype before it.
    [Fact]
    public void AnArchetypeTheScreenShowsAsUnknownIsSaidInTheGamesWordAlone()
    {
        OpenPick();
        Node(Hacker);
        shown = new(Character: 2, Focused: 4) { Unnamed = [4] };
        Node(Secret);

        Assert.Equal(["Hacker, rank 17", "Inconnu"], Said().Skip(1));
    }

    // #2011 by ear, 2026-12-15: the jump said "Martial Artist" where the screen showed "Unknown".
    [Fact]
    public void TheListGetsTheGamesUnknownForAnArchetypeTheTreeDoesNotName()
    {
        shown = new(Character: 2) { Unnamed = [4] };

        Assert.Equal("Inconnu", focus.Line(4));
        Assert.Equal("Hacker, rank 17", focus.Line(2));
        Assert.Null(focus.Line(3));
    }

    // The screen keeps the requirements and the MAG, and hides the description.
    [Fact]
    public void AnUnknownArchetypesDetailsKeepItsRequirementsAndLeaveOutItsDescriptionAndAffinities()
    {
        values = true;
        describe = true;
        shown = new(Character: 2, Focused: 4) { Unnamed = [4] };
        OpenPick();
        Node(Secret);
        messages.Resolved(new SerialResolved(Requirement, 7));

        Assert.Equal("Requires, Hacker rank 20, Seeker rank 10, 8000 MAG before discounts", focus.Details(PickFocus));
    }

    // #2016: the panel shows what unlocks it where the description would be.
    [Fact]
    public void AnUnknownArchetypesDetailsStartWithWhatUnlocksIt()
    {
        values = true;
        describe = true;
        shown = new(Character: 2, Focused: 4) { Unnamed = [4] };
        OpenPick();
        Node(Secret);
        messages.Resolved(new SerialResolved(Requirement, 7));
        Assert.True(focus.WantsUnlock);
        focus.Unlock(new("Maria", 5));

        Assert.False(focus.WantsUnlock);
        Assert.Equal("Condition, Maria rank 5, Requires, Hacker rank 20, Seeker rank 10, 8000 MAG before discounts",
            focus.Details(PickFocus));
    }

    // The screen's own name for the follower: one it hides, "???", is no word to speak.
    [Fact]
    public void AFollowerTheScreenHidesIsUnknown()
    {
        OpenPick();
        Node(Secret);
        focus.Unlock(new("???", 5));

        Assert.Equal("Condition, Inconnu rank 5", focus.Details(PickFocus));
    }

    [Fact]
    public void TheNextArchetypeTakesNothingOfTheLastOnesUnlockCondition()
    {
        OpenPick();
        Node(Secret);
        focus.Unlock(new("Maria", 5));
        Node(Secret);
        Assert.True(focus.WantsUnlock);
        Assert.Null(focus.Details(PickFocus));
        focus.Unlock(new("Maria", 5));
        Node(Hacker);

        Assert.False(focus.WantsUnlock);
        Assert.Null(focus.Details(PickFocus));
    }

    // The panel fills no condition for a studied archetype, so it still holds another one's.
    [Fact]
    public void AStudiedArchetypeShownAsUnknownHasNoUnlockCondition()
    {
        OpenPick();
        Node(Secret);
        focus.Unlock(new("Maria", 5));
        messages.Resolved(new SerialResolved(Studied, 7));

        Assert.Equal("Studied", focus.Details(PickFocus));
    }

    // Which archetype it is can't be read: nothing of another one's is said.
    [Fact]
    public void AnUnknownArchetypeNotPlacedSaysOnlyWhatTheTreeFetched()
    {
        values = true;
        describe = true;
        OpenPick();
        Node(Brute);
        Node(Secret);
        messages.Resolved(new SerialResolved(Requirement, 7));

        Assert.Equal("Requires", focus.Details(PickFocus));
    }

    // The requirement's row says "???" with no rank.
    [Fact]
    public void ANeededArchetypeTheTreeDoesNotNameIsUnknownWithoutItsRank()
    {
        values = true;
        shown = new(Character: 2, Focused: 4) { Unnamed = [2] };
        OpenPick();
        Node(Brute);
        messages.Resolved(new SerialResolved(Requirement, 7));

        Assert.StartsWith("Requires, Inconnu, Seeker rank 10, ", focus.Details(PickFocus), StringComparison.Ordinal);
    }

    // With values off the needed archetypes are the tree's own fetches, which come before the requirement line
    // (2026-12-15 log, 870131 ms), "???" for one it doesn't name.
    [Fact]
    public void WithValuesOffANeededArchetypeTheTreeDoesNotNameIsUnknown()
    {
        OpenPick();
        Node(Brute);
        messages.Resolved(new SerialResolved(Hacker, 9));
        messages.Resolved(new SerialResolved(9276, 9));
        messages.Resolved(new SerialResolved(Requirement, 7));

        Assert.Equal("Requires, Hacker, Inconnu", focus.Details(PickFocus));
    }

    // The cursor has moved on to a named archetype whose name isn't fetched yet: nothing of that one's is said.
    [Fact]
    public void AnUnknownArchetypesDetailsTakeNothingFromANamedOneUnderTheCursor()
    {
        values = true;
        OpenPick();
        Node(Secret);
        shown = new(Character: 2, Focused: 4);

        Assert.Null(focus.Details(PickFocus));
    }

    [Fact]
    public void WithoutTheSystemFileAMoveOntoAnUnknownArchetypeIsStillSaid()
    {
        OpenPick();
        Node(Hacker);
        Node(1907);

        Assert.Equal("Inconnu", Said().Last());
    }

    [Fact]
    public void AnUnknownArchetypeTheListStepSaysIsNotSaidAgainByItsFocus()
    {
        OpenPick();
        shown = new(Character: 2, Focused: 4) { Unnamed = [2, 4] };
        focus.Quiet(4, others: false);
        Node(Secret);
        shown = shown with { Focused = 2 };
        Node(Secret);

        Assert.Equal(["Inconnu"], Said().Skip(1));
    }

    // The way to the step's archetype can cross another Unknown one, which doesn't end the quiet.
    [Fact]
    public void AnotherUnknownArchetypeOnTheWayDoesNotEndTheQuiet()
    {
        OpenPick();
        shown = new(Character: 2, Focused: 2) { Unnamed = [2, 4] };
        focus.Quiet(4, others: true);
        Node(Secret);
        shown = shown with { Focused = 4 };
        Node(Secret);

        Assert.Single(Said());
    }

    [Fact]
    public void WithoutTheSystemFileAnUnknownArchetypeIsStillUnknown()
    {
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 21, Entry("Other", "Other")));
        shown = new(Character: 2) { Unnamed = [4] };

        Assert.Equal("Unknown", focus.Line(4));
    }

    // LB and RB switch character on the tree: the same archetype says the new one's rank.
    [Fact]
    public void AnotherCharactersTreeSaysTheirOwnRank()
    {
        OpenPick();
        Node(Hacker);
        shown = new(Character: 1);
        Node(Hacker);

        Assert.Equal(["Hacker, rank 17", "Hacker, not studied"], Said().Skip(1));
    }

    // Never a rank, nor "not studied", that wasn't read.
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    public void WithoutTheCharactersArchetypesTheNameIsSaidAlone(int? character)
    {
        shown = new(character);
        OpenPick();
        Node(Hacker);

        Assert.Equal("Hacker", Said().Last());
    }

    [Fact]
    public void AnArchetypeWhoseRankIsUnreadIsSaidByNameAlone()
    {
        OpenPick();
        Node(FirstClass);

        Assert.Equal("Seeker", Said().Last());
    }

    // #1995: opened from a talk, the tree comes with no screen event, so no focus for the details key.
    [Fact]
    public void ANodeFocusedWhileTheTreeIsShownIsTheDetailsKeysFocus()
    {
        Cursor(RootClass, 0, count: 9);
        Assert.Null(focus.NodeFocus);
        Node(Hacker);
        messages.Resolved(new SerialResolved(Studied, 6));

        Assert.Equal("Hacker, rank 17", Said().Last());
        Assert.Equal("Studied", focus.Details(focus.NodeFocus!));
        Cursor(RootClass, 1, count: 9);
        Assert.Null(focus.NodeFocus);
    }

    [Fact]
    public void ANodeLeftWhenTheTreeClosedIsNoFocus()
    {
        OpenPick();
        Node(Hacker);
        shown = new(Character: null, IsShown: false, TakesInput: false);

        Assert.Null(focus.NodeFocus);
    }

    // A scene shows the tree, taking no input: its archetype isn't said over the scene's lines.
    [Fact]
    public void ANodeInASceneIsNotSaid()
    {
        shown = new(Character: 2, TakesInput: false);
        Node(Hacker);

        Assert.Empty(Said());
        Assert.Null(focus.NodeFocus);
    }
}
