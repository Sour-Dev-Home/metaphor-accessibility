using System.Numerics;

namespace Metaphor.Features.Field;

/// <summary>What <see cref="SidePathScan"/> found ahead (#2170).</summary>
public enum SidePathKind
{
    /// <summary>A walkable branch leaves the corridor on the left, and the corridor goes on.</summary>
    OpeningLeft,

    /// <summary>A walkable branch leaves the corridor on the right, and the corridor goes on.</summary>
    OpeningRight,

    /// <summary>The corridor meets branches on both sides: a T or a crossing.</summary>
    Fork,

    /// <summary>The corridor's floor ends a few steps ahead, with no branch before the end.</summary>
    DeadEnd,
}

/// <summary>One find: its kind and the ground point (x, z) on the walking line where it is.</summary>
public readonly record struct SidePathFind(SidePathKind Kind, Vector2 Spot);

/// <summary>Openings, forks and dead ends ahead of a walker in a corridor (#2170), read from walk cells alone: the
/// caller says whether a ground point (x, z) is walkable floor, as <see cref="Core.Navigation.WalkGraph.CellAt"/> on the
/// walker's floor. It samples a grid in the walker's frame, every <see cref="Sample"/> units ahead and across.
/// <para>A side is <em>open</em> at a distance along the walking line when every point from the line out to
/// <see cref="SideReach"/> across is walkable. Nothing is found unless both sides were closed for
/// <see cref="Behind"/> units behind the walker, so an open room stays quiet. The cells are eroded by the agent radius
/// along walls, so a corridor's walkable strip is narrower than the corridor; a corridor wider than about twice
/// <see cref="SideReach"/> plus that radius reads as a room. The mine's tunnels' width is [NEEDS VERIFICATION].</para>
/// <para>Props the cells don't hold (docs/findings/mine-props-not-in-walk-cells-static.md) are invisible to it: a box
/// across a corridor neither makes nor hides a find. Known gaps, by reading the code rather than play: a corridor
/// running flush into a room's wall on one side reads as an opening on the other; a crossing whose arms are wider than
/// about <see cref="LineAhead"/> minus <see cref="OpeningAhead"/> reads as a room and is not said; a bend into a passage
/// that wide reads as an opening. All thresholds are the mod's own, to tune by ear.</para></summary>
public static class SidePathScan
{
    /// <summary>The spacing of the sampled points, in game units (about half a step).</summary>
    public const float Sample = 50;

    /// <summary>How far across a side must be walkable to count as open: three steps.</summary>
    public const float SideReach = 300;

    /// <summary>How far behind the walker both sides must have been closed: two steps.</summary>
    public const float Behind = 200;

    /// <summary>How far ahead an opening or fork is looked for: two and a half steps.</summary>
    public const float OpeningAhead = 250;

    /// <summary>How near ahead the floor must end to be a dead end: three steps.</summary>
    public const float DeadEndAhead = 300;

    /// <summary>How deep past the floor's end everything across must be unwalkable for a dead end: two steps.</summary>
    public const float Beyond = 100;

    /// <summary>How far ahead the walking line is followed, to tell a branch from a bend and a crossing from a room.
    /// </summary>
    public const float LineAhead = 500;

    /// <summary>What is found ahead of a walker at <paramref name="position"/> going along <paramref name="forward"/>
    /// (x, z; any length but zero), or null for nothing. <paramref name="walkable"/> says whether a ground point is
    /// walkable floor.</summary>
    public static SidePathFind? Find(Func<Vector2, bool> walkable, Vector2 position, Vector2 forward)
    {
        ArgumentNullException.ThrowIfNull(walkable);
        if (forward.LengthSquared() < 1e-6f || !float.IsFinite(forward.X) || !float.IsFinite(forward.Y))
        {
            return null;
        }
        var ahead = Vector2.Normalize(forward);
        // Left of the walking line, as CameraFrame's bearings: facing +z, +x is on the left.
        var left = new Vector2(ahead.Y, -ahead.X);
        Vector2 At(float along, float across) => position + (ahead * along) + (left * across);
        bool Open(float along, float side)
        {
            for (var across = 0f; across <= SideReach; across += Sample)
            {
                if (!walkable(At(along, side * across)))
                {
                    return false;
                }
            }
            return true;
        }

        for (var along = -Behind; along <= 0; along += Sample)
        {
            if (Open(along, 1) || Open(along, -1))
            {
                return null;
            }
        }
        var steps = (int)(LineAhead / Sample);
        var leftOpen = new bool[steps + 1];
        var rightOpen = new bool[steps + 1];
        int? end = null;
        for (var i = 1; i <= steps; i++)
        {
            if (!walkable(At(i * Sample, 0)))
            {
                end = i;
                break;
            }
            leftOpen[i] = Open(i * Sample, 1);
            rightOpen[i] = Open(i * Sample, -1);
        }
        var window = (int)(OpeningAhead / Sample);
        var leftAt = First(leftOpen, window, end);
        var rightAt = First(rightOpen, window, end);
        if (leftAt is { } l && rightAt is { } r)
        {
            // A T (the line ends) or a crossing (both sides close again); both sides staying open is a room ahead.
            return end is not null || (Closes(leftOpen, l, steps) && Closes(rightOpen, r, steps))
                ? new SidePathFind(SidePathKind.Fork, At(Math.Min(l, r) * Sample, 0))
                : null;
        }
        if ((leftAt ?? rightAt) is { } side)
        {
            var open = leftAt is not null ? leftOpen : rightOpen;
            // The line must go on past the branch's far edge; else it is a bend, which the wall tones already show.
            var last = side;
            while (last < steps && open[last + 1])
            {
                last++;
            }
            return end is { } stop && stop <= last + 1
                ? null
                : new SidePathFind(
                    leftAt is not null ? SidePathKind.OpeningLeft : SidePathKind.OpeningRight, At(side * Sample, 0));
        }
        // A dead end only when nothing walkable lies past the end, across the whole width looked at: a line that
        // leaves the floor at a slanted bend, or because the way walked is a little off the corridor's, finds the floor
        // going on beside it.
        return end is { } e && e * Sample <= DeadEndAhead && Closed(e * Sample)
            ? new SidePathFind(SidePathKind.DeadEnd, At(e * Sample, 0))
            : null;

        bool Closed(float from)
        {
            for (var along = from; along <= from + Beyond; along += Sample)
            {
                for (var across = -SideReach; across <= SideReach; across += Sample)
                {
                    if (walkable(At(along, across)))
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }

    // The first sample within the window, and before the line's end, where the side is open.
    private static int? First(bool[] open, int window, int? end)
    {
        for (var i = 1; i <= window && (end is null || i < end); i++)
        {
            if (open[i])
            {
                return i;
            }
        }
        return null;
    }

    // Whether the side, open from sample `from`, closes again before the line's last sample.
    private static bool Closes(bool[] open, int from, int steps)
    {
        for (var i = from + 1; i <= steps; i++)
        {
            if (!open[i])
            {
                return true;
            }
        }
        return false;
    }
}
