using Metaphor.Core.Announcements;
using Metaphor.Core.Input;

namespace Metaphor.Features.Field.Tests;

/// <summary>The field strike callouts (#696): "Defeated" when a field enemy's HP reaches 0, in free roam, only within
/// the attack window after the player's field attack (#1154), and "Chain hit, defeated" for a drop to 0 soon after a
/// strike that no new attack accounts for; a drop that leaves HP says nothing; at most one check per interval, each drop logged with the strike's distance.
/// Made-up positions and HP, but for the timings of #1154's capture.</summary>
[Trait("Category", "Unit")]
public sealed class FieldStrikesTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly StandInField field = new();
    private readonly List<string> log = [];
    private readonly FieldStrikes strikes;
    private long now = 1000;

    public FieldStrikesTests() => strikes = new FieldStrikes(field, announcer, () => now, log.Add);

    private sealed class StandInField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public FieldView? View { get; set; }

        public int Reads { get; private set; }

        public bool InFreeRoam() => Roaming;

        public FieldView? Read()
        {
            Reads++;
            return View;
        }

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }

    private static FieldView Around(params FieldUnit[] units) => new(0, 0, 0, 0, units);

    private static FieldUnit Enemy(double x, int? hp) => new(FieldKind.Enemy, (float)x, 0, 300, Hp: hp);

    private void Tick(FieldView? view, long by = FieldStrikes.CheckIntervalMilliseconds)
    {
        field.View = view;
        now += by;
        strikes.Check();
    }

    private void Attack() => strikes.Pad(FieldStrikes.PadAttackButton);

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void ADropThatLeavesHpSaysNothingAndADropToZeroIsADefeat()
    {
        Tick(Around(Enemy(0, 100)));
        Assert.Empty(announcer.Said);

        // The maintainer's decision of 2026-12-04 (#696): the game plays a sound for a hit, so none is said.
        Attack();
        Tick(Around(Enemy(20, 60)));
        Tick(Around(Enemy(40, 60)));
        Assert.Empty(announcer.Said);

        Attack();
        Tick(Around(Enemy(40, 0)));

        Assert.Equal([FieldStrikes.DefeatedText], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    [Fact]
    public void ADropWithNoAttackSaysNothing()
    {
        Tick(Around(Enemy(0, 100)));
        Tick(Around(Enemy(0, 60)));
        Tick(Around(Enemy(0, 0)));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ADropAfterTheWindowSaysNothing()
    {
        Tick(Around(Enemy(0, 100)));
        Attack();
        Tick(Around(Enemy(0, 100)), by: FieldStrikes.AttackWindowMilliseconds);
        Tick(Around(Enemy(0, 0)));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ADefeatAtTheWindowsEndIsSaid()
    {
        Tick(Around(Enemy(0, 100)));
        Attack();
        Tick(Around(Enemy(0, 0)), by: FieldStrikes.AttackWindowMilliseconds);

        Assert.Equal([FieldStrikes.DefeatedText], Said());
    }

    [Fact]
    public void OtherButtonsAreNoAttack()
    {
        Tick(Around(Enemy(0, 100)));
        strikes.Pad(~FieldStrikes.PadAttackButton);
        strikes.Mouse(MouseButton.Left);
        strikes.Mouse(MouseButton.Middle);
        Tick(Around(Enemy(0, 0)));

        Assert.Empty(announcer.Said);
    }

    // #1154, 2026-11-30: the PC attack was a right click.
    [Fact]
    public void TheMouseAttackButtonIsAnAttack()
    {
        Tick(Around(Enemy(0, 100)));
        strikes.Mouse(FieldStrikes.MouseAttackButton);
        Tick(Around(Enemy(0, 0)));

        Assert.Equal(MouseButton.Right, FieldStrikes.MouseAttackButton);
        Assert.Equal([FieldStrikes.DefeatedText], Said());
    }

    // #1154's capture of 2026-11-30: after a right-click strike (888->541) the struck enemy dropped again 766, 1202 and
    // 1419 ms later with no press, from an exploding enemy (the maintainer's chain hits); only the defeat is said.
    [Fact]
    public void LaterDropsWithNoNewAttackSayNothingUntilTheChainDefeat()
    {
        Tick(Around(Enemy(0, 888)));
        strikes.Mouse(FieldStrikes.MouseAttackButton);
        Tick(Around(Enemy(0, 541)));
        Tick(Around(Enemy(0, 410)), by: 766);
        Tick(Around(Enemy(0, 279)), by: 436);
        Tick(Around(Enemy(0, 0)), by: 217);

        Assert.Equal([FieldStrikes.ChainDefeatedText], Said());
    }

    // #1154, maintainer's decision 2026-12-01: "Chain defeated" sounded cut off by "defeated", so a chain kill names
    // the hit first.
    [Fact]
    public void AChainKillSaysChainHitThenDefeated() =>
        Assert.Equal("Chain hit, defeated", FieldStrikes.ChainDefeatedText);

    [Fact]
    public void AChainDropThatLeavesHpSaysNothing()
    {
        Tick(Around(Enemy(0, 100), Enemy(1000, 100)));
        Attack();
        Tick(Around(Enemy(0, 60), Enemy(1000, 100)));
        Tick(Around(Enemy(0, 60), Enemy(1000, 50)), by: FieldStrikes.ChainWindowMilliseconds);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ADefeatOfAnotherEnemySoonAfterAStrikeIsAChainDefeat()
    {
        Tick(Around(Enemy(0, 100), Enemy(1000, 100)));
        Attack();
        Tick(Around(Enemy(0, 60), Enemy(1000, 100)));
        Tick(Around(Enemy(0, 60), Enemy(1000, 0)), by: FieldStrikes.ChainWindowMilliseconds);

        Assert.Equal([FieldStrikes.ChainDefeatedText], Said());
    }

    [Fact]
    public void ADropAfterTheChainWindowSaysNothing()
    {
        Tick(Around(Enemy(0, 100), Enemy(1000, 100)));
        Attack();
        Tick(Around(Enemy(0, 60), Enemy(1000, 100)));
        Tick(Around(Enemy(0, 60), Enemy(1000, 100)), by: FieldStrikes.ChainWindowMilliseconds);
        Tick(Around(Enemy(0, 60), Enemy(1000, 0)));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ANewAttackAfterAStrikeMakesTheNextDefeatADefeatNotAChain()
    {
        Tick(Around(Enemy(0, 100)));
        Attack();
        Tick(Around(Enemy(0, 60)));
        Attack();
        Tick(Around(Enemy(0, 0)));

        Assert.Equal([FieldStrikes.DefeatedText], Said());
    }

    [Fact]
    public void EachDropIsLoggedWithTheStrikesDistanceAndTheAttack()
    {
        Tick(Around(Enemy(0, 100)));
        Tick(Around(Enemy(0, 60)));
        Attack();
        Tick(Around(Enemy(0, 50)));
        Tick(Around(Enemy(0, 40)));

        Assert.Equal(
        [
            "strike hp=100->60 distance=300 bearing=0 heightDiff=0 stunned=False at=(0,300) player=(0,0) attackAgo=none said=none",
            "strike hp=60->50 distance=300 bearing=0 heightDiff=0 stunned=False at=(0,300) player=(0,0) attackAgo=100ms said=strike",
            "strike hp=50->40 distance=300 bearing=0 heightDiff=0 stunned=False at=(0,300) player=(0,0) attackAgo=200ms said=chain",
        ], log);
    }

    [Fact]
    public void EachEnemyIsFollowedByWhereItWas()
    {
        Tick(Around(Enemy(0, 100), Enemy(1000, 50)));
        Attack();
        Tick(Around(Enemy(1010, 50), Enemy(10, 100)));

        Assert.Empty(announcer.Said);

        Tick(Around(Enemy(1020, 0), Enemy(20, 100)));

        Assert.Equal([FieldStrikes.DefeatedText], Said());
    }

    [Fact]
    public void ADefeatInTheSameReadAsAHitIsSaidAlone()
    {
        Tick(Around(Enemy(0, 100), Enemy(1000, 50)));
        Attack();
        Tick(Around(Enemy(0, 10), Enemy(1000, 0)));

        Assert.Equal([FieldStrikes.DefeatedText], Said());
    }

    [Fact]
    public void AnEnemyFarFromWhereOneWasIsANewOne()
    {
        Tick(Around(Enemy(0, 100)));
        Attack();
        Tick(Around(Enemy(FieldStrikes.SameEnemyDistance + 1, 10)));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void UnreadHpAndRisingHpSayNothing()
    {
        Attack();
        Tick(Around(Enemy(0, null)));
        Tick(Around(Enemy(0, null)));
        Tick(Around(Enemy(0, 50)));
        Tick(Around(Enemy(0, 80)));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ADropDuringAScriptedSceneSaysNothing()
    {
        Tick(Around(Enemy(0, 100)));
        field.Roaming = false;
        var reads = field.Reads;
        Tick(Around(Enemy(0, 60)));
        Tick(Around(Enemy(0, 30)));

        Assert.Equal(reads, field.Reads);
        Assert.Empty(announcer.Said);

        field.Roaming = true;
        Tick(Around(Enemy(0, 30)));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AnAttackBeforeASceneDoesNotCoverDropsSeenAfterIt()
    {
        Tick(Around(Enemy(0, 100)));
        Attack();
        field.Roaming = false;
        Tick(Around(Enemy(0, 60)), by: FieldStrikes.AttackWindowMilliseconds);
        field.Roaming = true;
        Tick(Around(Enemy(0, 60)));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ItChecksAtMostOncePerInterval()
    {
        Tick(Around(Enemy(0, 100)));
        var reads = field.Reads;

        Tick(Around(Enemy(0, 60)), by: FieldStrikes.CheckIntervalMilliseconds - 1);

        Assert.Equal(reads, field.Reads);
    }

    [Fact]
    public void AnEnemyGoneSoonAfterAHitIsLogged()
    {
        Tick(Around(Enemy(0, 100)));
        Attack();
        Tick(Around(Enemy(0, 60)));
        Tick(Around(), by: FieldStrikes.LeaveMilliseconds);

        Assert.Contains("strike lost lastHp=60 hitBeforeGone=1000ms", log);
    }

    [Fact]
    public void AnEnemyUnseenLongerThanTheLeaveIsNewWhenItComesBack()
    {
        Tick(Around(Enemy(0, 100)));
        Tick(Around(), by: FieldStrikes.LeaveMilliseconds);
        Attack();
        Tick(Around(Enemy(0, 60)));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AReadThatThrowsSaysNothing()
    {
        var throwing = new FieldStrikes(new ThrowingField(), announcer, () => now);

        throwing.Pad(FieldStrikes.PadAttackButton);
        throwing.Check();

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void TheFieldControlsHandEachPadReadToTheStrikes()
    {
        var controls = new FieldControls(FieldBindings.Default, field, new FieldPlace(new TextCleaner(TextCleanerRules.None)),
            announcer, new RecordingCues(), () => now, strikes: strikes);
        field.View = Around(Enemy(0, 100));
        controls.Keys([]);

        controls.Pad(0, FieldStrikes.PadAttackButton, made: true);
        now += FieldStrikes.CheckIntervalMilliseconds;
        field.View = Around(Enemy(0, 0));
        controls.Keys([]);

        Assert.Equal([FieldStrikes.DefeatedText], Said());
    }

    [Fact]
    public void TheFieldControlsHandEachMouseButtonToTheStrikes()
    {
        var controls = new FieldControls(FieldBindings.Default, field, new FieldPlace(new TextCleaner(TextCleanerRules.None)),
            announcer, new RecordingCues(), () => now, strikes: strikes);
        field.View = Around(Enemy(0, 100));
        controls.Keys([]);

        controls.MouseDown(MouseButton.Right);
        now += FieldStrikes.CheckIntervalMilliseconds;
        field.View = Around(Enemy(0, 0));
        controls.Keys([]);

        Assert.Equal([FieldStrikes.DefeatedText], Said());
    }

    [Fact]
    public void AnUnmadePadReadIsNoAttack()
    {
        var controls = new FieldControls(FieldBindings.Default, field, new FieldPlace(new TextCleaner(TextCleanerRules.None)),
            announcer, new RecordingCues(), () => now, strikes: strikes);
        field.View = Around(Enemy(0, 100));
        controls.Keys([]);

        controls.Pad(0, FieldStrikes.PadAttackButton, made: false);
        now += FieldStrikes.CheckIntervalMilliseconds;
        field.View = Around(Enemy(0, 0));
        controls.Keys([]);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ADefeatHandsTheResultItsRiseAndAHitDoesNot()
    {
        var purse = new RisingPurse();
        var rewards = new RecordingAnnouncer();
        var withResult = new FieldStrikes(field, announcer, () => now)
        {
            Result = new FieldResult(purse, null, rewards, () => true),
        };
        void Read(FieldView view, long by = FieldStrikes.CheckIntervalMilliseconds)
        {
            field.View = view;
            now += by;
            withResult.Check();
        }

        Read(Around(Enemy(0, 100)));
        purse.Money += 10;
        Read(Around(Enemy(0, 60)));
        Read(Around(Enemy(0, 60)), FieldResult.WaitMilliseconds);
        Assert.Empty(rewards.Said);

        purse.Money += 63;
        Read(Around(Enemy(0, 0)));
        Read(Around(Enemy(0, 0)), FieldResult.SettleMilliseconds);

        Assert.Equal("Result: 63 money", Assert.Single(rewards.Said).Text);
    }

    [Fact]
    public void ARiseOutOfFreeRoamIsNotCountedAtTheNextDefeat()
    {
        var purse = new RisingPurse();
        var rewards = new RecordingAnnouncer();
        var withResult = new FieldStrikes(field, announcer, () => now)
        {
            Result = new FieldResult(purse, null, rewards, () => true),
        };
        void Read(FieldView view, long by = FieldStrikes.CheckIntervalMilliseconds)
        {
            field.View = view;
            now += by;
            withResult.Check();
        }

        Read(Around(Enemy(0, 100)));
        field.Roaming = false;
        Read(Around(Enemy(0, 100)));
        purse.Money += 500;
        field.Roaming = true;
        Attack(withResult);
        Read(Around(Enemy(0, 0)));
        Read(Around(Enemy(0, 0)), FieldResult.SettleMilliseconds);

        Assert.Equal([FieldStrikes.DefeatedText], Said());
        Assert.Empty(rewards.Said);
    }

    [Fact]
    public void AFailedResultReadKeepsTheStrikeLine()
    {
        var withResult = new FieldStrikes(field, announcer, () => now)
        {
            Result = new FieldResult(new RisingPurse { Throws = true }, null, new RecordingAnnouncer(), () => true),
        };

        field.View = Around(Enemy(0, 100));
        now += FieldStrikes.CheckIntervalMilliseconds;
        withResult.Check();
        Attack(withResult);
        field.View = Around(Enemy(0, 0));
        now += FieldStrikes.CheckIntervalMilliseconds;
        withResult.Check();

        Assert.Equal([FieldStrikes.DefeatedText], Said());
    }

    private static void Attack(FieldStrikes on) => on.Pad(FieldStrikes.PadAttackButton);

    private sealed class RisingPurse : Metaphor.Core.Battle.IBattlePurse
    {
        public int Money { get; set; } = 1000;

        public bool Throws { get; init; }

        int? Metaphor.Core.Battle.IBattlePurse.Money() =>
            Throws ? throw new InvalidOperationException("unreadable") : Money;

        public int? Mag() => 50;
    }

    private sealed class ThrowingField : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => throw new InvalidOperationException("unreadable");

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }
}
