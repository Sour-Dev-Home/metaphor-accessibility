using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>The strike-in-reach cue (#186): one cue when a live field enemy comes within the strike's reach in front of
/// the player, none while it stays there, one again only after it has left; nothing behind, too far, defeated, off or
/// out of free roam.</summary>
[Trait("Category", "Unit")]
public sealed class StrikeReachTests
{
    private readonly NavField field = new();
    private readonly CueLog cues = new();
    private bool on = true;
    private long now = 1000;
    private readonly StrikeReach reach;

    public StrikeReachTests() => reach = new StrikeReach(field, cues, () => now, () => on);

    // The player stands at the origin facing +z (heading 0), so an enemy at (0, z) is straight ahead; +x is on the left.
    private void Read(params FieldUnit[] enemies)
    {
        field.Units = enemies;
        now += StrikeReach.CheckIntervalMilliseconds;
        reach.Check();
    }

    private static FieldUnit Enemy(float x, float z, int? hp = 500) => new(FieldKind.Enemy, x, 0, z, Hp: hp);

    private static FieldUnit Ahead(double distance, int? hp = 500) => Enemy(0, (float)distance, hp);

    [Fact]
    public void AnEnemyComingIntoReachAheadPlaysTheCueOnce()
    {
        Read(Ahead(900));
        Read(Ahead(600));
        Read(Ahead(StrikeReach.ReachDistance - 10));

        var (cue, pan) = Assert.Single(cues.Played);
        Assert.Equal(Cue.StrikeInReach, cue);
        Assert.Equal(0, pan, 6);
    }

    [Fact]
    public void StayingInReachDoesNotRepeatIt()
    {
        Read(Ahead(350));
        Read(Ahead(300));
        Read(Ahead(200));
        Read(Ahead(StrikeReach.ReachDistance + (StrikeReach.LeaveSlack / 2)));
        Read(Ahead(250));

        Assert.Single(cues.Played);
    }

    [Fact]
    public void LeavingReachThenComingBackPlaysItAgain()
    {
        Read(Ahead(300));
        Read(Ahead(StrikeReach.ReachDistance + StrikeReach.LeaveSlack + 10));
        Read(Ahead(300));

        Assert.Equal([Cue.StrikeInReach, Cue.StrikeInReach], cues.Played.Select(p => p.Cue));
    }

    [Fact]
    public void TurningAwayLeavesReachAndFacingItAgainEnters()
    {
        // The strike swings where the character faces: an enemy off to the side isn't lined up.
        Read(Ahead(300));
        field.Pose = new(0, 0, 0, Math.PI / 2, CameraHeading: 0);
        Read(Ahead(300));
        field.Pose = new(0, 0, 0, 0, CameraHeading: 0);
        Read(Ahead(300));

        Assert.Equal(2, cues.Played.Count);
    }

    [Theory]
    [InlineData(300, 0)]
    [InlineData(0, -300)]
    public void AnEnemyBesideOrBehindIsNotInReach(float x, float z)
    {
        Read(Enemy(x, z));

        Assert.Empty(cues.Played);
    }

    [Fact]
    public void AnEnemyJustOffCentreWithinTheAngleIsInReachFromItsSide()
    {
        var angle = StrikeReach.FacingReach - 0.05;
        Read(Enemy((float)(300 * Math.Sin(angle)), (float)(300 * Math.Cos(angle))));

        var (_, pan) = Assert.Single(cues.Played);
        Assert.True(pan < 0, $"pan {pan}: an enemy on the left plays from the left");
    }

    [Fact]
    public void AnEnemyFarAboveOrBelowIsNotInReach()
    {
        Read(new FieldUnit(FieldKind.Enemy, 0, 1200, 300, Hp: 500));

        Assert.Empty(cues.Played);
    }

    [Fact]
    public void ADefeatedEnemyIsNotInReachButOneWithItsHpUnreadIs()
    {
        Read(Ahead(300, hp: 0));
        Assert.Empty(cues.Played);

        Read(Ahead(300, hp: null));
        Assert.Single(cues.Played);
    }

    [Fact]
    public void OnlyEnemiesCount()
    {
        Read(new FieldUnit(FieldKind.Person, 0, 0, 300));

        Assert.Empty(cues.Played);
    }

    [Fact]
    public void NothingWhenOffAndAnEnemyAlreadyInReachWhenTurnedOnPlaysOnce()
    {
        on = false;
        Read(Ahead(300));
        Assert.Empty(cues.Played);

        on = true;
        Read(Ahead(300));
        Read(Ahead(300));
        Assert.Single(cues.Played);
    }

    [Fact]
    public void NothingOutOfFreeRoam()
    {
        field.Roaming = false;
        Read(Ahead(300));

        Assert.Empty(cues.Played);
    }

    [Fact]
    public void ChecksAtMostOncePerInterval()
    {
        field.Units = [Ahead(900)];
        reach.Check();
        field.Units = [Ahead(300)];
        reach.Check();
        Assert.Empty(cues.Played);

        now += StrikeReach.CheckIntervalMilliseconds;
        reach.Check();
        Assert.Single(cues.Played);
    }

    private sealed class CueLog : ICuePlayer
    {
        public List<(Cue Cue, double Pan)> Played { get; } = [];

        public void Play(Cue cue) => Played.Add((cue, 0));

        public void Play(Cue cue, double pan) => Played.Add((cue, pan));

        public void Hold(ToneChannel channel, HeldTone tone)
        {
        }

        public void Silence(ToneChannel channel)
        {
        }
    }
}
