using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The Squad Battle cue (#1583): one cue, its own and not the strike bell, when a live field enemy comes within
/// the engage reach on any side, none while it stays there, one again only after it has left; nothing too far,
/// defeated, off or out of free roam.</summary>
[Trait("Category", "Unit")]
public sealed class SquadBattleCueTests
{
    private readonly NavField field = new();
    private readonly CueLog cues = new();
    private bool on = true;
    private double reach = SquadBattleCue.ReachSlider.Default;
    private long now = 1000;
    private readonly SquadBattleCue cue;

    public SquadBattleCueTests() => cue = new SquadBattleCue(field, cues, () => now, () => on, () => reach);

    // The player stands at the origin facing +z (heading 0); an enemy at (0, -z) is behind.
    private void Read(params FieldUnit[] enemies)
    {
        field.Units = enemies;
        now += SquadBattleCue.CheckIntervalMilliseconds;
        cue.Check();
    }

    private static FieldUnit Enemy(float x, float z, int? hp = 500) => new(FieldKind.Enemy, x, 0, z, Hp: hp);

    [Fact]
    public void AnEnemyComingIntoEngageReachPlaysItsOwnCueOnceNotTheStrikeBell()
    {
        Read(Enemy(0, 900));
        Read(Enemy(0, (float)reach - 10));
        Read(Enemy(0, 100));

        var (played, _) = Assert.Single(cues.Played);
        Assert.Equal(Cue.SquadBattleInReach, played);
        Assert.NotEqual(Cue.StrikeInReach, played);
        Assert.NotEqual(CueCatalogue.For(Cue.StrikeInReach).Steps, CueCatalogue.For(Cue.SquadBattleInReach).Steps);
    }

    [Fact]
    public void AnEnemyBehindOrBesideCountsTheEngageNeedsNoFacing()
    {
        Read(Enemy(0, -300));
        Read(Enemy(0, 900));
        Read(Enemy(300, 0));

        Assert.Equal(2, cues.Played.Count);
        Assert.True(cues.Played[1].Pan < 0 || cues.Played[1].Pan > 0, "a side enemy is panned");
    }

    [Fact]
    public void StayingNearTheEdgeDoesNotRepeatItAndLeavingThenComingBackDoes()
    {
        Read(Enemy(0, 300));
        Read(Enemy(0, (float)(reach + (SquadBattleCue.LeaveSlack / 2))));
        Read(Enemy(0, 300));
        Read(Enemy(0, (float)(reach + SquadBattleCue.LeaveSlack + 10)));
        Read(Enemy(0, 300));

        Assert.Equal(2, cues.Played.Count);
    }

    [Fact]
    public void TheReachIsTheSettingsNotAFixedDistance()
    {
        reach = 200;
        Read(Enemy(0, 300));
        Assert.Empty(cues.Played);
        reach = 400;
        Read(Enemy(0, 300));

        Assert.Single(cues.Played);
        Assert.Equal(400, SquadBattleCue.ReachSlider.From(ModSettings.Defaults));
    }

    [Fact]
    public void DefeatedFarOffOrOffPlaysNothing()
    {
        Read(Enemy(0, 100, hp: 0));
        Read(Enemy(0, 2000));
        on = false;
        Read(Enemy(0, 100));

        Assert.Empty(cues.Played);
    }

    [Fact]
    public void OnlyALevelEnemyCountsAndTheNearestGivesTheSide()
    {
        Read(new FieldUnit(FieldKind.Person, 0, 0, 100), new FieldUnit(FieldKind.Pickup, 0, 0, 100));
        Read(new FieldUnit(FieldKind.Enemy, 0, (float)SquadBattleCue.HeightReach + 10, 100, Hp: 500));
        Assert.Empty(cues.Played);

        // The nearer enemy is on the left (+x), the farther on the right.
        Read(Enemy(-300, 0), Enemy(150, 0));

        var (_, pan) = Assert.Single(cues.Played);
        Assert.True(pan < 0 == (CameraFrame.Pan(CameraFrame.Bearing(field.Pose!.Value, 150, 0)) < 0));
        Assert.NotEqual(CameraFrame.Pan(CameraFrame.Bearing(field.Pose!.Value, -300, 0)), pan);
    }

    [Fact]
    public void OutOfFreeRoamPlaysNothing()
    {
        field.Roaming = false;
        Read(Enemy(0, 100));

        Assert.Empty(cues.Played);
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
