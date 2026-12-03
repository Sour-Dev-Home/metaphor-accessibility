namespace Metaphor.Features.Field;

/// <summary>Tells which people walk along with the player (#1168), so the people reach callout leaves out a party member
/// following them. The mod reads no follow state, so it goes by movement: once the player has walked
/// <see cref="Step"/> from where it last looked, a person now standing where someone was then, shifted by the player's
/// own walk to within <see cref="Tolerance"/>, moved with the player. They count as following while they stay tracked
/// and keep up with the player's steps, missing at most <see cref="MissedSteps"/> in a row, so stopping, however long,
/// and turning round to face them says nothing. Every distance and time here is the mod's own choice, [NEEDS VERIFICATION] by ear in a town; whether the
/// game's person list holds party members at all is [NEEDS VERIFICATION] too. Unused since the reach callout says people
/// by the game's talk prompt instead (#1168), so it can go.</summary>
public sealed class Followers
{
    /// <summary>How far the player walks between two looks, a step.</summary>
    public const double Step = 100;

    /// <summary>How close a person must be to where the player's walk would have carried someone, under half a step,
    /// so a person standing still a step away never matches.</summary>
    public const double Tolerance = 40;

    /// <summary>How far around the player people are watched: twice the chest's reach, so one trailing behind is
    /// seen following before they come round in front.</summary>
    public const double Watch = 600;

    /// <summary>How far a tracked follower may move between two reads and stay the same person, a step.</summary>
    public const double TrackDistance = 100;

    /// <summary>How many of the player's steps in a row a follower may fall behind on, as on a sharp turn, before they
    /// no longer count as following. Standing still costs none, so a stop never lets a follower be said.</summary>
    public const int MissedSteps = 3;

    /// <summary>How old a look may be before it is taken again instead of compared: two seconds, so a look from
    /// before a menu or a scene change isn't compared with the field after it.</summary>
    public const long LookAge = 2_000;

    private readonly List<(float X, float Z)> looked = [];
    private readonly List<Follower> following = [];
    private double lookX;
    private double lookZ;
    private long lookAt;
    private bool lookedOnce;

    /// <summary>Takes one read of the field at <paramref name="now"/>: moves the followers on to where they are and
    /// adds whoever moved with the player since the last look.</summary>
    public void Track(FieldView view, long now)
    {
        ArgumentNullException.ThrowIfNull(view);
        following.RemoveAll(follower => !follower.MoveOn(view));
        if (!lookedOnce || now - lookAt > LookAge)
        {
            Look(view, now);
            return;
        }
        var dx = view.X - lookX;
        var dz = view.Z - lookZ;
        if (dx * dx + dz * dz < Step * Step)
        {
            return;
        }
        foreach (var follower in following)
        {
            follower.Missed++;
        }
        foreach (var unit in view.Units)
        {
            // Where someone was a step back along the player's walk, and nobody stood where they are now: a person
            // standing still in a queue a step from another doesn't match.
            if (Watched(view, unit) && looked.Exists(was => Near(was.X, was.Z, unit.X - dx, unit.Z - dz, Tolerance)) &&
                !looked.Exists(was => Near(was.X, was.Z, unit.X, unit.Z, Tolerance)))
            {
                var follower = following.Find(known => known.Is(unit)) ?? Add(unit);
                follower.Missed = 0;
            }
        }
        following.RemoveAll(follower => follower.Missed > MissedSteps);
        Look(view, now);
    }

    /// <summary>Whether <paramref name="unit"/> is a person following the player, as of the last
    /// <see cref="Track"/>.</summary>
    public bool Follows(FieldUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return unit.Kind == FieldKind.Person && following.Exists(follower => follower.Is(unit));
    }

    private Follower Add(FieldUnit unit)
    {
        var follower = new Follower(unit.X, unit.Z);
        following.Add(follower);
        return follower;
    }

    private void Look(FieldView view, long now)
    {
        looked.Clear();
        foreach (var unit in view.Units)
        {
            // Everyone, not only those watched: someone just past the watch then stood where they stand now.
            if (unit.Kind == FieldKind.Person)
            {
                looked.Add((unit.X, unit.Z));
            }
        }
        (lookX, lookZ, lookAt, lookedOnce) = (view.X, view.Z, now, true);
    }

    private static bool Watched(FieldView view, FieldUnit unit) =>
        unit.Kind == FieldKind.Person && Near(unit.X, unit.Z, view.X, view.Z, Watch);

    private static bool Near(double ax, double az, double bx, double bz, double within)
    {
        var dx = ax - bx;
        var dz = az - bz;
        return dx * dx + dz * dz < within * within;
    }

    // A follower where it was last read; moved on to the nearest person within TrackDistance each read.
    private sealed class Follower(float x, float z)
    {
        private float x = x;
        private float z = z;

        public int Missed { get; set; }

        public bool Is(FieldUnit unit) => unit.X == x && unit.Z == z;

        public bool MoveOn(FieldView view)
        {
            FieldUnit? nearest = null;
            var best = TrackDistance * TrackDistance;
            foreach (var unit in view.Units)
            {
                var dx = unit.X - x;
                var dz = unit.Z - z;
                if (unit.Kind == FieldKind.Person && dx * dx + dz * dz < best)
                {
                    (nearest, best) = (unit, dx * dx + dz * dz);
                }
            }
            if (nearest is null)
            {
                return false;
            }
            (x, z) = (nearest.X, nearest.Z);
            return true;
        }
    }
}
