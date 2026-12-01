using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Battle's Analyse screen (#255). Replays the fetch and cursor order of the by-ear session of 2026-11-24
/// (game build 548ddc95, Steam build 18330018), its times in ms: per enemy shown, its name (flags 9), each skill's name (9)
/// and description (7), then its spoils (8); entering, the fetch comes just before the cursor, and on switching enemy
/// just after it. Made-up file text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class BattleAnalyzeFocusTests
{
    private const string AnalyzeClass = "BTL_AnalyzeChoice@ope@ui@app";
    private const string SkillClass = "BTL_SkillSelect@ope@ui@app";
    private const int EnemyFirst = 100;
    private const int SkillFirst = 700;
    private const int DescriptionFirst = 900;
    private const int ItemFirst = 500;
    private static readonly string[] Enemies = ["Spear Scourge", "Bow Scourge"];
    private static readonly string[] Skills =
        ["Charge", "Numbing Strike", "Hellbound", "Icy Impact", "Smashing Salvo", "Myriad Shots", "Kandeon"];
    private static readonly string[] Items = ["Justice Mask", "Miracle Medicine", "Tower Mask", "Frost Bow"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private readonly MenuScreens screens = new(KnownScreens.All);
    private readonly BattleAnalyzeFocus focus;
    // The battle project's line for each enemy name serial (#255); none unless set.
    private readonly Dictionary<int, string> enemyLines = [];
    private bool on = true;
    private long now = 3_600_000;

    public BattleAnalyzeFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([
            new SerialRange(MessageSerials.EnemyNames, EnemyFirst, Enemies.Length),
            new SerialRange(MessageSerials.ItemNames, ItemFirst, Items.Length),
            new SerialRange(MessageSerials.SkillNames, SkillFirst, Skills.Length),
            new SerialRange(MessageSerials.SkillDescriptions, DescriptionFirst, Skills.Length),
        ]);
        messages.ObserveFiles(serials);
        screens.MenusRead(open: false);
        cursors.Observe(screens);
        focus = new BattleAnalyzeFocus(serials, announcer, new TextCleaner(TextCleanerRules.None), () => now, () => on)
        {
            EnemyOf = serial => enemyLines.TryGetValue(serial, out var line) ? line : null,
        };
        screens.Observe(focus);
        messages.ObserveSerials(focus);
        messages.Compiled(new MessageFileCompiled("EN/message/EnemyName.msg", 19, Source("EnemyName", Enemies)));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Item_Message_1.msg", 21, Source("Item", Items)));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Skill_Message_1.msg", 20, Source("Skill", Skills)));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Skill_Message_2.msg", 22,
            // Ending in a full stop, as the game's descriptions do: the details line adds none after it (#255).
            Source("SkillHelp", [.. Skills.Select(name => $"{name} help.")])));
    }

    private static string Source(string prefix, params string[] texts) => string.Join("\n\n",
        texts.Select((text, at) => $"//--------\n@{prefix}_{at:000}\n{{\n{text}\n<WAIT>\n}}"));

    private void Cursor(long at, string screenClass, int index, int count, long manager = 0xab0)
    {
        now = at;
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0,
            Flags: 0x46, screenClass, count));
    }

    private void Resolved(int serial, int flags) => messages.Resolved(new SerialResolved(serial, flags));

    // One enemy's page as the game fetches it: name, then each skill's name and description, then its spoils.
    private void Page(long at, int enemy, int firstSkill, int skills, params int[] spoils)
    {
        now = at;
        Resolved(EnemyFirst + enemy, BattleAnalyzeFocus.NameFlags);
        for (var skill = firstSkill; skill < firstSkill + skills; skill++)
        {
            Resolved(SkillFirst + skill, BattleAnalyzeFocus.NameFlags);
            Resolved(DescriptionFirst + skill, BattleAnalyzeFocus.DescriptionFlags);
        }
        foreach (var item in spoils)
        {
            Resolved(ItemFirst + item, BattleAnalyzeFocus.SpoilsFlags);
        }
    }

    private void Opened()
    {
        Page(3_642_072, 0, 0, 4, 0, 1);
        Cursor(3_642_078, AnalyzeClass, 0, count: 4);
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    private string? Details(int index, int count) =>
        focus.Details(new ScreenEvent(ScreenChange.FocusMoved, BattleAnalyzeFocus.Screen, AnalyzeClass, index, count));

    [Fact]
    public void EnteringSaysTheEnemyAndTheFocusedSkill()
    {
        Opened();

        Assert.Equal(["Analyse, Spear Scourge, Charge, 1 of 4"], Said());
    }

    [Fact]
    public void AMoveSaysTheSkill()
    {
        Opened();
        Cursor(3_643_000, AnalyzeClass, 1, count: 4);
        Cursor(3_643_500, AnalyzeClass, 3, count: 4);

        Assert.Equal(["Numbing Strike, 2 of 4", "Icy Impact, 4 of 4"], Said().Skip(1));
    }

    [Fact]
    public void SwitchingEnemySaysTheNewEnemyThenItsFirstSkill()
    {
        Opened();
        Cursor(3_642_242, AnalyzeClass, 0, count: 3);
        Page(3_642_318, 1, 4, 3, 2, 3);
        Cursor(3_643_000, AnalyzeClass, 1, count: 3);

        Assert.Equal(["Bow Scourge", "Smashing Salvo", "Myriad Shots, 2 of 3"], Said().Skip(1));
        Assert.True(announcer.Said[1].Interrupt);
    }

    [Fact]
    public void SwitchingFromALowerRowSaysNoStaleSkill()
    {
        Opened();
        Cursor(3_642_100, AnalyzeClass, 2, count: 4);
        Cursor(3_642_242, AnalyzeClass, 0, count: 3);
        Page(3_642_318, 1, 4, 3, 2, 3);

        Assert.Equal(["Hellbound, 3 of 4", "Bow Scourge", "Smashing Salvo"], Said().Skip(1));
    }

    [Fact]
    public void APageFetchedLongBeforeEnteringIsNotSaid()
    {
        Page(3_600_000, 0, 0, 4, 0, 1);
        Cursor(3_642_078, AnalyzeClass, 0, count: 4);

        Assert.Equal(["Analyse, 1 of 4"], Said());
        Assert.Null(Details(0, 4));
    }

    [Fact]
    public void TheDetailsKeySaysTheSkillsDescriptionAndTheSpoils()
    {
        Opened();

        Assert.Equal("Numbing Strike help. Spoils: Justice Mask, Miracle Medicine", Details(1, 4));
    }

    [Fact]
    public void TheEnemysAffinitiesLevelAndHpFollowItsName()
    {
        enemyLines[EnemyFirst] = "Weak to Fire. Level 67. HP 357 of 1440";
        enemyLines[EnemyFirst + 1] = "Level 60";
        Opened();
        Cursor(3_642_242, AnalyzeClass, 0, count: 3);
        Page(3_642_318, 1, 4, 3, 2, 3);

        Assert.Equal(
            ["Analyse, Spear Scourge. Weak to Fire. Level 67. HP 357 of 1440. Charge, 1 of 4",
                "Bow Scourge. Level 60", "Smashing Salvo"],
            Said());
        // The details say the skill and the spoils, not the enemy's line again (2026-12-01 by ear, #255).
        Assert.Equal("Smashing Salvo help. Spoils: Tower Mask, Frost Bow", Details(0, 3));
    }

    // 2026-12-01 by ear (#255): the game closes and shows the screen again without fetching the page, on LB/RB and
    // later on its own; the page shown stays the screen's, so its rows keep their names and the details key works.
    [Fact]
    public void AScreenShownAgainWithoutAFetchKeepsItsPage()
    {
        Opened();
        Cursor(3_642_100, AnalyzeClass, 2, count: 4);
        Cursor(3_665_000, AnalyzeClass, 2, count: 4);
        Cursor(3_665_450, AnalyzeClass, 0, count: 3);
        Page(3_665_520, 1, 4, 3, 2, 3);
        Cursor(3_700_000, AnalyzeClass, 0, count: 3);
        Cursor(3_701_000, AnalyzeClass, 1, count: 3);

        Assert.Equal(
            ["Hellbound, 3 of 4", "Bow Scourge", "Smashing Salvo", "Myriad Shots, 2 of 3"],
            Said().Skip(1));
        Assert.Equal("Myriad Shots help. Spoils: Tower Mask, Frost Bow", Details(1, 3));
    }

    [Fact]
    public void TheDetailsAfterASwitchAreTheNewEnemys()
    {
        Opened();
        Cursor(3_642_242, AnalyzeClass, 0, count: 3);
        Page(3_642_318, 1, 4, 3, 2, 3);

        Assert.Equal("Smashing Salvo help. Spoils: Tower Mask, Frost Bow", Details(0, 3));
    }

    [Fact]
    public void SkillNamesFetchedWithoutAnEnemyNameAreNoneOfItsRows()
    {
        // The skill list's own fetch long before, then the Analyze cursor with no page of its own fetched.
        now = 3_500_000;
        Resolved(SkillFirst + 2, BattleAnalyzeFocus.NameFlags);
        Cursor(3_500_010, SkillClass, 0, count: 1, manager: 0xe00);
        Cursor(3_642_078, AnalyzeClass, 0, count: 3);
        Cursor(3_643_000, AnalyzeClass, 1, count: 3);

        Assert.Equal(["Analyse, 1 of 3", "2 of 3"], Said());
    }

    [Fact]
    public void AnEnemyNameFetchedOnAnotherScreenStartsNoSpeech()
    {
        now = 3_500_000;
        Resolved(EnemyFirst, BattleAnalyzeFocus.NameFlags);
        Resolved(SkillFirst, BattleAnalyzeFocus.NameFlags);
        Cursor(3_500_010, SkillClass, 0, count: 1, manager: 0xe00);

        Assert.DoesNotContain(Said(), said => said.Contains("Spear", StringComparison.Ordinal));
    }

    [Fact]
    public void OffSaysNothing()
    {
        on = false;
        Opened();
        Cursor(3_642_242, AnalyzeClass, 0, count: 3);
        Page(3_642_318, 1, 4, 3, 2, 3);

        Assert.Empty(Said());
        Assert.Null(Details(0, 3));
    }
}
