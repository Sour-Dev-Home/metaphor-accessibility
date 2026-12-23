using System.Globalization;
using System.Numerics;

namespace Metaphor.Features.Field;

/// <summary>What the map cursor (<see cref="MapCursor"/>) reads of the world, in one place: the field, the map's
/// bookmarks, its walking map and icon points, the names table and the cursor's options. It says what lies at a spot
/// and how far a move goes; it holds no cursor state. Split out of <see cref="MapCursor"/> by #1193.</summary>
/// <param name="Field">The field's reads.</param>
/// <param name="Bookmarks">The bookmarks kept per map.</param>
/// <param name="Edges">A map's walking map once loaded (null before).</param>
/// <param name="Marks">A map's icon points in world from a height.</param>
/// <param name="Names">The names table, or null for the field's own names.</param>
/// <param name="Options">The cursor's options (#1028).</param>
internal sealed record CursorWorld(
    IFieldReads Field,
    MapBookmarks Bookmarks,
    Func<int, NavEdges?> Edges,
    Func<int?, float, IReadOnlyList<(float X, float Z, bool Objective)>> Marks,
    NamesTable? Names,
    Func<CursorOptions> Options)
{
    // How far a move from at along heading goes: MoveSteps, or with walls on, to WallMargin short of the walking map's
    // wall when that is nearer (walled). Off the walking map, or before it loads, nothing stops it.
    public double Reach(Spot at, double heading, bool walls, out bool walled)
    {
        var full = MapCursor.MoveSteps * Nearby.UnitsPerStep;
        walled = false;
        if (!walls || Edges(at.Map) is not { } map)
        {
            return full;
        }
        var way = new Vector2((float)Math.Sin(heading), (float)Math.Cos(heading));
        if (map.Distance(new Vector3(at.X, at.Y, at.Z), way, (float)full) is not { } wall || wall >= full)
        {
            return full;
        }
        walled = true;
        return Math.Max(0, wall - MapCursor.WallMargin);
    }

    public MapBookmark? BookmarkAt(Spot here) => Bookmarks.On(here.Map)
        .Where(mark => Ground(mark.X, mark.Z, here.X, here.Z) <= MapCursor.BookmarkSteps * Nearby.UnitsPerStep)
        .MinBy(mark => Ground(mark.X, mark.Z, here.X, here.Z));

    // "Bookmark 2, Objective marker, Door, open, 10 steps ahead-left": what lies at the cursor, then where it is.
    public string Describe(Spot here, FieldPose pose)
    {
        var parts = new List<string>();
        if (BookmarkAt(here) is { } mark)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"Bookmark {mark.Number}"));
        }
        var there = MapCursor.ThereSteps * Nearby.UnitsPerStep;
        var icon = Marks(here.Map, here.Y)
            .Where(point => Ground(point.X, point.Z, here.X, here.Z) <= there)
            .OrderBy(point => Ground(point.X, point.Z, here.X, here.Z))
            .Select(point => (Found: true, point.Objective))
            .FirstOrDefault();
        if (icon.Found)
        {
            parts.Add(icon.Objective ? "Objective marker" : "Map icon");
        }
        var view = Field.Read() is { } read ? Names?.Apply(read) ?? read : null;
        if (view?.Units.Where(unit => Ground(unit.X, unit.Z, here.X, here.Z) <= there)
                .MinBy(unit => Ground(unit.X, unit.Z, here.X, here.Z)) is { } unit)
        {
            parts.Add(unit.Name ?? Nearby.KindWord(unit.Says));
        }
        if (Edges(here.Map)?.Open is { } open)
        {
            parts.Add(open(new Vector3(here.X, here.Y, here.Z)) ? "open" : "wall");
        }
        var distance = Ground(pose.X, pose.Z, here.X, here.Z);
        if (distance < Nearby.UnitsPerStep / 2)
        {
            parts.Add("at you");
        }
        else
        {
            var steps = Nearby.Steps(distance);
            // North up, a compass point on the map's axes: headings are atan2(x, z) (FieldView.Heading).
            var options = Options();
            parts.Add(options.NorthUp
                ? string.Create(CultureInfo.InvariantCulture,
                    $"{steps} {(steps == 1 ? "step" : "steps")} {Nearby.Compass(Math.Atan2(here.X - pose.X, here.Z - pose.Z))}")
                : Directions.Steps(steps, CameraFrame.Bearing(pose, here.X, here.Z), options.Clock));
        }
        var line = string.Join(", ", parts);
        return char.ToUpperInvariant(line[0]) + line[1..];
    }

    public static double Ground(double ax, double az, double bx, double bz)
    {
        var dx = ax - bx;
        var dz = az - bz;
        return Math.Sqrt((dx * dx) + (dz * dz));
    }
}

/// <summary>Where the cursor is: a map and a spot on it.</summary>
internal readonly record struct Spot(int Map, float X, float Y, float Z);
