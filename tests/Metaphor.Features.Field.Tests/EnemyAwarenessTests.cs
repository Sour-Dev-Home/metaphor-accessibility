using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>The enemy awareness cues (#649): the notice and give-up edges of a field enemy's AI state, each cue from the
/// enemy's side, the line said once, and nothing when off, out of free roam, or with no state read (a Release build).
/// </summary>
[Trait("Category", "Unit")]
public sealed class EnemyAwarenessTests
{
    private const int Patrol = 8;

    private readonly NavField field = new();
    private readonly PlayedCues cues = new();
    private readonly SaidList said = new();
    private readonly List<string> logged = [];
    private bool on = true;
    private long now = 1000;
    private readonly EnemyAwareness awareness;

    public EnemyAwarenessTests() =>
        awareness = new EnemyAwareness(field, cues, said, () => now, () => on, logged.Add);

    // With the camera looking along +z, +x is on the screen's left (CameraFrame).
    private void Read(params FieldUnit[] enemies)
    {
        field.Units = enemies;
        now += EnemyAwareness.CheckIntervalMilliseconds;
        awareness.Check();
    }

    private static FieldUnit Enemy(float x, int? state, int? requested = null) =>
        new(FieldKind.Enemy, x, 0, 0, AiState: state, AiRequested: requested);

    [Fact]
    public void AnEnemyNoticingYouPlaysTheAlertFromItsSideAndSaysItOnce()
    {
        Read(Enemy(500, Patrol));
        Read(Enemy(480, EnemyAwareness.NoticedState));
        Read(Enemy(450, EnemyAwareness.NoticedState));

        var (cue, pan) = Assert.Single(cues.Played);
        Assert.Equal(Cue.EnemyNoticed, cue);
        Assert.Equal(-1, pan, 6);
        Assert.Equal([EnemyAwareness.NoticedText], said.Said.Select(a => a.Text));
        Assert.Equal(SpeechKind.Urgent, said.Said.Single().Kind); // #1326
    }

    [Fact]
    public void TheAlertsFarEarIsShadedOnlyWhileHeadShadowIsOn()
    {
        // #1035: the head-shadow setting reaches the one-shot awareness cues, read on each cue.
        var shadow = false;
        var shading = new EnemyAwareness(field, cues, said, () => now, () => on, headShadow: () => shadow);
        void Check(params FieldUnit[] enemies)
        {
            field.Units = enemies;
            now += EnemyAwareness.CheckIntervalMilliseconds;
            shading.Check();
        }

        Check(Enemy(500, Patrol));
        Check(Enemy(500, EnemyAwareness.NoticedState));
        Check(Enemy(500, Patrol));
        shadow = true;
        Check(Enemy(500, EnemyAwareness.NoticedState));

        Assert.Equal([false, true], cues.Shaded.Where((_, i) => cues.Played[i].Cue == Cue.EnemyNoticed));
    }

    [Fact]
    public void ARequestForTheNoticedStateCountsAsNoticing()
    {
        Read(Enemy(500, Patrol));
        Read(Enemy(500, Patrol, requested: EnemyAwareness.NoticedState));

        Assert.Equal([Cue.EnemyNoticed], cues.Played.Select(p => p.Cue));
    }

    [Theory]
    // 30, and 31, the perception test's choice, as 8 -> 31 -> 3 in earlier logs.
    [InlineData(8, 30)]
    [InlineData(8, 31)]
    public void GoingToTheSeenStateIsNoticing(int calm, int noticed)
    {
        Read(Enemy(500, calm));
        Read(Enemy(480, noticed));

        Assert.Equal([Cue.EnemyNoticed], cues.Played.Select(p => p.Cue));
        Assert.Equal([EnemyAwareness.NoticedText], said.Said.Select(a => a.Text));
    }

    [Theory]
    // #649, by ear 2026-12-01c: a circling enemy (10/11) went 11 -> 5 -> 6 -> 3 -> 4 while it chased, never 30;
    // standing ones go 0 -> 5 or 6. By ear 2026-12-05: that is an attack, and the game plays its own attack sound, so
    // the mod plays and says nothing, requested or current.
    [InlineData(11, 5, null)]
    [InlineData(0, 6, null)]
    [InlineData(0, 0, 5)]
    public void GoingStraightToAttackPlaysNothing(int calm, int attack, int? requested)
    {
        Read(Enemy(500, calm));
        Read(Enemy(480, attack, requested));

        Assert.Empty(cues.Played);
        Assert.Empty(said.Said);
    }

    [Theory]
    // The seen state, current or requested, still notices beside an attack.
    [InlineData(EnemyAwareness.NoticedState, 5)]
    [InlineData(5, EnemyAwareness.NoticedState)]
    public void TheSeenStateBesideAnAttackIsNoticing(int state, int requested)
    {
        Read(Enemy(500, Patrol));
        Read(Enemy(480, state, requested));

        Assert.Equal([Cue.EnemyNoticed], cues.Played.Select(p => p.Cue));
    }

    [Fact]
    public void TheSeenStateMidwayThroughAnAttacksChaseIsNotANewNotice()
    {
        // 38->31 and 31->5 occur mid-chase in the logs; the attack already began the chase.
        Read(Enemy(500, Patrol));
        Read(Enemy(480, 5));
        Read(Enemy(460, 38));
        Read(Enemy(440, 31));

        Assert.Empty(cues.Played);
    }

    [Fact]
    public void AChaseStartedByAnAttackStillGivesUp()
    {
        // The attack still starts a chase (docs/findings/field-enemy-chase-states.md), so its end is still heard.
        Read(Enemy(500, Patrol));
        Read(Enemy(480, 5));
        Read(Enemy(460, 4));
        Read(Enemy(440, 14));

        Assert.Equal([Cue.EnemyGaveUp], cues.Played.Select(p => p.Cue));
        Assert.Empty(said.Said);
    }

    [Theory]
    // States 3 and 4 run a chase, but enemies also sit in them thousands of units away (first read at 3000 to 5800 in
    // the 2026-11-29 to 12-01c logs), so on their own they aren't a notice.
    [InlineData(8, 3)]
    [InlineData(10, 4)]
    public void ApproachingOrNavigatingFromCalmIsNotNoticing(int calm, int moving)
    {
        Read(Enemy(500, calm));
        Read(Enemy(480, moving));

        Assert.Empty(cues.Played);
    }

    [Theory]
    // In the logs, 15 of 16 moves from 3 or 4 into 5 or 6 came from an enemy first read in 3 or 4, and 21 moves go back
    // from 5 or 6 into 3 or 4 mid-chase: that return is not giving up.
    [InlineData(4, 6)]
    [InlineData(3, 5)]
    public void AChaseFirstReadInApproachOrNaviDoesNotGiveUpWhenItReturnsThere(int moving, int attack)
    {
        Read(Enemy(500, moving));
        Read(Enemy(480, attack));
        Read(Enemy(460, moving));

        Assert.Empty(cues.Played);
    }

    [Fact]
    public void BackInItsPatrolItGaveUpWithASoundAndNoLine()
    {
        Read(Enemy(-500, Patrol));
        Read(Enemy(-400, EnemyAwareness.NoticedState));
        Read(Enemy(-300, 3));
        Read(Enemy(-350, Patrol, requested: Patrol));

        Assert.Equal([Cue.EnemyNoticed, Cue.EnemyGaveUp], cues.Played.Select(p => p.Cue));
        Assert.Equal(1, cues.Played[1].Pan, 6);
        Assert.Single(said.Said.Select(a => a.Text));
    }

    [Fact]
    public void NoticingAndGivingUpPlayTheirDesignedSoundsWhenTheSoundFilesHaveThem()
    {
        // #1085, #649: both cues play their set-1 files, enemy-noticed.wav and enemy-gave-up.wav.
        var designed = new EnemyAwareness(
            field, cues, said, () => now, () => on, samples: new NavSamples(NavSamplesTests.Shipped, () => true));
        foreach (var enemy in new[] { Enemy(-500, Patrol), Enemy(-400, EnemyAwareness.NoticedState), Enemy(-350, Patrol) })
        {
            field.Units = [enemy];
            now += EnemyAwareness.CheckIntervalMilliseconds;
            designed.Check();
        }

        Assert.Equal([Cue.EnemyNoticed, Cue.EnemyGaveUp], cues.Played.Select(p => p.Cue));
        Assert.Equal([NavSamples.EnemyNoticedFileName, NavSamples.EnemyGaveUpFileName], cues.Samples);
    }

    [Theory]
    // By ear 2026-12-01d: n=45 left a chase through 4->14, 14->38, 38->15, never back in a calm state, then came back
    // with 15->5. In every log, 14 follows 3, 4 or 6 and leads only into 38, and 15 follows only 38.
    [InlineData(14)]
    [InlineData(15)]
    public void LosingYouEndsTheChaseOnceAndALaterAttackStartsAnother(int lost)
    {
        Read(Enemy(500, Patrol));
        Read(Enemy(480, 5));
        Read(Enemy(460, 4));
        Read(Enemy(440, lost));
        Read(Enemy(430, 38));
        Read(Enemy(420, 15));
        Read(Enemy(400, 5));
        Read(Enemy(380, 4));
        Read(Enemy(360, 14));

        Assert.Equal([Cue.EnemyGaveUp, Cue.EnemyGaveUp], cues.Played.Select(p => p.Cue));
    }

    [Fact]
    public void TurningOrWarpingMidChaseIsNotGivingUp()
    {
        // 38 goes back into 4, 6 or 31 and 23 back into 4, 5 or 6 mid-chase in the logs.
        Read(Enemy(500, Patrol));
        Read(Enemy(480, EnemyAwareness.NoticedState));
        Read(Enemy(460, 38));
        Read(Enemy(440, 4));
        Read(Enemy(430, 23));
        Read(Enemy(420, 6));

        Assert.Equal([Cue.EnemyNoticed], cues.Played.Select(p => p.Cue));
    }

    [Theory]
    // 2026-11-29b, n=230: -->4, 4->38, 38->6, 6->4, 4->38. 38 and 23 aren't calm states to give up into.
    [InlineData(38)]
    [InlineData(23)]
    public void AChaseThatTurnedOrWarpedBeforeNoticingDoesNotGiveUpWhenItDoesSoAgain(int between)
    {
        Read(Enemy(500, 4));
        Read(Enemy(480, between));
        Read(Enemy(460, 6));
        Read(Enemy(440, 4));
        Read(Enemy(420, between));

        Assert.Empty(cues.Played);
    }

    [Fact]
    public void ChasingThroughOtherStatesIsNotGivingUp()
    {
        Read(Enemy(500, Patrol));
        Read(Enemy(500, EnemyAwareness.NoticedState));
        Read(Enemy(400, 3));
        Read(Enemy(300, 5));
        Read(Enemy(250, 6));

        Assert.Equal([Cue.EnemyNoticed], cues.Played.Select(p => p.Cue));
    }

    [Fact]
    public void EachEnemyThatNoticesPlaysTheSoundButTheVoiceComesOncePerChase()
    {
        Read(Enemy(500, Patrol), Enemy(-500, Patrol), Enemy(5000, Patrol));
        Read(Enemy(480, EnemyAwareness.NoticedState), Enemy(-500, Patrol), Enemy(5000, Patrol));
        Read(Enemy(460, EnemyAwareness.NoticedState), Enemy(-480, EnemyAwareness.NoticedState), Enemy(5000, Patrol));

        Assert.Equal([Cue.EnemyNoticed, Cue.EnemyNoticed], cues.Played.Select(p => p.Cue));
        Assert.Single(said.Said);

        // Everyone gives up; the next notice is a new chase, with sound and voice again.
        Read(Enemy(460, Patrol), Enemy(-480, Patrol), Enemy(5000, Patrol));
        Read(Enemy(460, Patrol), Enemy(-480, Patrol), Enemy(5000, EnemyAwareness.NoticedState));

        Assert.Equal(
            [Cue.EnemyNoticed, Cue.EnemyNoticed, Cue.EnemyGaveUp, Cue.EnemyGaveUp, Cue.EnemyNoticed],
            cues.Played.Select(p => p.Cue));
        Assert.Equal(2, said.Said.Count);
    }

    [Fact]
    public void OneEnemyLosingYouWhileAnotherChasesKeepsTheChaseGoing()
    {
        Read(Enemy(500, Patrol), Enemy(-500, Patrol));
        Read(Enemy(480, EnemyAwareness.NoticedState), Enemy(-500, Patrol));
        Read(Enemy(460, Patrol), Enemy(-500, EnemyAwareness.NoticedState));

        Assert.Equal([Cue.EnemyNoticed, Cue.EnemyGaveUp, Cue.EnemyNoticed], cues.Played.Select(p => p.Cue));
        Assert.Single(said.Said);
    }

    [Fact]
    public void AChaseForgottenAfterALongPauseDoesNotSilenceTheNextNoticesVoice()
    {
        Read(Enemy(500, Patrol), Enemy(-5000, Patrol));
        Read(Enemy(480, EnemyAwareness.NoticedState), Enemy(-5000, Patrol));
        now += EnemyAwareness.ForgetMilliseconds;
        Read(Enemy(9000, Patrol), Enemy(-5000, EnemyAwareness.NoticedState));

        Assert.Equal(2, said.Said.Count);
    }

    [Fact]
    public void TwoEnemiesAreFollowedApartByWhereTheyStand()
    {
        Read(Enemy(500, Patrol), Enemy(-500, Patrol));
        Read(Enemy(-480, EnemyAwareness.NoticedState), Enemy(520, Patrol));
        Read(Enemy(-460, Patrol), Enemy(540, Patrol));

        Assert.Equal([(Cue.EnemyNoticed, 1.0), (Cue.EnemyGaveUp, 1.0)],
            cues.Played.Select(p => (p.Cue, Math.Round(p.Pan, 6))));
    }

    [Fact]
    public void ReadsAreThrottledAndEachStateChangeIsLogged()
    {
        Read(Enemy(500, Patrol));
        field.Units = [Enemy(500, EnemyAwareness.NoticedState)];
        now += EnemyAwareness.CheckIntervalMilliseconds - 1;
        awareness.Check();
        Assert.Empty(cues.Played);
        now += 1;
        awareness.Check();
        Read(Enemy(500, EnemyAwareness.NoticedState));

        Assert.Single(cues.Played);
        Assert.Equal(2, logged.Count);
        Assert.StartsWith("enemy ai n=1 state=-->8 requested=- calm=- noticed=0 ", logged[0], StringComparison.Ordinal);
        Assert.StartsWith("enemy ai n=1 state=8->30 requested=- calm=8 noticed=0 ", logged[1], StringComparison.Ordinal);
    }

    [Fact]
    public void NothingWhenOffOutOfFreeRoamOrWithNoStateRead()
    {
        on = false;
        Read(Enemy(500, Patrol));
        Read(Enemy(500, EnemyAwareness.NoticedState));
        on = true;
        field.Roaming = false;
        Read(Enemy(500, Patrol));
        Read(Enemy(500, EnemyAwareness.NoticedState));
        field.Roaming = true;
        Read(Enemy(500, null));
        Read(Enemy(500, null));

        Assert.Empty(cues.Played);
        Assert.Empty(said.Said.Select(a => a.Text));
    }

    [Fact]
    public void TheKeysAndButtonsPassThroughAndTheKeysCheck()
    {
        field.Units = [Enemy(500, EnemyAwareness.NoticedState)];
        now += EnemyAwareness.CheckIntervalMilliseconds;

        Assert.Equal([0x4e], awareness.Keys([0x4e]));
        Assert.Equal(5, awareness.Pad(0, 5, made: true));
        Assert.Single(cues.Played);
    }

    private sealed class PlayedCues : ICuePlayer
    {
        public List<(Cue Cue, double Pan)> Played { get; } = [];

        public void Play(Cue cue) => Played.Add((cue, 0));

        public void Play(Cue cue, double pan) => Played.Add((cue, pan));

        public List<bool> Shaded { get; } = [];

        public void Play(Cue cue, double pan, bool headShadow)
        {
            Shaded.Add(headShadow);
            Play(cue, pan);
        }

        public List<string?> Samples { get; } = [];

        public void Play(Cue cue, double pan, bool headShadow, CueSample? sample)
        {
            Samples.Add(sample?.Name);
            Play(cue, pan, headShadow);
        }

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }
}
