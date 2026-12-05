using System.Numerics;
using Metaphor.Core;
using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sight-zone warning (#693): a held sound from an awake, unaware field enemy whose sight the player is
/// near the edge of or inside, louder nearer the edge; nothing far off, behind it, once it has noticed, off or out of
/// free roam.</summary>
[Trait("Category", "Unit")]
public sealed class SightZoneWarningTests
{
    // As logged on 2026-11-30: a small enemy sees 1700 units, 3π/8 either side of its facing.
    private const float Radius = 1700;
    private const float HalfAngle = 1.1781f;

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private bool on = true;
    private long now = 1000;
    private readonly SightZoneWarning warning;

    public SightZoneWarningTests() => warning = new SightZoneWarning(field, cues, () => now, () => on);

    // The player stands at the origin facing +z, camera too, so +z is ahead and +x on the left.
    private HeldTone? Read(params FieldUnit[] enemies)
    {
        field.Units = enemies;
        now += SightZoneWarning.CheckIntervalMilliseconds;
        warning.Check();
        return cues.Now(ToneChannel.SightZone);
    }

    // An enemy at (x, z) facing along (fx, fz), patrolling (state 8) unless told otherwise.
    private static FieldUnit Enemy(
        float x, float z, float fx, float fz, int? state = 8, int? requested = null, float halfAngle = HalfAngle,
        int? hp = 130, bool stunned = false) =>
        new(FieldKind.Enemy, x, 0, z, AiState: state, AiRequested: requested, Hp: hp, Stunned: stunned,
            Sight: new EnemySight(x, 0, z, fx, fz, Radius, halfAngle));

    // Straight ahead, facing the player, its sight's edge `gap` units short of the player.
    private static FieldUnit Facing(double gap, int? state = 8, int? requested = null) =>
        Enemy(0, Radius + (float)gap, 0, -1, state, requested);

    [Fact]
    public void NearTheEdgeOfItsSightPlaysFromItsSide()
    {
        var tone = Read(Facing(200))!.Value;

        Assert.Equal(0, tone.Pan, 6);
        Assert.InRange(tone.Volume, SightZoneWarning.FarVolume + 1, SightZoneWarning.EdgeVolume - 1);
        Assert.True(tone.Loops);

        // On the left, facing +x's way back toward the player: from the left.
        Assert.True(Read(Enemy(Radius + 200, 0, -1, 0))!.Value.Pan < -0.9);
    }

    [Fact]
    public void WithTheHrtfOnItTakesTheHrtfFromTheEnemysBearing()
    {
        // #834: off, the tone is panned as before; on, it carries the bearing for the HRTF.
        Assert.False(Read(Enemy(Radius + 200, 0, -1, 0))!.Value.Hrtf);
        var hrtf = false;
        var spatial = new SightZoneWarning(field, cues, () => now, () => on, hrtf: () => hrtf);
        hrtf = true;
        field.Units = [Enemy(Radius + 200, 0, -1, 0)];
        now += SightZoneWarning.CheckIntervalMilliseconds;
        spatial.Check();
        var tone = cues.Now(ToneChannel.SightZone)!.Value;

        Assert.True(tone.Hrtf);
        Assert.Equal(Math.PI / 2, tone.Bearing, 3);
    }

    [Fact]
    public void NearerTheEdgeIsLouder()
    {
        var far = Read(Facing(SightZoneWarning.Margin - 50))!.Value.Volume;
        var near = Read(Facing(50))!.Value.Volume;

        Assert.True(near > far, $"{near} should be louder than {far}");
    }

    [Fact]
    public void InsideItsSightButUnnoticedIsLoudest() =>
        Assert.Equal(SightZoneWarning.EdgeVolume, Read(Facing(-300))!.Value.Volume);

    [Fact]
    public void FarOutsideItsSightIsSilent()
    {
        Assert.Null(Read(Facing(SightZoneWarning.Margin + 50)));

        Read(Facing(100));
        Assert.Null(Read(Facing(SightZoneWarning.Margin + 50)));
    }

    [Fact]
    public void BehindItIsSilentEvenClose()
    {
        // 300 units ahead of the player, facing away: the player is right behind it.
        Assert.Null(Read(Enemy(0, 300, 0, 1)));
        // Square to its side, close: the cone's edge is 3π/8 off its facing, so the side is near it.
        Assert.NotNull(Read(Enemy(0, 300, 1, 0)));
    }

    [Fact]
    public void AZoneThatSeesAllRoundWarnsBehindToo() =>
        Assert.Equal(SightZoneWarning.EdgeVolume, Read(Enemy(0, 300, 0, 1, halfAngle: MathF.PI))!.Value.Volume);

    [Theory]
    [InlineData(30, null)]
    [InlineData(31, null)]
    [InlineData(8, 30)]
    [InlineData(8, 31)]
    // #649, 2026-12-01c: a chase that starts straight in state 5 (attack) or 6 (attack wait), never 30 or 31.
    [InlineData(5, null)]
    [InlineData(6, null)]
    [InlineData(11, 5)]
    public void OnceItHasNoticedItIsSilent(int state, int? requested)
    {
        Assert.NotNull(Read(Facing(-100)));

        Assert.Null(Read(Facing(-100, state, requested)));
    }

    [Fact]
    public void AnyEnemyThatHasNoticedSilencesTheWarningForTheChase() =>
        Assert.Null(Read(Facing(100), Enemy(-3000, 0, 1, 0, state: SightZoneWarning.NoticedState)));

    [Fact]
    public void AnEnemyWithItsStateUnreadDefeatedStunnedOrWithoutASightIsSilent()
    {
        Assert.Null(Read(Facing(-100, state: null)));
        Assert.Null(Read(Enemy(0, Radius - 100, 0, -1, hp: 0)));
        Assert.Null(Read(Enemy(0, Radius - 100, 0, -1, stunned: true)));
        Assert.Null(Read(new FieldUnit(FieldKind.Enemy, 0, 0, 500, AiState: 8, Hp: 130)));
    }

    [Fact]
    public void TheNearestEdgeWins()
    {
        // One near on the left, one inside its sight on the right: the one inside is heard.
        var tone = Read(Enemy(Radius + 400, 0, -1, 0), Enemy(-(Radius - 200), 0, 1, 0))!.Value;

        Assert.True(tone.Pan > 0.9);
        Assert.Equal(SightZoneWarning.EdgeVolume, tone.Volume);
    }

    [Fact]
    public void OffOrOutOfFreeRoamIsSilent()
    {
        Read(Facing(100));
        on = false;
        Assert.Null(Read(Facing(100)));

        on = true;
        Assert.NotNull(Read(Facing(100)));
        field.Roaming = false;
        Assert.Null(Read(Facing(100)));
    }

    [Theory]
    // Ahead of a sight at the origin facing +z, 1000 far, half-angle π/4.
    [InlineData(0, 500, 0)]
    [InlineData(0, 1200, 200)]
    [InlineData(1000, 0, 707.1068)]
    [InlineData(0, -300, 300)]
    // Past the edge ray's end at (707.1, 707.1).
    [InlineData(2000, 500, 1309.3762)]
    public void TheEdgeDistanceIsFromTheSector(double x, double z, double expected)
    {
        var sight = new EnemySight(0, 0, 0, 0, 1, 1000, (float)(Math.PI / 4));

        Assert.Equal(expected, SightZoneWarning.EdgeDistance(sight, x, z), 3);
    }

    [Theory]
    // The game compares cosines: 3π/2 sees as π/2 does, 2π or more all round (0x13eb400).
    [InlineData(1.1781, 1.1781)]
    [InlineData(Math.PI, Math.PI)]
    [InlineData(3 * Math.PI / 2, Math.PI / 2)]
    [InlineData(7, Math.PI)]
    public void TheHalfAngleIsTheOneTheGamesTestGives(double logged, double expected) =>
        Assert.Equal(expected, SightZoneWarning.HalfAngle(new EnemySight(0, 0, 0, 0, 1, 1000, (float)logged)), 4);

    [Fact]
    public void AnEnemyFarAboveOrBelowIsSilent() =>
        Assert.Null(Read(Enemy(0, Radius - 100, 0, -1) with { Y = (float)SightZoneWarning.HeightReach + 10 }));

    // By ear 2026-12-04: a zone on another floor sounded. The reach is field.sightZoneHeight, read on each check.
    [Fact]
    public void AnEnemyPastTheHeightLimitIsSilentAndTheLimitIsTheSetting()
    {
        var height = 300;
        var limited = new SightZoneWarning(field, cues, () => now, () => on, height: () => height);
        var below = Enemy(0, Radius - 100, 0, -1) with { Y = -200 };
        field.Units = [below];

        now += SightZoneWarning.CheckIntervalMilliseconds;
        limited.Check();
        Assert.NotNull(cues.Now(ToneChannel.SightZone));

        height = 150;
        now += SightZoneWarning.CheckIntervalMilliseconds;
        limited.Check();
        Assert.Null(cues.Now(ToneChannel.SightZone));
        Assert.Equal(300, SightZoneWarning.Height.Default);
    }

    // A walled enemy whose edge is nearer doesn't hide an open one farther off; one within the slack is never walled.
    [Fact]
    public void AWalledNearerEnemyLeavesTheOpenOneAndACloseOneIsNeverWalled()
    {
        // Walls only on the left (+x): the enemy there is walled, the one ahead is open.
        var walled = new SightZoneWarning(
            field, cues, () => now, () => on,
            walls: _ => new NavEdges((_, heading, max) => heading.X > 0.5f ? 10 : max, _ => null));
        field.Units = [Enemy(Radius - 300, 0, -1, 0), Facing(200)];

        now += SightZoneWarning.CheckIntervalMilliseconds;
        walled.Check();
        Assert.Equal(0, cues.Now(ToneChannel.SightZone)!.Value.Pan, 6);

        field.Units = [Enemy((float)SightZoneWarning.WallSlack - 10, 0, -1, 0)];
        now += SightZoneWarning.CheckIntervalMilliseconds;
        walled.Check();
        Assert.NotNull(cues.Now(ToneChannel.SightZone));
    }

    // By ear 2026-12-04: the zone sounded through walls. The wall tones' navmesh probe along the line to the enemy
    // finds a wall well short of it: silent; a wall only past it, or no mesh loaded yet: it sounds as before.
    [Theory]
    [InlineData(500f, false)]
    [InlineData(5000f, true)]
    [InlineData(null, true)]
    // Within the slack of the enemy (1400 away): the strip along a wall the mesh leaves out, not a wall between.
    [InlineData(1350f, true)]
    [InlineData(1250f, false)]
    public void AWallBetweenThePlayerAndTheEnemyBlocksIt(float? wall, bool heard)
    {
        var probes = new List<(Vector3 From, Vector2 Heading, float Max)>();
        NavEdges Walls(float at) => new((from, heading, max) =>
        {
            probes.Add((from, heading, max));
            return Math.Min(at, max);
        }, _ => null);
        var walled = new SightZoneWarning(
            field, cues, () => now, () => on, walls: map => wall is { } at && map == field.Map ? Walls(at) : null);
        field.Units = [Facing(-300)];

        now += SightZoneWarning.CheckIntervalMilliseconds;
        walled.Check();

        Assert.Equal(heard, cues.Now(ToneChannel.SightZone) is not null);
        if (wall is not null)
        {
            // From the player, toward the enemy ahead (+z), as far as the enemy.
            var probe = Assert.Single(probes);
            Assert.Equal(Vector3.Zero, probe.From);
            Assert.True(probe.Heading.Y > 0 && Math.Abs(probe.Heading.X) < 1e-6);
            Assert.Equal(Radius - 300, probe.Max, 1);
        }
    }

    [Fact]
    public void AReadThatThrowsSilencesIt()
    {
        Assert.NotNull(Read(Facing(100)));
        field.Units = null!;
        now += SightZoneWarning.CheckIntervalMilliseconds;
        warning.Check();

        Assert.Null(cues.Now(ToneChannel.SightZone));
    }
}
