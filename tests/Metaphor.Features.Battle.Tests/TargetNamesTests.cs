using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The battle target said by the enemy name the game fetches for it (#253), as the 2026-12-01b log ran: one
/// name with flags 8 per move, and every covered enemy's name in one millisecond for a skill that hits them all. It
/// queues, never interrupts, and a newer move replaces a name still waiting (2026-12-01e). Made-up names.</summary>
[Trait("Category", "Unit")]
public sealed class TargetNamesTests : IDisposable
{
    private const int EnemyFirst = 150;
    private const int SkillFirst = 900;
    private static readonly string[] Enemies = ["Sword Foe", "Spear Foe", "Bow Foe"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly Scene scene = new();
    private readonly Progress progress = new();
    private readonly StepClock clock = new();
    private readonly WaitingLine line;
    private readonly MessageSerials serials;
    private readonly TargetNames names;
    private bool on = true;
    private long now = 95_000;
    private long battle = 1;
    private bool positions = true;
    private bool placed = true;

    public TargetNamesTests()
    {
        serials = new MessageSerials([
            new SerialRange(MessageSerials.EnemyNames, EnemyFirst, Enemies.Length),
            new SerialRange(MessageSerials.SkillNames, SkillFirst, 1),
        ]);
        serials.Observe(new MessageFileCompiled("EN/message/EnemyName.msg", 19, string.Join("\n\n",
            Enemies.Select((text, at) => $"//--------\n@EnemyName_{at:000}\n{{\n{text}\n<WAIT>\n}}"))));
        serials.Observe(new MessageFileCompiled("EN/message/system/Skill_Message_1.msg", 20,
            "//--------\n@Skill_000\n{\nSlam\n<WAIT>\n}"));
        line = new WaitingLine(announcer, progress, clock);
        names = new TargetNames(serials, new TextCleaner(TextCleanerRules.None), scene, line, () => now)
        {
            On = () => on,
            Battle = () => battle,
            PositionOf = serial => placed ? (serial - EnemyFirst, Enemies.Length) : null,
            UnitPosition = unit => unit switch
            {
                FirstSpear => (0, Enemies.Length),
                SecondFoe => (1, Enemies.Length),
                ThirdSpear => (2, Enemies.Length),
                _ => null,
            },
            SayPositions = _ => positions,
            Resolved = (at, name) => resolved.Add((at, name)),
        };
    }

    private readonly List<(int At, string Name)> resolved = [];

    // #1449: the action lines name an enemy as the cursor did ("Spear weak"), so each placed name is handed on, plain.
    [Fact]
    public void EachPlacedNameIsHandedOnWithItsPlace()
    {
        Fetched(1);
        NextMove();
        placed = false;
        Fetched(0);

        Assert.Equal([(1, "Spear Foe")], resolved);
    }

    // #1709: each target said is handed on plain, for the action's start line ("Move on Spear Foe"); a burst on every
    // enemy hands on "all enemies" in place of its names.
    [Fact]
    public void EachTargetSaidIsHandedOnForTheActionsStartLine()
    {
        var aimed = new List<(string Target, bool First)>();
        var all = new TargetNames(serials, new TextCleaner(TextCleanerRules.None), scene, line, () => now)
        {
            PositionOf = serial => (serial - EnemyFirst, Enemies.Length),
            Standing = () => Enemies.Length,
            Aimed = (target, first) => aimed.Add((target, first)),
        };
        void Fetch(int enemy) => all.Observe(new SerialResolved(EnemyFirst + enemy, TargetNames.NameFlags));

        Fetch(1);
        NextMove();
        Fetch(2);
        Fetch(0);
        Fetch(1);

        Assert.Equal(
            [("Spear Foe", true), ("Bow Foe", true), ("Sword Foe", false), ("all enemies", true)], aimed);
    }

    public void Dispose() => line.Dispose();

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Fetched(int enemy, int flags = TargetNames.NameFlags) =>
        names.Observe(new SerialResolved(EnemyFirst + enemy, flags));

    // Time passes between a player's moves: the line before is long done.
    private void NextMove()
    {
        now += 900;
        clock.Advance(PacedBackend.Settle);
    }

    [Fact]
    public void EachMoveSaysTheEnemyItsNameWasFetchedForWithItsPlace()
    {
        Fetched(1);
        NextMove();
        Fetched(0);
        NextMove();
        Fetched(2);

        Assert.Equal(["Spear Foe, 2 of 3", "Sword Foe, 1 of 3", "Bow Foe, 3 of 3"], Said());
    }

    [Fact]
    public void TheNameQueuesAndNeverInterrupts()
    {
        Fetched(1);
        NextMove();
        progress.Speaking = true;
        Fetched(0);
        progress.Speaking = false;
        line.Flush();

        Assert.Equal(["Spear Foe, 2 of 3", "Sword Foe, 1 of 3"], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    [Fact]
    public void AFastRunOfMovesSaysOnlyTheLastNameStillWaiting()
    {
        progress.Speaking = true;

        Fetched(0);
        NextMove();
        Fetched(1);
        NextMove();
        Fetched(2);
        Assert.Empty(Said());
        progress.Speaking = false;
        line.Flush();

        Assert.Equal(["Bow Foe, 3 of 3"], Said());
    }

    [Fact]
    public void ANameBeingSpokenIsNotReplacedByTheNextMove()
    {
        Fetched(0);
        NextMove();
        progress.Speaking = true;
        Fetched(1);
        progress.Speaking = false;
        line.Flush();

        Assert.Equal(["Sword Foe, 1 of 3", "Spear Foe, 2 of 3"], Said());
    }

    [Fact]
    public void ThePlaceIsLeftOutWhenThePositionsAreOff()
    {
        Fetched(0);
        NextMove();
        positions = false;
        Fetched(1);

        Assert.Equal(["Sword Foe, 1 of 3", "Spear Foe"], Said());
    }

    [Fact]
    public void ASkillThatHitsThemAllSaysEachNameAfterTheFirstTogether()
    {
        Fetched(0);
        Fetched(2);
        Fetched(1);

        Assert.Equal(["Sword Foe, 1 of 3", "Bow Foe, 3 of 3", "Spear Foe, 2 of 3"], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    // #1486, the 2026-12-04 log (1781554 ms): Slam Shatter's confirm fetched Spear, Bow, Sword and Sword in one burst,
    // and "Spear, 2 of 3" then "Bow, 3 of 3" were said, Sword never. A burst naming every enemy standing says one line.
    [Fact]
    public void ABurstNamingEveryEnemyStandingSaysAllOfThem()
    {
        var heard = new RecordingAnnouncer();
        using var policy = new SpeechPolicy(heard, progress, () => true, clock);
        using var passing = new WaitingLine(policy, progress, clock, SpeechKind.Target) { PassOn = () => true };
        var all = new TargetNames(serials, new TextCleaner(TextCleanerRules.None), scene, passing, () => now)
        {
            PositionOf = serial => (serial - EnemyFirst, Enemies.Length),
            Standing = () => Enemies.Length,
        };
        void Fetch(int enemy) => all.Observe(new SerialResolved(EnemyFirst + enemy, TargetNames.NameFlags));

        Fetch(1);
        progress.Speaking = true;
        Fetch(2);
        Fetch(0);
        Fetch(0);
        progress.Speaking = false;
        clock.Advance(PacedBackend.Settle);
        policy.Flush();

        // The burst's first name was under way; the line for them all cuts it, and no other name follows.
        Assert.Equal(["Spear Foe, 2 of 3", "All 3 enemies"], heard.Said.Select(said => said.Text));
        Assert.True(heard.Said[^1].Interrupt);
    }

    // #1486's leftover: three same-named enemies share a serial, so the burst never names three. The chosen skill's
    // table record (+0xC, docs/findings/skill-target-count-from-skill-table.md) says it takes every enemy, and the burst
    // fetched as many names as stand (Slam Shatter's fetched four for three): "All 3 enemies". A lone fetch, a cursor
    // move, keeps its name whatever skill was last focused.
    [Theory]
    [InlineData(true, new[] { "Bow Foe", "All 3 enemies", "Bow Foe" })]
    [InlineData(false, new[] { "Bow Foe", "Bow Foe" })]
    public void ASameNamedBurstForASkillOnEveryEnemySaysAllOfThem(bool takesAll, string[] says)
    {
        var allSkill = takesAll;
        var same = new TargetNames(serials, new TextCleaner(TextCleanerRules.None), scene, line, () => now)
        {
            Standing = () => Enemies.Length,
            TargetsAll = () => allSkill,
        };
        void Fetch() => same.Observe(new SerialResolved(EnemyFirst + 2, TargetNames.NameFlags));

        Fetch();
        Fetch();
        Fetch();
        Fetch();
        clock.Advance(PacedBackend.Settle);
        line.Flush();
        allSkill = true;
        NextMove();
        Fetch();

        Assert.Equal(says, Said());
    }

    // The reviewer's cases: two same-named enemies and one other in either order, a burst whose first fetch was taken
    // for a menu opening, and one enemy standing (never "All 1 enemies").
    [Theory]
    [InlineData(3, new[] { 2, 2, 1 }, true, "All 3 enemies")]
    [InlineData(3, new[] { 2, 1, 2 }, true, "All 3 enemies")]
    [InlineData(3, new[] { 2, 2, 2 }, false, "All 3 enemies")]
    [InlineData(1, new[] { 2 }, true, "Bow Foe, 3 of 3")]
    public void AnAllTargetSkillsBurstSaysAllInEveryOrder(int standing, int[] fetched, bool fresh, string says)
    {
        var all = new TargetNames(serials, new TextCleaner(TextCleanerRules.None), scene, line, () => now)
        {
            PositionOf = serial => (serial - EnemyFirst, Enemies.Length),
            Standing = () => standing,
            TargetsAll = () => true,
        };
        if (!fresh)
        {
            // The same target said before: the burst's first fetch reads as a menu opening, and is skipped.
            all.Observe(new SerialResolved(EnemyFirst + fetched[0], TargetNames.NameFlags));
            NextMove();
            line.Flush();
        }
        foreach (var enemy in fetched)
        {
            all.Observe(new SerialResolved(EnemyFirst + enemy, TargetNames.NameFlags));
        }
        clock.Advance(PacedBackend.Settle);
        line.Flush();

        Assert.Equal(says, Said()[^1]);
    }

    [Fact]
    public void ABurstNamingSomeOfTheEnemiesStandingSaysEachName()
    {
        var some = new TargetNames(serials, new TextCleaner(TextCleanerRules.None), scene, line, () => now)
        {
            PositionOf = serial => (serial - EnemyFirst, Enemies.Length),
            Standing = () => Enemies.Length,
        };

        some.Observe(new SerialResolved(EnemyFirst + 1, TargetNames.NameFlags));
        some.Observe(new SerialResolved(EnemyFirst + 2, TargetNames.NameFlags));

        Assert.Equal(["Spear Foe, 2 of 3", "Bow Foe, 3 of 3"], Said());
    }

    [Fact]
    public void TheSameNameTwiceInOneBurstIsSaidOnce()
    {
        Fetched(1);
        now += 2;
        Fetched(1);

        Assert.Equal(["Spear Foe, 2 of 3"], Said());
    }

    [Fact]
    public void AListOpeningThatFetchesTheTargetAgainSaysNothing()
    {
        Fetched(1);
        NextMove();

        Fetched(1); // "Skills" opens with the target where it was.
        NextMove();
        Fetched(1);

        Assert.Equal(["Spear Foe, 2 of 3"], Said());
    }

    [Fact]
    public void EnemiesSharingANameAreSaidOnEveryMoveSinceOnlyThePlaceTellsThemApart()
    {
        placed = false;
        Fetched(1);
        NextMove();
        Fetched(1);

        Assert.Equal(["Spear Foe", "Spear Foe"], Said());
    }

    // Two "Spear Foe" units, the first and the third of three, as a fight with two same-named enemies would run: the
    // hook hands over the record nearest on the fetch's stack (#253).
    private const long FirstSpear = 0x2000_0000;
    private const long ThirdSpear = 0x2000_2000;
    private const long SecondFoe = 0x2000_1000;

    private void FetchedFor(long unit) => names.Observe(new SerialResolved(EnemyFirst + 1, TargetNames.NameFlags, unit));

    [Fact]
    public void EnemiesSharingANameAreToldApartByTheUnitTheFetchHeld()
    {
        placed = false;
        FetchedFor(FirstSpear);
        NextMove();
        FetchedFor(ThirdSpear);

        Assert.Equal(["Spear Foe, 1 of 3", "Spear Foe, 3 of 3"], Said());
    }

    [Fact]
    public void AListOpeningOnTheSameUnitOfASharedNameSaysNothing()
    {
        placed = false;
        FetchedFor(ThirdSpear);
        NextMove();
        FetchedFor(ThirdSpear); // "Skills" opens with the target where it was.

        Assert.Equal(["Spear Foe, 3 of 3"], Said());
    }

    // #1448, the maintainer's Debug log of 2026-12-03 (Slam Shatter on three Scourge Malmortas): in a skill's burst only
    // the first fetch's nearest record was its own enemy; each later fetch's nearest was the first's again, so all three
    // were said "2 of 3". A place already said in the burst is taken from the later name instead.
    [Fact]
    public void ALaterNameOfABurstIsNotGivenTheFirstNamesPlace()
    {
        names.Observe(new SerialResolved(EnemyFirst + 1, TargetNames.NameFlags, SecondFoe));
        names.Observe(new SerialResolved(EnemyFirst + 0, TargetNames.NameFlags, SecondFoe));
        names.Observe(new SerialResolved(EnemyFirst + 2, TargetNames.NameFlags, SecondFoe));

        Assert.Equal(["Spear Foe, 2 of 3", "Sword Foe, 1 of 3", "Bow Foe, 3 of 3"], Said());
    }

    [Fact]
    public void ALaterNameOfABurstWithNoPlaceOfItsOwnIsSaidWithoutOne()
    {
        placed = false;
        names.Observe(new SerialResolved(EnemyFirst + 1, TargetNames.NameFlags, SecondFoe));
        names.Observe(new SerialResolved(EnemyFirst + 0, TargetNames.NameFlags, SecondFoe));

        Assert.Equal(["Spear Foe, 2 of 3", "Sword Foe"], Said());
    }

    // #1448: with the speech policy on, a move cuts the target line still being said, and a skill's burst is one set.
    [Fact]
    public void WithThePolicyOnAMoveCutsTheTargetLineBeingSaid()
    {
        var heard = new RecordingAnnouncer();
        using var policy = new SpeechPolicy(heard, progress, () => true, clock);
        using var passing = new WaitingLine(policy, progress, clock, SpeechKind.Target) { PassOn = () => true };
        var moving = new TargetNames(serials, new TextCleaner(TextCleanerRules.None), scene, passing, () => now)
        {
            PositionOf = serial => (serial - EnemyFirst, Enemies.Length),
        };

        moving.Observe(new SerialResolved(EnemyFirst + 0, TargetNames.NameFlags));
        progress.Speaking = true;
        now += 900;
        moving.Observe(new SerialResolved(EnemyFirst + 1, TargetNames.NameFlags));
        now += 900;
        moving.Observe(new SerialResolved(EnemyFirst + 2, TargetNames.NameFlags));
        moving.Observe(new SerialResolved(EnemyFirst + 0, TargetNames.NameFlags));

        Assert.Equal(["Sword Foe, 1 of 3", "Spear Foe, 2 of 3", "Bow Foe, 3 of 3"], heard.Said.Select(said => said.Text));
        Assert.True(heard.Said[1].Interrupt);
        Assert.True(heard.Said[2].Interrupt);
        progress.Speaking = false;
        clock.Advance(PacedBackend.Settle);
        policy.Flush();

        Assert.Equal("Sword Foe, 1 of 3", heard.Said[^1].Text); // The burst's next name follows its first.
        Assert.False(heard.Said[^1].Interrupt);
    }

    [Fact]
    public void AUnitsPlaceIsItsRecordsIndexInTheEnemyList()
    {
        ListedEnemy[] listed =
        [
            new("Spear Foe", FirstSpear, 300, 300), new("Sword Foe", 0x2000_1000, 300, 300),
            new("Spear Foe", ThirdSpear, 300, 300),
        ];

        Assert.Equal((2, 3), TargetNames.PlaceOf(listed, ThirdSpear));
        Assert.Null(TargetNames.PlaceOf(listed, 0x3000_0000));
        Assert.Null(TargetNames.PlaceOf(listed, 0));
    }

    [Fact]
    public void AUnitNotInTheListFallsBackToTheNamesPlace()
    {
        FetchedFor(0x3000_0000);

        Assert.Equal(["Spear Foe, 2 of 3"], Said());
    }

    [Fact]
    public void ABurstWhoseFirstNameRepeatsTheTargetIsDroppedWhole()
    {
        Fetched(1);
        NextMove();
        Fetched(1);
        Fetched(2);

        Assert.Equal(["Spear Foe, 2 of 3"], Said());
    }

    [Fact]
    public void AMoveAwayAndBackIsSaidAgain()
    {
        Fetched(1);
        NextMove();
        Fetched(0);
        NextMove();
        Fetched(1);

        Assert.Equal(["Spear Foe, 2 of 3", "Sword Foe, 1 of 3", "Spear Foe, 2 of 3"], Said());
    }

    [Fact]
    public void ANewBattleSaysItsFirstTargetEvenIfTheSameName()
    {
        Fetched(1);
        NextMove();
        battle = 2;
        Fetched(1);

        Assert.Equal(["Spear Foe, 2 of 3", "Spear Foe, 2 of 3"], Said());
    }

    [Fact]
    public void OtherFlagsOtherFilesOffOrOutOfBattleSayNothing()
    {
        // The Analyse screen fetches enemy names with flags 9 (#255).
        Fetched(0, flags: 9);
        names.Observe(new SerialResolved(SkillFirst, TargetNames.NameFlags));
        on = false;
        Fetched(1);
        on = true;
        scene.On = false;
        now += 1000;
        Fetched(2);

        Assert.Empty(Said());
    }

    [Fact]
    public void ItListensOnlyWhileOn()
    {
        Assert.True(names.Listening);
        on = false;
        Assert.False(names.Listening);
    }

    private sealed class Scene : IBattleScene
    {
        public bool On { get; set; } = true;

        public bool InBattle() => On;
    }
}
