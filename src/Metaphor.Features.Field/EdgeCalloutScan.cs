using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>What a field holds for the edge callouts (#2215, #2216): its fall, high and open ledges
/// (<see cref="FieldLedges"/>), its stairs (<see cref="FieldStairs"/>) and the game's own drops and jumps
/// (<see cref="FieldLinks.ForCrossings"/>: every drop, jump and dash jump of <c>data/fields/mechanisms.json</c>).
/// </summary>
public sealed record EdgePlaces(
    IReadOnlyList<LedgeLine> Ledges, IReadOnlyList<StairsRun> Stairs, IReadOnlyList<ActionCrossing> Crossings)
{
    /// <summary>A field with nothing to say.</summary>
    public static EdgePlaces None { get; } = new([], [], []);

    /// <summary>The shipped data of file <c>f_AAAA_BBB</c>.</summary>
    public static EdgePlaces For(int a, int b) =>
        new(FieldLedges.For(a, b), FieldStairs.For(a, b), FieldLinks.ForCrossings(a, b)?.Crossings ?? []);
}

/// <summary>One thing the edge callouts could tell: <paramref name="Key"/> names it in its field, so it is told once per
/// approach; <paramref name="Spots"/> are where it lies across the ground, which the player must leave to hear it again;
/// <paramref name="Distance"/> is how far across the ground the nearest of them is. With no <paramref name="Text"/> it
/// is marked told without a word: the stairs ends of a run the walker is on. <paramref name="Band"/> is a drop's ledge
/// band, for its rumble (#2288); null for a crossing or stairs.</summary>
public sealed record EdgeCallout(
    string Key, string? Text, float Distance, IReadOnlyList<Vector2> Spots, LedgeBand? Band = null);

/// <summary>Finds what lies ahead or beside a walker in a field's <see cref="EdgePlaces"/> (#2215, #2216), from made-up
/// or shipped data alike; it keeps no state.
/// <para>A <b>drop</b> is a fall, high or open ledge point within <see cref="Reach"/> on the walker's floor, at most
/// <see cref="AheadDegrees"/> off the way walked, with the walker on its inside walking toward its way out. A ledge
/// point within <see cref="FieldLedges.IntendedReach"/> of a usable drop or jump's spot is not a drop: the game's own
/// way down is said there instead, as a <b>crossing</b> ("Jump down ahead"), told apart from a drop by its word, which
/// is the beacon's (<see cref="Beacon.JumpDownText"/>); the ledge shares the crossing's key, so once one is said the
/// other waits for the walker to leave too. Which crossings count is <c>usable</c>'s: in the game, a crossing that waits
/// for a story flag counts only while <see cref="CrossingFlags"/> reads it set, which it does only with
/// <c>routeCrossings</c> on (the default). A crossing or a stairs end is said within <see cref="Reach"/>,
/// on the walker's floor, ahead or to a side but not behind. A stairs bottom is said only from below it and a top only
/// from above it, along the way up, and neither while walking off it over that end (<see cref="Leaving"/>), so walking
/// up or down the stairs never says the other end; on the run, both ends are marked told, so turning aside at an end
/// says nothing either.</para>
/// <para>The distances are the mod's own choices, to tune by ear [NEEDS VERIFICATION by ear] (#2215, #2216).</para>
/// </summary>
public static class EdgeCalloutScan
{
    /// <summary>How far across the ground a drop, crossing or stairs end is told from: three of the side paths' steps.
    /// </summary>
    public const float Reach = 300;

    /// <summary>The height difference within which a place is on the walker's floor: the navmesh agent's height in
    /// the released fields' edges files.</summary>
    public const float FloorHeight = 150;

    /// <summary>How far off the way walked a ledge point may lie and still be ahead.</summary>
    public const double AheadDegrees = 45;

    /// <summary>How far the way walked may turn from a ledge's way out and still walk toward it.</summary>
    public const double TowardDegrees = 60;

    /// <summary>Within this of the way walked a crossing or stairs end is "ahead"; beyond it, on a side.</summary>
    public const double StraightDegrees = 30;

    /// <summary>Beyond this off the way walked a crossing or stairs end is behind, and not told.</summary>
    public const double SideDegrees = 110;

    /// <summary>How far past a stairs end along the way up (or down) the walker may stand and still be off the run:
    /// one 20-unit cell.</summary>
    public const float OffRunUnits = 20;

    /// <summary>A walk this far along a run's way down from its bottom, or its way up from its top (the cosine of 60
    /// degrees), leaves that end, which is not said: walking up the stairs never says their top.</summary>
    public const float Leaving = 0.5f;

    /// <summary>How far across a side path's line a drop or crossing may lie and still be beside it (#2217): two
    /// steps, the mod's own [NEEDS VERIFICATION by ear].</summary>
    public const float BesideUnits = 200;

    /// <summary>How far along a side path from the walker's line a place must lie to be beside the path rather than on
    /// the corridor walked, whose drops the drop callouts say ahead (#2217): two of the side paths' samples, about half
    /// a corridor's walkable strip and a cell; the mod's own [NEEDS VERIFICATION by ear].</summary>
    public const float BranchStart = 100;

    /// <summary>What is said for a fall ledge.</summary>
    public const string DropText = "Drop ahead";

    /// <summary>What is said for a high ledge.</summary>
    public const string HighDropText = "High drop ahead";

    /// <summary>What is said for an open ledge: no floor was found below it, so it may be a map's border.</summary>
    public const string EdgeText = "Edge ahead";

    /// <summary>The ledge points' band words; with <paramref name="clock"/> "at 12 o'clock" for "ahead" (#2450).
    /// </summary>
    public static string DropWords(LedgeBand band, bool clock = false) => (band switch
    {
        LedgeBand.High => HighDropText,
        LedgeBand.Open => EdgeText,
        _ => DropText,
    }).Replace(" ahead", " " + Directions.Ahead(clock), StringComparison.Ordinal);

    /// <summary>A crossing's words, the beacon's for the same kind.</summary>
    public static string CrossingWords(CrossingKind kind) => kind switch
    {
        CrossingKind.JumpDown => "Jump down",
        CrossingKind.JumpUp => "Jump up",
        CrossingKind.AutoJump => "Jump on entry",
        _ => "Jump across",
    };

    /// <summary>"ahead", "on the left" or "on the right" for a <paramref name="bearing"/> off the way walked in
    /// radians (left positive, as <see cref="CameraFrame"/>), or with <paramref name="clock"/> "at 2 o'clock" (#2450);
    /// null behind.</summary>
    public static string? Side(double bearing, bool clock = false) =>
        Directions.Side(bearing, clock, StraightDegrees, SideDegrees);

    /// <summary>What <paramref name="places"/> hold for a walker at <paramref name="at"/> walking along
    /// <paramref name="walked"/> (x, z, any length), nearest first: drops and crossings when <paramref name="drops"/>,
    /// stairs when <paramref name="stairs"/>. A crossing counts only when <paramref name="usable"/> says its story flag
    /// (null for none) lets it be used.</summary>
    public static IReadOnlyList<EdgeCallout> Find(
        EdgePlaces places, Vector3 at, Vector2 walked, bool drops, bool stairs, Func<int?, bool> usable,
        bool clock = false)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(usable);
        var found = new List<EdgeCallout>();
        if (walked == Vector2.Zero)
        {
            return found;
        }
        var way = Vector2.Normalize(walked);
        var here = new Vector2(at.X, at.Z);
        if (drops)
        {
            var crossings = places.Crossings.Where(c => usable(c.Flag)).ToList();
            for (var i = 0; i < places.Crossings.Count; i++)
            {
                var crossing = places.Crossings[i];
                if (usable(crossing.Flag) && Beside(crossing.At) is { } side)
                {
                    found.Add(new(Key("crossing", i),
                        CrossingWords(crossing.Kind) + " " + side.Words, side.Distance, [Ground(crossing.At)]));
                }
            }
            for (var i = 0; i < places.Ledges.Count; i++)
            {
                var ledge = places.Ledges[i];
                if (Nearest(ledge, crossings) is { } distance)
                {
                    found.Add(new(LedgeKey(places, i, usable), DropWords(ledge.Band, clock), distance,
                        [.. ledge.Points.Select(Ground)], ledge.Band));
                }
            }
        }
        if (stairs)
        {
            for (var i = 0; i < places.Stairs.Count; i++)
            {
                var run = places.Stairs[i];
                var up = run.Up == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(run.Up);
                // Below the bottom, along the way up, and not walking down off it; above the top, past it, and not
                // walking up over it.
                var climbing = Vector2.Dot(way, up);
                var along = Vector2.Dot(here - Ground(run.Bottom), up);
                var offset = here - Ground(run.Bottom) - (up * along);
                if (up != Vector2.Zero && along > OffRunUnits &&
                    along < Vector2.Dot(Ground(run.Top) - Ground(run.Bottom), up) - OffRunUnits &&
                    offset.Length() <= Reach && at.Y >= run.Bottom.Y - FloorHeight && at.Y <= run.Top.Y + FloorHeight)
                {
                    // On the run: both ends are passed, not to be said.
                    found.Add(new(Key("stairs-bottom", i), null, 0, [Ground(run.Bottom)]));
                    found.Add(new(Key("stairs-top", i), null, 0, [Ground(run.Top)]));
                }
                else if (climbing > -Leaving && Vector2.Dot(here - Ground(run.Bottom), up) <= OffRunUnits &&
                    Beside(run.Bottom) is { } below)
                {
                    found.Add(new(Key("stairs-bottom", i), "Stairs up " + below.Words,
                        below.Distance, [Ground(run.Bottom)]));
                }
                else if (climbing < Leaving && Vector2.Dot(here - Ground(run.Top), up) >= -OffRunUnits &&
                    Beside(run.Top) is { } above)
                {
                    found.Add(new(Key("stairs-top", i), "Stairs down " + above.Words,
                        above.Distance, [Ground(run.Top)]));
                }
            }
        }
        found.Sort((x, y) => x.Distance.CompareTo(y.Distance));
        return found;

        (string Words, float Distance)? Beside(Vector3 place)
        {
            var offset = Ground(place) - here;
            var distance = offset.Length();
            if (distance > Reach || MathF.Abs(place.Y - at.Y) > FloorHeight)
            {
                return null;
            }
            var words = distance < 1 ? Directions.Ahead(clock) : Side(Bearing(offset), clock);
            return words is null ? null : (words, distance);
        }

        float? Nearest(LedgeLine ledge, List<ActionCrossing> usableCrossings)
        {
            if (ledge.Out != Vector2.Zero &&
                Vector2.Dot(way, Vector2.Normalize(ledge.Out)) < Math.Cos(TowardDegrees * Math.PI / 180))
            {
                return null;
            }
            float? best = null;
            foreach (var point in ledge.Points)
            {
                var offset = Ground(point) - here;
                var distance = offset.Length();
                if (distance > Reach || MathF.Abs(point.Y - at.Y) > FloorHeight ||
                    (best is { } known && distance >= known) ||
                    (ledge.Out != Vector2.Zero && Vector2.Dot(offset, ledge.Out) < 0) ||
                    (distance >= 1 && Math.Abs(Bearing(offset)) > AheadDegrees * Math.PI / 180) ||
                    usableCrossings.Any(c => Taken(c, point)))
                {
                    continue;
                }
                best = distance;
            }
            return best;
        }

        // The angle from the way walked to an offset, left positive, as CameraFrame's bearings.
        double Bearing(Vector2 offset) =>
            CameraFrame.Normalised(Math.Atan2(offset.X, offset.Y) - Math.Atan2(way.X, way.Y));
    }

    /// <summary>What lies beside a side path (#2217) that leaves the walker's line at <paramref name="spot"/> (x, z)
    /// along <paramref name="branch"/> (x, z, any length but zero), on the walker's floor at <paramref name="height"/>:
    /// the nearest usable crossing or drop ledge point (as <see cref="Find"/>'s, by the same keys) within
    /// <see cref="Reach"/> along the path, past <see cref="BranchStart"/>, and <see cref="BesideUnits"/> across it, with lower-case words ("drop",
    /// "jump down"), or null for none. A ledge point counts only with the path on its inside, and a usable crossing
    /// takes the ledge points at it, as in <see cref="Find"/>; one waiting for a flag not set leaves them drops.</summary>
    public static EdgeCallout? BesidePath(
        EdgePlaces places, Vector2 spot, float height, Vector2 branch, Func<int?, bool> usable)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(usable);
        if (branch.LengthSquared() < 1e-6f || !float.IsFinite(branch.X) || !float.IsFinite(branch.Y))
        {
            return null;
        }
        var way = Vector2.Normalize(branch);
        EdgeCallout? best = null;
        for (var i = 0; i < places.Crossings.Count; i++)
        {
            var crossing = places.Crossings[i];
            if (usable(crossing.Flag) && Near(crossing.At, Vector2.Zero) is { } distance &&
                (best is null || distance < best.Distance))
            {
                best = new(Key("crossing", i), CrossingWords(crossing.Kind).ToLowerInvariant(), distance,
                    [Ground(crossing.At)]);
            }
        }
        var crossings = places.Crossings.Where(c => usable(c.Flag)).ToList();
        for (var i = 0; i < places.Ledges.Count; i++)
        {
            var ledge = places.Ledges[i];
            foreach (var point in ledge.Points)
            {
                if (!crossings.Any(c => Taken(c, point)) && Near(point, ledge.Out) is { } distance &&
                    (best is null || distance < best.Distance))
                {
                    best = new(LedgeKey(places, i, usable), BesideWords(ledge.Band), distance,
                        [.. ledge.Points.Select(Ground)]);
                }
            }
        }
        return best;

        // How far from the spot a place beside the path lies, or null when it is not beside it.
        float? Near(Vector3 place, Vector2 outward)
        {
            if (MathF.Abs(place.Y - height) > FloorHeight)
            {
                return null;
            }
            var offset = Ground(place) - spot;
            var along = Vector2.Dot(offset, way);
            var across = offset - (way * along);
            return along < BranchStart || along > Reach || across.Length() > BesideUnits ||
                (outward != Vector2.Zero && Vector2.Dot(offset, outward) < 0)
                ? null
                : offset.Length();
        }
    }

    /// <summary>A ledge band's words beside a side path (#2217): "drop", "high drop" or "edge".</summary>
    public static string BesideWords(LedgeBand band) => band switch
    {
        LedgeBand.High => "high drop",
        LedgeBand.Open => "edge",
        _ => "drop",
    };

    // A ledge at one of the game's own usable ways down is that way's: one key for both.
    private static string LedgeKey(EdgePlaces places, int ledge, Func<int?, bool> usable)
    {
        for (var n = 0; n < places.Crossings.Count; n++)
        {
            if (usable(places.Crossings[n].Flag) && places.Ledges[ledge].Points.Any(p => Taken(places.Crossings[n], p)))
            {
                return Key("crossing", n);
            }
        }
        return Key("ledge", ledge);
    }

    // A ledge point at the game's own way down or across is that way, not a drop.
    private static bool Taken(ActionCrossing crossing, Vector3 point) =>
        MathF.Abs(crossing.At.Y - point.Y) <= FloorHeight &&
        Vector2.Distance(Ground(crossing.At), Ground(point)) <= FieldLedges.IntendedReach;

    private static Vector2 Ground(Vector3 point) => new(point.X, point.Z);

    private static string Key(string kind, int index) => string.Create(CultureInfo.InvariantCulture, $"{kind}:{index}");
}
