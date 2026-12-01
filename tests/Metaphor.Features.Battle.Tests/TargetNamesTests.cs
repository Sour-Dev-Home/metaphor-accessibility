using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>The battle target said by the enemy name the game fetches for it (#253), as the 2026-12-01b log ran: one
/// name with flags 8 per move, and every covered enemy's name in one millisecond for a skill that hits them all.
/// Made-up names.</summary>
[Trait("Category", "Unit")]
public sealed class TargetNamesTests
{
    private const int EnemyFirst = 150;
    private const int SkillFirst = 900;
    private static readonly string[] Enemies = ["Sword Foe", "Spear Foe", "Bow Foe"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly Scene scene = new();
    private readonly TargetNames names;
    private bool on = true;
    private long now = 95_000;

    public TargetNamesTests()
    {
        var serials = new MessageSerials([
            new SerialRange(MessageSerials.EnemyNames, EnemyFirst, Enemies.Length),
            new SerialRange(MessageSerials.SkillNames, SkillFirst, 1),
        ]);
        serials.Observe(new MessageFileCompiled("EN/message/EnemyName.msg", 19, string.Join("\n\n",
            Enemies.Select((text, at) => $"//--------\n@EnemyName_{at:000}\n{{\n{text}\n<WAIT>\n}}"))));
        serials.Observe(new MessageFileCompiled("EN/message/system/Skill_Message_1.msg", 20,
            "//--------\n@Skill_000\n{\nSlam\n<WAIT>\n}"));
        names = new TargetNames(serials, new TextCleaner(TextCleanerRules.None), scene, announcer, () => now)
        {
            On = () => on,
        };
    }

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Fetched(int enemy, int flags = TargetNames.NameFlags) =>
        names.Observe(new SerialResolved(EnemyFirst + enemy, flags));

    [Fact]
    public void EachMoveSaysTheEnemyItsNameWasFetchedFor()
    {
        Fetched(1);
        now += 900;
        Fetched(0);
        now += 870;
        Fetched(2);

        Assert.Equal(["Spear Foe", "Sword Foe", "Bow Foe"], Said());
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    [Fact]
    public void ASkillThatHitsThemAllSaysEachNameAfterTheFirstWithoutCuttingIt()
    {
        Fetched(0);
        Fetched(2);
        Fetched(1);

        Assert.Equal(["Sword Foe", "Bow Foe", "Spear Foe"], Said());
        Assert.Equal([true, false, false], announcer.Said.Select(said => said.Interrupt));
    }

    [Fact]
    public void TheSameNameTwiceInOneBurstIsSaidOnce()
    {
        Fetched(1);
        now += 2;
        Fetched(1);

        Assert.Equal(["Spear Foe"], Said());
    }

    [Fact]
    public void TheSameEnemyMovedToAgainLaterIsSaidAgain()
    {
        Fetched(1);
        now += TargetNames.BurstMilliseconds + 1;
        Fetched(1);

        Assert.Equal(["Spear Foe", "Spear Foe"], Said());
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
