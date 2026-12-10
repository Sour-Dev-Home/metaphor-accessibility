using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>What the cursor's keys and buttons do.</summary>
internal enum CursorAct
{
    Start,
    Bookmark,
    Next,
    Previous,
    Guide,
    Walk,
}

/// <summary>The map cursor's state and what it does (<see cref="MapCursor"/> reads the keys and buttons): where it is,
/// which input put it out, putting it out, moving it, bookmarking, jumping between bookmarks and starting the beacon
/// toward it. Its lock is taken inside <see cref="MapCursor"/>'s own, never the other way round. Split out of
/// <see cref="MapCursor"/> by #1193.</summary>
internal sealed class CursorActions
{
    private readonly Lock gate = new();
    private readonly CursorWorld world;
    private readonly Action<string> say;
    private readonly Func<bool> on;
    private readonly Func<BeaconTarget, bool> guide;
    private readonly Func<bool> walking;
    private readonly Func<bool> inFreeRoam;
    private Spot? spot;
    private int source;
    private int jump = -1;

    /// <summary>The actions over <paramref name="world"/>, speaking through <paramref name="say"/> (the cursor's own
    /// feature-gated speech) while <paramref name="on"/>. <paramref name="guide"/> starts the beacon (false when
    /// guidance is off) and <paramref name="walking"/> says whether auto-walk walks already. The cursor only comes out
    /// while <paramref name="inFreeRoam"/> (the free-roam gate, held by <see cref="MapCursor"/>, rule 19).</summary>
    public CursorActions(
        CursorWorld world, Action<string> say, Func<bool> on, Func<bool> inFreeRoam, Func<BeaconTarget, bool> guide,
        Func<bool> walking)
    {
        this.world = world;
        this.say = say;
        this.on = on;
        this.guide = guide;
        this.walking = walking;
        this.inFreeRoam = inFreeRoam;
    }

    private IFieldReads Field => world.Field;

    /// <summary>Whether the cursor is out, put there by <paramref name="from"/>.</summary>
    public bool IsOutFrom(int from)
    {
        lock (gate)
        {
            return spot is not null && source == from;
        }
    }

    /// <summary>Takes the cursor back to the player.</summary>
    public void Hide()
    {
        lock (gate)
        {
            spot = null;
        }
    }

    /// <summary>Where the sounds are heard from (#1028): the player's pose moved to the cursor's spot while it is out and
    /// <see cref="CursorOptions.Listener"/> is on, keeping the player's facing and the camera; null otherwise, for the
    /// player's own.</summary>
    public FieldPose? Listener()
    {
        Spot? at;
        lock (gate)
        {
            at = spot;
        }
        if (at is not { } here || !on() || !world.Options().Listener || Field.ReadPose() is not { } pose ||
            Field.MapId() != here.Map)
        {
            return null;
        }
        return pose with { X = here.X, Y = here.Y, Z = here.Z };
    }

    // Puts the cursor on the player for source, saying so; false, saying nothing, when it can't be out.
    public bool Begin(int from)
    {
        if (!on() || !inFreeRoam())
        {
            return false;
        }
        if (Field.ReadPose() is not { } pose || Field.MapId() is not { } map)
        {
            Say("Can't read the field");
            return false;
        }
        lock (gate)
        {
            spot = new Spot(map, pose.X, pose.Y, pose.Z);
            source = from;
            jump = -1;
        }
        Say(world.Options().NorthUp ? "Map cursor, north up" : "Map cursor");
        return true;
    }

    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public void Move(double bearing)
    {
        try
        {
            if (Field.ReadPose() is not { } pose)
            {
                return;
            }
            var now = world.Options();
            // North up (#1028): the bearing is on the map's own axes, north +Z and west +X (Nearby.Compass).
            var heading = now.NorthUp ? bearing : CameraFrame.Ahead(pose) + bearing;
            Spot moved;
            bool walled;
            lock (gate)
            {
                if (spot is not { } at)
                {
                    return;
                }
                var distance = world.Reach(at, heading, now.Walls, out walled);
                // Kept to a hundredth of a unit, so a move and its way back land where they started.
                moved = at with
                {
                    X = (float)Math.Round(at.X + (Math.Sin(heading) * distance), 2),
                    Z = (float)Math.Round(at.Z + (Math.Cos(heading) * distance), 2),
                };
                spot = moved;
            }
            Say(walled ? "Wall. " + world.Describe(moved, pose) : world.Describe(moved, pose));
        }
        catch (Exception)
        {
        }
    }

    // Does act; true only for a walk that should go on to auto-walk: the beacon started and no walk goes already.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public bool Do(CursorAct act)
    {
        Spot? at;
        lock (gate)
        {
            at = spot;
        }
        if (at is not { } here)
        {
            return false;
        }
        try
        {
            switch (act)
            {
                case CursorAct.Bookmark:
                    Say(world.Bookmarks.Add(here.Map, here.X, here.Y, here.Z) is { } mark
                        ? string.Create(CultureInfo.InvariantCulture, $"Bookmark {mark.Number} saved")
                        : "Bookmarks full on this map");
                    break;
                case CursorAct.Next or CursorAct.Previous:
                    Jump(here.Map, act == CursorAct.Next ? 1 : -1);
                    break;
                case CursorAct.Guide:
                    Guide(here);
                    break;
                case CursorAct.Walk:
                    return Guide(here) && !walking();
            }
        }
        catch (Exception)
        {
        }
        return false;
    }

    private void Jump(int map, int by)
    {
        var marked = world.Bookmarks.On(map);
        if (marked.Count == 0)
        {
            Say("No bookmarks on this map");
            return;
        }
        Spot moved;
        int at;
        lock (gate)
        {
            at = jump < 0 ? (by > 0 ? 0 : marked.Count - 1) : (((jump + by) % marked.Count) + marked.Count) % marked.Count;
            jump = at;
            var mark = marked[at];
            moved = new Spot(map, mark.X, mark.Y, mark.Z);
            spot = moved;
        }
        if (Field.ReadPose() is { } pose)
        {
            Say(string.Create(CultureInfo.InvariantCulture,
                $"Bookmark {marked[at].Number} of {marked.Count}, {world.Describe(moved, pose)}"));
        }
    }

    // Starts the beacon toward here; false, saying why, when it doesn't.
    private bool Guide(Spot here)
    {
        if (Field.ReadPose() is not { } pose)
        {
            Say("Can't read the field");
            return false;
        }
        if (CursorWorld.Ground(pose.X, pose.Z, here.X, here.Z) < Nearby.UnitsPerStep / 2)
        {
            Say("The cursor is at you");
            return false;
        }
        var name = world.BookmarkAt(here) is { } mark
            ? string.Create(CultureInfo.InvariantCulture, $"bookmark {mark.Number}")
            : "the map cursor";
        if (!guide(new BeaconTarget(new FieldUnit(FieldKind.Person, here.X, here.Y, here.Z, name), null)))
        {
            Say("Guidance is off");
            return false;
        }
        return true;
    }

    private void Say(string text) => say(text);
}
