using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The camp Skill screen (#215): its name on entry, each character by name and position, each skill by the name
/// the list fetched and its position, and the Archetype or Synthesis tab when it changes. Hook events in (cursor input
/// with screen class, fetches by serial), announcements out; made-up file text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class SkillFocusTests
{
    private const string CharactersClass = "SkillCharaSelChoice@ope@ui@app";
    private const string SkillsClass = "SkillSelectChoice@ope@ui@app";
    private const string TargetClass = "SkillTargetCharaSelChoice@ope@ui@app";
    private const int Settle = 0x1;
    private const int SkillFirst = 6749;
    private static readonly string[] MemberTexts = ["Strohl", "Hulkenberg", "Heismay"];
    private static readonly string[] SkillTexts = ["Agi", "Dia", "Zio", "Garu"];

    private const int DescriptionFirst = 7835;
    private static readonly string[] DescriptionTexts = ["Light fire damage", "Heals a little", "Light shock damage", "Wind"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors = new();
    private readonly FocusedRowMemory memory = new();
    private readonly SkillFocus focus;
    // Whether a focus says "of total", by whether it is a first focus (#664); always, unless a test says otherwise.
    private Func<bool, bool> positions = _ => true;
    private bool on = true;
    // A skill's cost by its name's serial (#1104); none unless a test says otherwise.
    private Func<int, string?> costs = _ => null;
    // A Synthesis's partner needs by its name's serial (#1104); none unless a test says otherwise.
    private Func<int, string?> needs = _ => null;
    // Why a skill is refused (#159), by its name's serial and the member's unit; none unless a test says otherwise.
    private Func<int, int?, string?> refusal = (_, _) => null;

    public SkillFocusTests()
    {
        var serials = new MessageSerials(
            [new SerialRange(MessageSerials.CharacterNames, 0, 3), new SerialRange(MessageSerials.SkillNames, SkillFirst, 4),
                new SerialRange(MessageSerials.SkillDescriptions, DescriptionFirst, 4)]);
        var screens = new MenuScreens(KnownScreens.All, first => positions(first));
        screens.MenusRead(open: true);
        focus = new SkillFocus(serials, memory.Tap(announcer), new TextCleaner(TextCleanerRules.None))
        {
            ProtagonistName = () => "Will",
            SayPositions = first => positions(first),
            On = () => on,
            CostOf = serial => costs(serial),
            NeedsOf = serial => needs(serial),
            RefusalOf = (serial, unit) => refusal(serial, unit),
            UnitOf = (row, name) => row == 0 ? 1 : name == "Strohl" ? 2 : null,
        };
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        Compile("EN/message/CharaName.msg", "CharaName", MemberTexts);
        Compile("EN/message/system/Skill_Message_1.msg", "SkillName", SkillTexts);
        Compile("EN/message/system/Skill_Message_2.msg", "SkillText", DescriptionTexts);
    }

    // The skill list fetches each row's name (flags 9) then its description (flags 7), row by row
    // (docs/raw-sources/camp-skill-list-message-log-2026-11-29.md); the descriptions here sit in a different order.
    private void FetchedWithDescriptions(params (int Name, int Description)[] rows)
    {
        foreach (var (name, description) in rows)
        {
            messages.Resolved(new SerialResolved(name, 9));
            messages.Resolved(new SerialResolved(description, 7));
        }
    }

    private static ScreenEvent SkillsFocus(int index, int count) =>
        new(ScreenChange.FocusMoved, SkillFocus.Skills, SkillsClass, index, count);

    [Fact]
    public void TheDetailsKeyReadsTheDescriptionFetchedAfterTheFocusedSkillsName()
    {
        FetchedWithDescriptions((SkillFirst, DescriptionFirst + 2), (SkillFirst + 1, DescriptionFirst));
        Cursor(SkillsClass, 0, count: 2, manager: 0xb0);
        Cursor(SkillsClass, 1, count: 2, manager: 0xb0);

        Assert.Equal("Light shock damage", focus.Details(SkillsFocus(0, 2)));
        Assert.Equal("Light fire damage", focus.Details(SkillsFocus(1, 2)));
    }

    [Fact]
    public void TheDetailsKeyHasNothingForASkillWithNoFetchedDescriptionOrAnotherScreen()
    {
        Fetched(SkillFirst);
        FetchedWithDescriptions((SkillFirst + 1, DescriptionFirst + 1));
        Cursor(SkillsClass, 0, count: 2, manager: 0xb0);

        Assert.Null(focus.Details(SkillsFocus(0, 2)));
        Assert.Null(focus.Details(new ScreenEvent(ScreenChange.FocusMoved, SkillFocus.Characters, CharactersClass, 1, 2)));
    }

    [Fact]
    public void TheDetailsKeySaysASynthesissPartnerNeedsAfterItsDescription()
    {
        needs = serial => serial == SkillFirst + 1 ? "Needs a partner from Knight" : null;
        FetchedWithDescriptions((SkillFirst, DescriptionFirst), (SkillFirst + 1, DescriptionFirst + 1));
        Cursor(SkillsClass, 0, count: 2, manager: 0xb0);
        Cursor(SkillsClass, 1, count: 2, manager: 0xb0);

        Assert.Equal("Light fire damage", focus.Details(SkillsFocus(0, 2)));
        Assert.Equal("Heals a little. Needs a partner from Knight", focus.Details(SkillsFocus(1, 2)));
    }

    [Fact]
    public void ASynthesisWithNoFetchedDescriptionStillSaysItsNeeds()
    {
        needs = _ => "Needs a partner from Mage";
        Fetched(SkillFirst);
        Cursor(SkillsClass, 0, count: 1, manager: 0xb0);

        Assert.Equal("Needs a partner from Mage", focus.Details(SkillsFocus(0, 1)));
    }

    [Fact]
    public void TheDetailsKeyHasNothingWhileTheSkillScreenIsOff()
    {
        FetchedWithDescriptions((SkillFirst, DescriptionFirst));
        Cursor(SkillsClass, 0, count: 1, manager: 0xb0);
        on = false;

        Assert.Null(focus.Details(SkillsFocus(0, 1)));
    }

    private void Compile(string path, string label, string[] texts) =>
        messages.Compiled(new MessageFileCompiled(path, 21, string.Join("\n\n", texts.Select((text, at) =>
            $"//--------\n@{label}_{at:000}\n{{\n{text}\n<WAIT>\n}}"))));

    private void Fetched(params int[] serials)
    {
        foreach (var serial in serials)
        {
            messages.Resolved(new SerialResolved(serial, 9));
        }
    }

    private void Cursor(string screenClass, int index, int? count, long manager = 0xa0) =>
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, count));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // #1761: the repeat binding says the focused skill again through the row memory the module taps the skill speech with.
    [Fact]
    public void RepeatSaysTheFocusedSkillAndNothingOnceTheScreenIsLeft()
    {
        Fetched(SkillFirst + 1);
        Cursor(SkillsClass, 0, count: 4);

        Assert.Equal(announcer.Said[^1].Text, memory.Said);
        Assert.Contains("Dia", memory.Said);

        memory.Observe(new ScreenEvent(ScreenChange.Left, SkillFocus.Skills, SkillsClass, 0));
        Assert.Null(memory.Said);
    }

    [Fact]
    public void EnteringTheCharactersSaysSkillTheProtagonistAndThePosition()
    {
        Fetched(0, 1);
        Cursor(CharactersClass, 0, count: 3);
        Cursor(CharactersClass, 1, count: 3);
        Cursor(CharactersClass, 2, count: 3);

        Assert.Equal(["Skill, Will, 1 of 3", "Strohl, 2 of 3", "Hulkenberg, 3 of 3"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void ACharacterWithNoFetchedNameIsSaidByPosition()
    {
        Fetched(0);
        Cursor(CharactersClass, 2, count: 3);

        Assert.Equal(["Skill, 3 of 3"], Said());
    }

    [Fact]
    public void EachSkillIsSaidByTheNameFetchedForItsRow()
    {
        Cursor(CharactersClass, 0, count: 3);
        Fetched(SkillFirst, SkillFirst + 1, SkillFirst + 2);
        Cursor(SkillsClass, 0, count: 3, manager: 0xb0);
        Cursor(SkillsClass, 2, count: 3, manager: 0xb0);

        Assert.Equal(["Skill, Will, 1 of 3", "Agi, 1 of 3", "Zio, 3 of 3"], Said());
    }

    [Fact]
    public void ASkillWithACostSaysItAfterTheNameAndBeforeThePosition()
    {
        costs = serial => serial == SkillFirst + 1 ? "3 MP" : null;
        Fetched(SkillFirst, SkillFirst + 1);
        Cursor(SkillsClass, 0, count: 2, manager: 0xb0);
        Cursor(SkillsClass, 1, count: 2, manager: 0xb0);

        Assert.Equal(["Agi, 1 of 2", "Dia, 3 MP, 2 of 2"], Said().TakeLast(2));
    }

    // #159: a skill the game won't let be used outside battle says so after its cost.
    [Fact]
    public void ABattleOnlySkillSaysSoAfterItsCost()
    {
        costs = _ => "3 MP";
        refusal = (serial, _) => serial == SkillFirst ? "battle only" : null;
        Fetched(SkillFirst, SkillFirst + 1);
        Cursor(SkillsClass, 0, count: 2, manager: 0xb0);
        Cursor(SkillsClass, 1, count: 2, manager: 0xb0);

        Assert.Equal(["Agi, 3 MP, battle only, 1 of 2", "Dia, 3 MP, 2 of 2"], Said().TakeLast(2));
    }

    // #159: the refusal is asked for the member last focused on the character list, so a unit-only reason such as
    // "not enough MP" is the member's own.
    [Fact]
    public void ARefusalIsAskedForTheMemberLastFocusedOnTheCharacterList()
    {
        refusal = (_, unit) => unit == 2 ? "not enough MP" : null;
        Fetched(0, 1);
        Cursor(CharactersClass, 0, count: 2);
        Cursor(CharactersClass, 1, count: 2);
        Fetched(SkillFirst);
        Cursor(SkillsClass, 0, count: 1, manager: 0xb0);

        Assert.Equal("Agi, not enough MP, 1 of 1", Said().Last());
    }

    [Fact]
    public void ACostLeavesOutThePositionWhenPositionsAreOff()
    {
        costs = _ => "3 MP";
        positions = _ => false;
        Fetched(SkillFirst);
        Cursor(SkillsClass, 0, count: 1, manager: 0xb0);

        Assert.Equal("Agi, 3 MP", Said().Last());
    }

    [Fact]
    public void ATabSwitchOnTheSameRowSaysTheTabAndTheRow()
    {
        Fetched(SkillFirst, SkillFirst + 1);
        Cursor(SkillsClass, 0, count: 2, manager: 0xb0);
        Fetched(SkillFirst + 3);
        Cursor(SkillsClass, 0, count: 1, manager: 0xc0);
        Fetched(SkillFirst, SkillFirst + 1);
        Cursor(SkillsClass, 0, count: 2, manager: 0xd0);

        Assert.Equal(["Agi, 1 of 2", "Synthesis, Garu, 1 of 1", "Archetype, Agi, 1 of 2"], Said());
    }

    // #1082: under speech.positions = firstFocus, a tab switch shows the tab's list afresh and says its position, on
    // the same row or another; a move after it doesn't.
    [Fact]
    public void WithFirstFocusOpeningTheListAndEachTabSwitchSayThePosition()
    {
        positions = first => first;
        Fetched(SkillFirst, SkillFirst + 1, SkillFirst + 2);
        Cursor(SkillsClass, 0, count: 3, manager: 0xb0);
        Cursor(SkillsClass, 2, count: 3, manager: 0xb0);
        Fetched(SkillFirst + 3);
        Cursor(SkillsClass, 0, count: 1, manager: 0xb0);
        Fetched(SkillFirst, SkillFirst + 1);
        Cursor(SkillsClass, 0, count: 2, manager: 0xd0);

        Assert.Equal(["Agi, 1 of 3", "Zio", "Synthesis, Garu, 1 of 1", "Archetype, Agi, 1 of 2"], Said());
    }

    [Fact]
    public void ATabSwitchThatMovesTheFocusSaysTheTabBeforeTheRow()
    {
        Fetched(SkillFirst, SkillFirst + 1, SkillFirst + 2);
        Cursor(SkillsClass, 2, count: 3, manager: 0xb0);
        Fetched(SkillFirst + 3);
        Cursor(SkillsClass, 0, count: 1, manager: 0xb0);

        Assert.Equal(["Zio, 3 of 3", "Synthesis, Garu, 1 of 1"], Said());
    }

    [Fact]
    public void ReturningToTheSkillListFromTheCharactersStartsOnTheArchetypeTab()
    {
        Fetched(SkillFirst);
        Cursor(SkillsClass, 0, count: 1, manager: 0xb0);
        Fetched(SkillFirst + 3);
        Cursor(SkillsClass, 0, count: 2, manager: 0xc0);
        Cursor(CharactersClass, 0, count: 3);
        Fetched(SkillFirst);
        Cursor(SkillsClass, 0, count: 1, manager: 0xe0);
        Fetched(SkillFirst + 3);
        Cursor(SkillsClass, 0, count: 2, manager: 0xf0);

        Assert.Equal(
            ["Agi, 1 of 1", "Synthesis, Garu, 1 of 2", "Skill, Will, 1 of 3", "Agi, 1 of 1", "Synthesis, Garu, 1 of 2"],
            Said());
    }

    [Fact]
    public void TheTargetListSaysEachMemberWithoutAHeading()
    {
        Fetched(2);
        Cursor(TargetClass, 0, count: 2);
        Cursor(TargetClass, 1, count: 2);

        Assert.Equal(["Will, 1 of 2", "Heismay, 2 of 2"], Said());
    }
}
