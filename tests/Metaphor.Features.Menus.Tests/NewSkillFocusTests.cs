using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The skill list that opens after a battle when a member learns a skill (#219): its cursor comes with no
/// screen class, so it is named after its tab names; then the member and archetype on opening, each skill by name and
/// position, each tab's name on a switch, and the description on the details key. Hook events in (unclassed cursor
/// inputs of the shared cursor class, fetches by serial, in the order the 2026-12-01 session logged), announcements
/// out; made-up text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class NewSkillFocusTests
{
    private const long SharedCursor = 0x22045e8;
    private const int Settle = 0x1;
    private const int Down = 0x15;
    private const int TabFirst = 1142;
    private const int OpenSerial = TabFirst + 3;
    private const int MemberFirst = 0;
    private const int ClassFirst = 1082;
    private const int SkillFirst = 6749;
    private const int DescriptionFirst = 7835;
    private static readonly string[] SkillTexts = ["Agi", "Dia", "Zio", "Garu", "Bufu"];
    private static readonly string[] DescriptionTexts = ["Fire", "Heal", "Shock", "Wind", "Ice"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    // Each input comes a second after the last, as a player's presses do: a tab gone back to is told again (#557).
    private long now;
    private readonly CursorEvents cursors;
    private readonly NewSkillFocus focus;
    private readonly SkillGetScreens named;
    private bool on = true;
    private bool oneTab = true;
    private string? facts;
    private string? button;
    private string? profile;
    private readonly List<(int Archetype, string? Member)> asked = [];

    public NewSkillFocusTests()
    {
        var serials = new MessageSerials(
        [
            new SerialRange("message/system/System_Message.msg", TabFirst, 4),
            new SerialRange(MessageSerials.CharacterNames, MemberFirst, 2),
            new SerialRange(MessageSerials.ClassNames, ClassFirst, 1),
            new SerialRange(MessageSerials.SkillNames, SkillFirst, 5),
            new SerialRange(MessageSerials.SkillDescriptions, DescriptionFirst, 5),
        ]);
        cursors = new CursorEvents(() => now);
        var screens = new MenuScreens(KnownScreens.All);
        focus = new NewSkillFocus(serials, announcer, new TextCleaner(TextCleanerRules.None))
        {
            ProtagonistName = () => "Hero",
            SkillsButton = () => button,
            Profile = _ => profile,
            Facts = (archetype, member) =>
            {
                asked.Add((archetype, member));
                return facts;
            },
        };
        named = new SkillGetScreens(serials, focus, screens) { On = () => on, OneTab = () => oneTab };
        cursors.Observe(named);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(named);
        messages.ObserveSerials(focus);
        Compile("EN/message/system/System_Message.msg",
            ("MainMenu_Skill_06", "Archetype"), ("MainMenu_Skill_07", "Synthesis"), ("MainMenu_Skill_08", "Inherited"),
            ("System_Class_Detail", "Study"));
        Compile("EN/message/CharaName.msg", ("CharaName_PC01", "Will"), ("CharaName_PC06", "Eupha"));
        Compile("EN/message/ClassName.msg", ("ClassName_01_02", "Magic Seeker"));
        Compile("EN/message/system/Skill_Message_1.msg", [.. SkillTexts.Select((text, at) => ($"SkillName_{at}", text))]);
        Compile("EN/message/system/Skill_Message_2.msg",
            [.. DescriptionTexts.Select((text, at) => ($"SkillText_{at}", text))]);
    }

    // The opening as the sessions logged it: System_Class_Detail, then what a tab switch may fetch too.
    private void Opened(params int[] skills)
    {
        Resolve(OpenSerial, 8);
        Switched(skills);
    }

    // The tab names (Archetype, Inherited, Synthesis), each row's description then its name, then the member and the
    // archetype: an opening's fetches after System_Class_Detail, and some tab switches' (2026-12-07).
    private void Switched(params int[] skills)
    {
        Tabs();
        Rows(skills);
        Resolve(MemberFirst + 1, 9);
        Resolve(ClassFirst, 9);
    }

    private void Tabs()
    {
        Resolve(TabFirst, 6);
        Resolve(TabFirst + 2, 6);
        Resolve(TabFirst + 1, 6);
    }

    private void Rows(params int[] skills)
    {
        foreach (var skill in skills)
        {
            Resolve(DescriptionFirst + skill, 7);
            Resolve(SkillFirst + skill, 9);
        }
    }

    [Fact]
    public void TheOpeningSaysTheMemberArchetypeTabAndFocusedSkill()
    {
        Opened(0, 1, 2);
        Cursor(2, count: 3);

        Assert.Equal(["Magic Seeker, Eupha, Archetype, Zio, 3 of 3"], Said());
    }

    [Fact]
    public void AMoveSaysTheSkillAndPosition()
    {
        Opened(0, 1, 2);
        Cursor(2, count: 3);
        Cursor(1, count: 3, command: Down);
        Cursor(1, count: 3);

        Assert.Equal("Dia, 2 of 3", Said().Last());
    }

    [Fact]
    public void EachTabSaysItsNameAndAGoingBackFetchesNothing()
    {
        Opened(0, 1, 2);
        Cursor(0, count: 3);
        Switched(3);
        Cursor(0, count: 1, manager: 0xb0);
        Rows(4);
        Cursor(0, count: 1, manager: 0xc0);
        Cursor(0, count: 1, manager: 0xb0);
        Cursor(0, count: 3);

        Assert.Equal(
            ["Magic Seeker, Eupha, Archetype, Agi, 1 of 3", "Inherited, Garu, 1 of 1", "Synthesis, Bufu, 1 of 1",
                "Inherited, Garu, 1 of 1", "Archetype, Agi, 1 of 3"],
            Said());
    }

    // By ear 2026-12-07: a fresh opening, after a view that saw one tab, said "Inherited" for the first tab.
    [Fact]
    public void AFreshOpeningIsOnTheFirstTabWhateverTheLastViewSaw()
    {
        Opened(0, 1, 2);
        Cursor(0, count: 3);
        Opened(0, 1, 2);
        Cursor(0, count: 3, manager: 0xb0);

        Assert.Equal("Magic Seeker, Eupha, Archetype, Agi, 1 of 3", Said().Last());
    }

    // By ear 2026-12-07: switches that fetched the tab names again named Inherited "Synthesis" and Synthesis
    // "Archetype".
    [Fact]
    public void SwitchesThatFetchTheTabNamesAgainNameEachTabInTheGamesOrder()
    {
        Opened(0);
        Cursor(0, count: 1, manager: 0x90);
        Opened(0, 1, 2);
        Cursor(0, count: 3);
        Switched(3);
        Cursor(0, count: 1, manager: 0xb0);
        Rows(4);
        Cursor(0, count: 1, manager: 0xc0);
        Switched();
        Cursor(0, count: 3);

        Assert.Equal(
            ["Magic Seeker, Eupha, Archetype, Agi, 1 of 3", "Inherited, Garu, 1 of 1", "Synthesis, Bufu, 1 of 1",
                "Archetype, Agi, 1 of 3"],
            Said().Skip(1));
    }

    // The protagonist's view fetches no member name (2026-12-07): the typed name is said in its place.
    [Fact]
    public void TheProtagonistsViewSaysTheTypedName()
    {
        Resolve(OpenSerial, 8);
        Tabs();
        Rows(0);
        Resolve(ClassFirst, 9);
        Cursor(0, count: 1);

        Assert.Equal(["Magic Seeker, Hero, Archetype, Agi, 1 of 1"], Said());
    }

    [Fact]
    public void TheDetailsKeyReadsTheDescriptionFetchedJustBeforeTheSkillsName()
    {
        Opened(0, 1, 2);
        Cursor(1, count: 3);

        Assert.Equal("Heal", focus.Details(Focus(1, 3)));
        Assert.Equal("Shock", focus.Details(Focus(2, 3)));
    }

    // #2027: the first press says what it did, the second the paragraph on how the archetype plays, and so on.
    [Fact]
    public void TheDetailsKeyAlternatesTheSkillAndTheArchetypesParagraph()
    {
        profile = "Strong against fire.";
        Opened(0, 1, 2);
        Cursor(1, count: 3);

        Assert.Equal("Heal", focus.Details(Focus(1, 3)));
        Assert.Equal("Strong against fire.", focus.Details(Focus(1, 3)));
        Assert.Equal("Heal", focus.Details(Focus(1, 3)));
    }

    [Fact]
    public void MovingToAnotherSkillStartsTheAlternationAgain()
    {
        profile = "Strong against fire.";
        Opened(0, 1, 2);
        Cursor(1, count: 3);
        focus.Details(Focus(1, 3));
        Cursor(2, count: 3);

        Assert.Equal("Shock", focus.Details(Focus(2, 3)));
    }

    [Fact]
    public void AnArchetypeWithNoParagraphKeepsTheKeyAsItWas()
    {
        Opened(0, 1, 2);
        Cursor(1, count: 3);

        Assert.Equal("Heal", focus.Details(Focus(1, 3)));
        Assert.Equal("Heal", focus.Details(Focus(1, 3)));
    }

    [Fact]
    public void TheViewCountsAsShownForTheDetailsKeyOnlyWhileItsCursorIsCalled()
    {
        Opened(0, 1);
        Cursor(0, count: 2);

        Assert.True(named.CalledRecently(cursors, SkillGetScreens.ScreenClass));
        now += 1000;
        Assert.False(named.CalledRecently(cursors, SkillGetScreens.ScreenClass));
    }

    [Fact]
    public void WithTheSettingOffTheViewStaysUnnamedAndShownToNothing()
    {
        on = false;
        Opened(0, 1);
        Cursor(0, count: 2);

        Assert.Empty(Said());
        Assert.False(named.CalledRecently(cursors, SkillGetScreens.ScreenClass));
    }

    [Fact]
    public void AfterTheViewClosesANewListsFetchedSkillsDontNameIt()
    {
        Opened(0, 1);
        Cursor(0, count: 2);
        cursors.Handled(new CursorInput(0xd0, ClassRva: 0x100, Settle, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            "RootMenuChoice@ope@ui@app", 3));
        Rows(2);
        Cursor(0, count: 1, manager: 0xf0);

        Assert.Single(Said());
    }

    [Fact]
    public void AnUnclassedCursorWithoutTheTabNamesIsNotNamed()
    {
        Rows(0, 1);
        Cursor(0, count: 2);

        Assert.Empty(Said());
    }

    [Fact]
    public void AnotherScreensInputEndsTheView()
    {
        Opened(0, 1);
        Cursor(0, count: 2);
        cursors.Handled(new CursorInput(0xd0, ClassRva: 0x100, Settle, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            "RootMenuChoice@ope@ui@app", 3));
        Cursor(1, count: 2);

        Assert.Equal(["Magic Seeker, Eupha, Archetype, Agi, 1 of 2"], Said());
    }

    [Fact]
    public void AnotherMembersViewStartsAfresh()
    {
        Opened(0, 1);
        Cursor(0, count: 2);
        Tabs();
        Rows(2);
        Resolve(MemberFirst, 9);
        Resolve(ClassFirst, 9);
        Cursor(0, count: 1, manager: 0xe0);

        Assert.Equal("Magic Seeker, Will, Archetype, Zio, 1 of 1", Said().Last());
    }

    // The Archetype Tree's details in chapter 1 (2026-12-15): one tab, so no tab names; the label, each skill's
    // description and name, the member (none for the protagonist) and the archetype, then the unclassed cursor.
    private void OpenedWithOneTab(bool protagonist, params int[] skills)
    {
        Resolve(OpenSerial, 8);
        Rows(skills);
        if (!protagonist)
        {
            Resolve(MemberFirst + 1, 9);
        }
        Resolve(ClassFirst, 9);
    }

    [Fact]
    public void AViewWithOneTabSaysWhatItIsThenEachSkill()
    {
        OpenedWithOneTab(protagonist: false, 0, 1, 2, 3, 4);
        Cursor(0, count: 5);
        Cursor(1, count: 5, command: Down);
        Cursor(1, count: 5);

        Assert.Equal(["Archetype details, Magic Seeker, Eupha, Agi, 1 of 5", "Dia, 2 of 5"], Said());
    }

    [Fact]
    public void TheProtagonistsViewWithOneTabSaysHisName()
    {
        OpenedWithOneTab(protagonist: true, 0);
        Cursor(0, count: 1);

        Assert.Equal(["Archetype details, Magic Seeker, Hero, Agi, 1 of 1"], Said());
    }

    [Fact]
    public void AViewWithOneTabGivesTheSkillsDescription()
    {
        OpenedWithOneTab(protagonist: false, 0, 1);
        Cursor(1, count: 2);

        Assert.Equal("Heal", focus.Details(Focus(1, 2)));
    }

    [Fact]
    public void AViewWithOneTabAfterOneWithTabsSaysNoneOfItsTabs()
    {
        Opened(0, 1, 2);
        Cursor(0, count: 3);
        OpenedWithOneTab(protagonist: false, 3);
        Cursor(0, count: 1, manager: 0xe0);

        Assert.Equal("Archetype details, Magic Seeker, Eupha, Garu, 1 of 1", Said().Last());
    }

    [Fact]
    public void WithOneTabViewsOffItSaysNothing()
    {
        oneTab = false;
        OpenedWithOneTab(protagonist: false, 0, 1);
        Cursor(0, count: 2);

        Assert.Empty(Said());
    }

    // The label is also fetched where no list of skills is, and another unclassed list of the same size may follow.
    [Fact]
    public void TheLabelWithoutASkillNamesNoScreen()
    {
        Resolve(OpenSerial, 8);
        Cursor(0, count: 5);

        Assert.DoesNotContain(Said(), said => said.Contains(NewSkillFocus.OneTabName, StringComparison.Ordinal));
    }

    [Fact]
    public void TheLabelAndASkillCountOnlyForTheNextInput()
    {
        OpenedWithOneTab(protagonist: false, 0);
        now += 1000;
        cursors.Handled(new CursorInput(0xd0, SharedCursor, Settle, Result: 1, Top: 0, Row: 0, Flags: 0x66,
            ScreenClass: "Other@ope@ui@app", Count: 2));
        Cursor(0, count: 5);

        Assert.DoesNotContain(Said(), said => said.Contains(NewSkillFocus.OneTabName, StringComparison.Ordinal));
    }

    [Fact]
    public void WhatIsKnownOfTheArchetypeFollowsTheOpeningOnceAndWaitsItsTurn()
    {
        facts = "Rank 2, weak to Fire";
        OpenedWithOneTab(protagonist: false, 0, 1);
        Cursor(0, count: 2);
        Cursor(1, count: 2, command: Down);
        Cursor(1, count: 2);

        Assert.Equal(["Archetype details, Magic Seeker, Eupha, Agi, 1 of 2", facts, "Dia, 2 of 2"], Said());
        Assert.Equal([true, false, true], announcer.Said.Select(said => said.Interrupt));
        Assert.Equal([(ClassFirst, "Eupha")], asked);
    }

    // The Akademeia's study page (#1997, 2026-12-15): the same fetches, its cursor held from the first input.
    [Fact]
    public void AStudyPageNamesEverySkillAsItOpens()
    {
        facts = "Rank 2, weak to Fire";
        OpenedWithOneTab(protagonist: false, 0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorHeld);

        Assert.Equal(["Archetype details, Magic Seeker, Eupha, Agi, Dia, Zio", facts], Said());
    }

    [Fact]
    public void AStudyPagesSkillsButtonSaysTheFocusedSkillThenEachMove()
    {
        OpenedWithOneTab(protagonist: false, 0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorHeld);
        Cursor(0, count: 3, mode: ScreenModes.CursorFree);
        Cursor(1, count: 3, command: Down, mode: ScreenModes.CursorFree);
        Cursor(1, count: 3, mode: ScreenModes.CursorFree);

        Assert.Equal(["Agi, 1 of 3", "Dia, 2 of 3"], Said().Skip(1));
    }

    [Fact]
    public void BackFromAStudyPagesSkillsToThePageSaysNothingAndTheButtonSpeaksAgain()
    {
        OpenedWithOneTab(protagonist: false, 0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorHeld);
        Cursor(0, count: 3, mode: ScreenModes.CursorFree);
        Cursor(1, count: 3, mode: ScreenModes.CursorFree);
        Cursor(1, count: 3, mode: ScreenModes.CursorHeld);
        Assert.Equal(["Back to the study choice."], Said().Skip(3));
        Cursor(0, count: 3, mode: ScreenModes.CursorFree);

        Assert.Equal("Agi, 1 of 3", Said().Last());
        Assert.Equal(5, Said().Count());
    }

    [Fact]
    public void AStudyPageNamesTheSkillsButtonAfterTheSkillsAndBeforeTheFacts()
    {
        facts = "Rank 2";
        button = "X";
        OpenedWithOneTab(protagonist: false, 0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorHeld);

        Assert.Equal(["Archetype details, Magic Seeker, Eupha, Agi, Dia, Zio", "X goes through the skills.", facts],
            Said());
        Assert.Equal([true, false, false], announcer.Said.Select(said => said.Interrupt));
    }

    [Fact]
    public void AStudyPageWithNoReadableButtonLeavesTheHintOut()
    {
        OpenedWithOneTab(protagonist: false, 0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorHeld);

        Assert.Equal(["Archetype details, Magic Seeker, Eupha, Agi, Dia, Zio"], Said());
    }

    [Fact]
    public void AViewThatOpenedFreeNeverNamesTheSkillsButton()
    {
        button = "Y";
        Opened(0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorFree);

        Assert.DoesNotContain(Said(), said => said.Contains("goes through", StringComparison.Ordinal));
    }

    [Fact]
    public void AnUnreadModeAfterTheOpeningDoesNotSayTheCursorIsHeldAgain()
    {
        OpenedWithOneTab(protagonist: false, 0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorHeld);
        Cursor(0, count: 3, mode: null);
        Cursor(0, count: 3, mode: ScreenModes.CursorHeld);

        Assert.DoesNotContain(NewSkillFocus.CursorHeldAgain, Said());
    }

    [Fact]
    public void ClosingTheStudyPageSaysNothingExtra()
    {
        button = "Y";
        OpenedWithOneTab(protagonist: false, 0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorHeld);
        var before = Said().Count();
        focus.Observe(new ScreenEvent(
            ScreenChange.Left, NewSkillFocus.Screen, SkillGetScreens.ScreenClass, 0, 3, Mode: ScreenModes.CursorHeld));

        Assert.Equal(before, Said().Count());
    }

    // The other details views hold their cursor only while a page of their own covers the skills.
    [Fact]
    public void AViewThatOpenedFreeSaysNothingAsItsCursorIsHeldAndFreed()
    {
        Opened(0, 1, 2);
        Cursor(0, count: 3, mode: ScreenModes.CursorFree);
        Cursor(1, count: 3, mode: ScreenModes.CursorFree);
        Cursor(1, count: 3, mode: ScreenModes.CursorHeld);
        Assert.Equal("Heal", focus.Details(Focus(1, 3) with { Mode = ScreenModes.CursorHeld }));
        Cursor(1, count: 3, mode: ScreenModes.CursorFree);

        Assert.Equal(["Magic Seeker, Eupha, Archetype, Agi, 1 of 3", "Dia, 2 of 3"], Said());
    }

    // As after the study question is answered No: the same input told again (#557).
    [Fact]
    public void AStudyPageShownAgainNamesEverySkillAgain()
    {
        OpenedWithOneTab(protagonist: false, 0, 1);
        Cursor(0, count: 2, mode: ScreenModes.CursorHeld);
        Cursor(0, count: 2, mode: ScreenModes.CursorHeld);

        Assert.Equal("Agi, Dia", Said().Last());
        Assert.Equal(2, Said().Count());
    }

    [Fact]
    public void AHeldCursorThatMovesAnywayIsStillSpoken()
    {
        OpenedWithOneTab(protagonist: false, 0, 1);
        Cursor(0, count: 2, mode: ScreenModes.CursorHeld);
        Cursor(1, count: 2, mode: ScreenModes.CursorHeld);

        Assert.Equal("Dia, 2 of 2", Said().Last());
    }

    [Fact]
    public void AStudyPagesDetailsKeyReadsEverySkillsDescriptionUntilItsSkillsAreEntered()
    {
        OpenedWithOneTab(protagonist: false, 0, 1);
        Cursor(0, count: 2, mode: ScreenModes.CursorHeld);

        Assert.Equal("Agi: Fire Dia: Heal", focus.Details(Focus(0, 2) with { Mode = ScreenModes.CursorHeld }));
        Assert.Equal("Fire", focus.Details(Focus(0, 2) with { Mode = ScreenModes.CursorFree }));
    }

    private static ScreenEvent Focus(int index, int count) =>
        new(ScreenChange.FocusMoved, NewSkillFocus.Screen, SkillGetScreens.ScreenClass, index, count);

    private void Compile(string path, params (string Label, string Text)[] messagesInFile) =>
        messages.Compiled(new MessageFileCompiled(path, 21, string.Join("\n\n", messagesInFile.Select(message =>
            $"//--------\n@{message.Label}\n{{\n{message.Text}\n<WAIT>\n}}"))));

    private void Resolve(int serial, int flags) => messages.Resolved(new SerialResolved(serial, flags));

    private void Cursor(int index, int? count, long manager = 0xa0, int command = Settle, int? mode = null)
    {
        now += 1000;
        cursors.Handled(new CursorInput(manager, SharedCursor, command, Result: 1, Top: index, Row: 0, Flags: 0x66,
            ScreenClass: null, count, mode));
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);
}
