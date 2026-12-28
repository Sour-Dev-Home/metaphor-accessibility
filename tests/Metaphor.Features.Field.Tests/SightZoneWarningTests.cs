using System.Numerics;
using Metaphor.Core;
using Metaphor.Core.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>The enemy drone (#693, #1704, #2487): every field enemy within range holds a steady drone from where it
/// stands, louder and throbbing on the same pitch once it can see the player; up to three at once, each on its own pitch;
/// nothing out of range, off or out of free roam.</summary>
[Trait("Category", "Unit")]
public sealed class SightZoneWarningTests
{
    // As logged on 2026-11-30: a small enemy sees 1700 units, 3π/8 either side of its facing. Here 1000, so an enemy
    // in range can stand outside its own sight's reach of the player.
    private const float Radius = 1000;
    private const float HalfAngle = 1.1781f;

    private static readonly ToneChannel[] Channels =
        [ToneChannel.SightZone, ToneChannel.SightZoneSecond, ToneChannel.SightZoneThird];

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

    private HeldTone?[] Drones() => [.. Channels.Select(cues.Now)];

    // An enemy at (x, z) facing along (fx, fz), patrolling (state 8) unless told otherwise.
    private static FieldUnit Enemy(
        float x, float z, float fx, float fz, int? state = 8, int? requested = null, float halfAngle = HalfAngle,
        int? hp = 130, bool stunned = false, string? id = null) =>
        new(FieldKind.Enemy, x, 0, z, Id: id, AiState: state, AiRequested: requested, Hp: hp, Stunned: stunned,
            Sight: new EnemySight(x, 0, z, fx, fz, Radius, halfAngle));

    // Straight ahead `distance` away, facing away from the player: it can't see them.
    private static FieldUnit Unaware(float distance, string? id = null) => Enemy(0, distance, 0, 1, id: id);

    // Straight ahead `distance` away, facing the player.
    private static FieldUnit Watching(float distance) => Enemy(0, distance, 0, -1);

    [Fact]
    public void AnUnawareNearbyEnemyHoldsASteadyDroneFromWhereItStands()
    {
        var tone = Read(Unaware(800))!.Value;

        Assert.Equal(0, tone.Pan, 6);
        Assert.True(tone.Loops);
        Assert.Equal(0, tone.ThrobHertz);
        Assert.InRange(tone.Volume, EnemyDrone.FarVolume, EnemyDrone.NearVolume);
        Assert.True(tone.GlideMilliseconds >= SightZoneWarning.CheckIntervalMilliseconds / 2);

        // On the left, facing further left: still unaware, heard from the left.
        Assert.True(Read(Enemy(800, 0, 1, 0))!.Value.Pan < -0.9);
    }

    // The maintainer, 2026-12-28: louder and throbbing when seen, and never higher, which is grating.
    [Fact]
    public void AnEnemyThatSeesThePlayerGetsLouderAndThrobsAtTheSamePitch()
    {
        var quiet = Read(Unaware(800, "a"))!.Value;
        var seen = Read(Watching(800) with { Id = "a" })!.Value;

        Assert.Equal(EnemyDrone.SeenVolume, seen.Volume);
        Assert.True(seen.Volume > EnemyDrone.NearVolume);
        Assert.Equal(EnemyDrone.ThrobHertz, seen.ThrobHertz);
        Assert.Equal(quiet.Pitch, seen.Pitch);
        Assert.Equal(quiet.Hertz, seen.Hertz);
        // The same loop goes on: a new sample would start over.
        Assert.Same(quiet.Sample, seen.Sample);
    }

    [Fact]
    public void ThreeEnemiesEachHoldTheirOwnPitch()
    {
        Read(Unaware(200, "a"), Unaware(400, "b"), Unaware(600, "c"));

        Assert.Equal(EnemyDrone.PitchRatios, Drones().Select(drone => drone!.Value.Pitch));
    }

    // The mod reads no id for an enemy, so a walking one is a new place at every check; keyed by its place, as before
    // #2487, two walking past each other swapped slots, and so pitches.
    [Fact]
    public void WalkingEnemiesWithNoIdKeepTheirSlotsAsTheyPassEachOther()
    {
        Read(Enemy(600, 1000, 0, 1), Enemy(-600, 700, 0, 1));
        var pans = Drones().Take(2).Select(drone => Math.Sign(drone!.Value.Pan)).ToArray();
        Assert.Equal(1, pans[0]);
        Assert.Equal(-1, pans[1]);

        // The left one comes nearer, the right one goes off, past each other in distance.
        for (var step = 1; step <= 10; step++)
        {
            Read(Enemy(600, 1000 - (step * 80), 0, 1), Enemy(-600, 700 + (step * 80), 0, 1));
            Assert.Equal(pans, Drones().Take(2).Select(drone => Math.Sign(drone!.Value.Pan)));
        }
        Assert.DoesNotContain(cues.Calls, call => call.Tone is null);
    }

    [Fact]
    public void FollowMatchesTheClosestPairsOnceAndDropsOneTooFarOff()
    {
        FieldUnit?[] last = [Unaware(100), null, Unaware(300)];

        Assert.Equal([1, -1, 0], SightZoneWarning.Follow(last, [Unaware(280), Unaware(120), Unaware(2000)]));
        Assert.Equal([-1, -1, 0], SightZoneWarning.Follow(last, [Unaware(301)]));
        Assert.Equal([-1, -1, -1], SightZoneWarning.Follow(last, [Unaware(900)]));
        // Two in a line, both moving more than half the way to the next: neither takes the other's place.
        Assert.Equal([0, 1], SightZoneWarning.Follow([Unaware(100), Unaware(200)], [Unaware(160), Unaware(260)]));
        Assert.Equal([1, 0], SightZoneWarning.Follow([Unaware(200), Unaware(100)], [Unaware(250), Unaware(350)]));
        // By id wherever one is given, never by place.
        Assert.Equal([1], SightZoneWarning.Follow([Unaware(100, "a")], [Unaware(100, "b"), Unaware(2000, "a")]));
    }

    [Fact]
    public void AFourthEnemyBarelyNearerDoesNotTakeAPlace()
    {
        Read(Unaware(200, "a"), Unaware(400, "b"), Unaware(600, "c"), Unaware(620, "d"));
        Read(Unaware(200, "a"), Unaware(400, "b"), Unaware(600, "c"), Unaware(580, "d"));
        Assert.Equal(SightZoneWarning.Volume(600, false), Drones()[2]!.Value.Volume);

        Read(Unaware(200, "a"), Unaware(400, "b"), Unaware(600, "c"), Unaware(300, "d"));
        Assert.Equal(SightZoneWarning.Volume(300, false), Drones()[2]!.Value.Volume);
    }

    [Fact]
    public void NearerAnUnawareEnemyIsLouder() =>
        Assert.True(Read(Unaware(200))!.Value.Volume > Read(Unaware(1400))!.Value.Volume);

    [Fact]
    public void AnEnemyTwentyNineStepsAwaySounds()
    {
        // #2458: it reaches the 30 steps the sonar's hiss did.
        Assert.Equal(30 * Nearby.UnitsPerStep, SightZoneWarning.Range);
        Assert.NotNull(Read(Unaware(29 * (float)Nearby.UnitsPerStep)));
        Assert.Null(Read(Unaware(31 * (float)Nearby.UnitsPerStep)));
    }

    [Fact]
    public void OutOfRangeIsSilent()
    {
        Assert.Null(Read(Unaware((float)SightZoneWarning.Range + 50)));

        Read(Unaware(500));
        Assert.Null(Read(Watching((float)SightZoneWarning.Range + 50)));
    }

    [Fact]
    public void InRangeButOutsideItsSightReachItStaysQuiet() =>
        // Facing the player, 1400 away: its sight reaches 1000, so the player is outside it.
        Assert.Equal(0, Read(Watching(1400))!.Value.ThrobHertz);

    [Fact]
    public void AZoneThatSeesAllRoundSeesBehindToo() =>
        Assert.Equal(EnemyDrone.SeenVolume, Read(Enemy(0, 300, 0, 1, halfAngle: MathF.PI))!.Value.Volume);

    [Theory]
    [InlineData(30, null)]
    [InlineData(31, null)]
    [InlineData(8, 30)]
    [InlineData(8, 31)]
    // #649, 2026-12-01c: a chase that starts straight in state 5 (attack) or 6 (attack wait), never 30 or 31.
    [InlineData(5, null)]
    [InlineData(6, null)]
    [InlineData(11, 5)]
    public void OnceItHasNoticedItSeesThePlayerWhereverItFaces(int state, int? requested)
    {
        Assert.NotEqual(EnemyDrone.SeenVolume, Read(Enemy(0, 200, 0, 1))!.Value.Volume);

        Assert.Equal(EnemyDrone.SeenVolume, Read(Enemy(0, 200, 0, 1, state, requested))!.Value.Volume);
    }

    [Fact]
    public void AStunnedEnemyNeverSeesAndADefeatedOneIsSilent()
    {
        Assert.NotEqual(EnemyDrone.SeenVolume, Read(Enemy(0, 300, 0, -1, stunned: true))!.Value.Volume);
        Assert.NotEqual(
            EnemyDrone.SeenVolume,
            Read(Enemy(0, 300, 0, -1, state: SightZoneWarning.NoticedState, stunned: true))!.Value.Volume);
        Assert.Null(Read(Enemy(0, 300, 0, -1, hp: 0)));
    }

    [Fact]
    public void AnEnemyWithNoStateOrSightStillSoundsSteadily()
    {
        Assert.Equal(0, Read(Unaware(500) with { AiState = null })!.Value.ThrobHertz);
        Assert.Equal(0, Read(new FieldUnit(FieldKind.Enemy, 0, 0, 500, Hp: 130))!.Value.ThrobHertz);
    }

    [Fact]
    public void AtMostThreeSoundTheNearestAndThoseThatSeeFirst()
    {
        // Four unaware enemies: the three nearest sound, the farthest doesn't.
        Read(Unaware(1300, "far"), Unaware(200, "a"), Unaware(400, "b"), Unaware(600, "c"));
        var drones = Drones();
        Assert.All(drones, drone => Assert.NotNull(drone));
        Assert.DoesNotContain(drones, drone => drone!.Value.Volume == SightZoneWarning.Volume(1300, false));
        Assert.Equal(SightZoneWarning.Slots, Channels.Length);

        // The far one turns to watch the player from inside its sight's reach: it takes a slot from the farthest.
        Read(Enemy(0, 900, 0, -1, id: "far"), Unaware(200, "a"), Unaware(400, "b"), Unaware(600, "c"));
        Assert.Contains(Drones(), drone => drone!.Value.Volume == EnemyDrone.SeenVolume);
        Assert.DoesNotContain(Drones(), drone => drone!.Value.Volume == SightZoneWarning.Volume(600, false));
    }

    [Fact]
    public void AnEnemyKeepsItsSlotWhileItStaysChosen()
    {
        Read(Unaware(200, "a"), Unaware(400, "b"));
        var heldBefore = cues.Calls.Count;

        // Nothing changed: no new hold restarts the rhythm.
        Read(Unaware(200, "a"), Unaware(400, "b"));
        Assert.Equal(heldBefore, cues.Calls.Count);

        // "a" leaves: only its slot goes quiet; "b" stays on its own.
        Read(Unaware(400, "b"));
        Assert.Null(cues.Now(ToneChannel.SightZone));
        Assert.NotNull(cues.Now(ToneChannel.SightZoneSecond));
    }

    [Fact]
    public void WithTheHrtfOnItTakesTheHrtfFromTheEnemysBearing()
    {
        // #834: off, the tone is panned as before; on, it carries the bearing for the HRTF.
        Assert.False(Read(Enemy(800, 0, 1, 0))!.Value.Hrtf);
        var hrtf = false;
        var spatial = new SightZoneWarning(field, cues, () => now, () => on, hrtf: () => hrtf);
        hrtf = true;
        field.Units = [Enemy(800, 0, 1, 0)];
        now += SightZoneWarning.CheckIntervalMilliseconds;
        spatial.Check();
        var tone = cues.Now(ToneChannel.SightZone)!.Value;

        Assert.True(tone.Hrtf);
        Assert.Equal(Math.PI / 2, tone.Bearing, 3);
    }

    [Fact]
    public void OffOrOutOfFreeRoamIsSilent()
    {
        Read(Unaware(500, "a"), Unaware(700, "b"));
        on = false;
        Read(Unaware(500, "a"), Unaware(700, "b"));
        Assert.All(Drones(), drone => Assert.Null(drone));

        on = true;
        Assert.NotNull(Read(Unaware(500)));
        field.Roaming = false;
        Assert.Null(Read(Unaware(500)));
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

    // By ear 2026-12-04: a zone on another floor sounded. The reach is field.sightZoneHeight, read on each check.
    [Fact]
    public void AnEnemyPastTheHeightLimitIsSilentAndTheLimitIsTheSetting()
    {
        var height = 300;
        var limited = new SightZoneWarning(field, cues, () => now, () => on, height: () => height);
        field.Units = [Watching(500) with { Y = -200 }];

        now += SightZoneWarning.CheckIntervalMilliseconds;
        limited.Check();
        Assert.NotNull(cues.Now(ToneChannel.SightZone));

        height = 150;
        now += SightZoneWarning.CheckIntervalMilliseconds;
        limited.Check();
        Assert.Null(cues.Now(ToneChannel.SightZone));
        Assert.Equal(300, SightZoneWarning.Height.Default);
    }

    // By ear 2026-12-04: the zone sounded through walls. The wall tones' navmesh probe along the line to the enemy
    // finds a wall well short of it: it can't see the player, so it sounds steadily; a wall only past it, or no mesh
    // loaded yet: it sees them.
    [Theory]
    [InlineData(500f, false)]
    [InlineData(5000f, true)]
    [InlineData(null, true)]
    // Within the slack of the enemy (700 away): the strip along a wall the mesh leaves out, not a wall between.
    [InlineData(650f, true)]
    [InlineData(550f, false)]
    public void AWallBetweenThePlayerAndTheEnemyStopsItSeeing(float? wall, bool sees)
    {
        var probes = new List<(Vector3 From, Vector2 Heading, float Max)>();
        NavEdges Walls(float at) => new((from, heading, max) =>
        {
            probes.Add((from, heading, max));
            return Math.Min(at, max);
        }, _ => null);
        var walled = new SightZoneWarning(
            field, cues, () => now, () => on, walls: map => wall is { } at && map == field.Map ? Walls(at) : null);
        field.Units = [Watching(700)];

        now += SightZoneWarning.CheckIntervalMilliseconds;
        walled.Check();

        Assert.Equal(sees, cues.Now(ToneChannel.SightZone)!.Value.Volume == EnemyDrone.SeenVolume);
        if (wall is not null)
        {
            // From the player, toward the enemy ahead (+z), as far as the enemy.
            var probe = Assert.Single(probes);
            Assert.Equal(Vector3.Zero, probe.From);
            Assert.True(probe.Heading.Y > 0 && Math.Abs(probe.Heading.X) < 1e-6);
            Assert.Equal(700, probe.Max, 1);
        }
    }

    [Fact]
    public void AReadThatThrowsSilencesIt()
    {
        Assert.NotNull(Read(Unaware(500)));
        field.Units = null!;
        now += SightZoneWarning.CheckIntervalMilliseconds;
        warning.Check();

        Assert.Null(cues.Now(ToneChannel.SightZone));
    }

    [Fact]
    public void AnEnemyThatSeesThePlayerFromTwentyFiveStepsOutranksThreeNearerOnes()
    {
        // #2458: one that sees you still takes a place first, across the whole wider range.
        var far = 25 * (float)Nearby.UnitsPerStep;
        Read(Unaware(200, "a"), Unaware(400, "b"), Unaware(600, "c"), Unaware(far, "far"));
        Assert.DoesNotContain(Drones(), drone => drone?.Volume == EnemyDrone.SeenVolume);

        Read(Unaware(200, "a"), Unaware(400, "b"), Unaware(600, "c"),
            Enemy(0, far, 0, 1, state: SightZoneWarning.NoticedState, id: "far"));

        Assert.Contains(Drones(), drone => drone?.Volume == EnemyDrone.SeenVolume);
        Assert.DoesNotContain(Drones(), drone => drone?.Volume == SightZoneWarning.Volume(600, false));
    }
}
