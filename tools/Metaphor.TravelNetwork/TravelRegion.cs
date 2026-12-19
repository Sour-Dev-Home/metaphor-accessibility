namespace Metaphor.TravelNetwork;

/// <summary>When the travel map shows a point or a path, from its two flag tests (#2195): every flag in
/// <paramref name="Needs"/> set and every one in <paramref name="NeedsOff"/> clear. <paramref name="Disabled"/> is a
/// row whose first flag is 6898 or 6899, which the game never shows; that flag isn't listed.</summary>
public sealed record TravelCondition(IReadOnlyList<int> Needs, IReadOnlyList<int> NeedsOff, bool Disabled)
{
    // Flags at or past this aren't tested (-1 is "no flag"); 0x3ca1 is the bound in 0xf357e0 and 0xf354b0.
    private const uint FlagLimit = 0x3ca1;

    // 6898 (0x1af2) and 6899: the tests return "hidden" for these before reading anything else.
    private const uint DisabledFirst = 0x1af2;

    /// <summary>The condition the game's tests make of a row's two flags and their two switches, as decompiled from
    /// <c>0xf357e0</c> (points) and <c>0xf354b0</c> (paths) on build 548ddc95: the first flag must be set when its switch
    /// is non-zero and clear when it is zero; the second must be clear when its switch is non-zero and set when it is
    /// zero (docs/findings/travel-network-static.md).</summary>
    public static TravelCondition From(int first, int firstSwitch, int second, int secondSwitch)
    {
        var disabled = (uint)first - DisabledFirst <= 1;
        var needs = new List<int>();
        var needsOff = new List<int>();
        // A disabled row's first flag is a marker, not a test: listing it would read as "shows once 6898 is set".
        if (!disabled && (uint)first < FlagLimit)
        {
            (firstSwitch != 0 ? needs : needsOff).Add(first);
        }
        if ((uint)second < FlagLimit)
        {
            (secondSwitch != 0 ? needsOff : needs).Add(second);
        }
        return new TravelCondition(needs, needsOff, disabled);
    }
}

/// <summary>A point of a region's travel map (#2195): its id (its row), its point type, the map id it leads to and
/// that map's field, whether that field is in a released chapter, its name's message label, the script function that
/// takes the player there, its place on the map, the road map and the 1-to-3 value read with it (<paramref name="Days"/>,
/// whose meaning is [NEEDS VERIFICATION]), and when it shows.</summary>
public sealed record TravelDestination(
    int Id, int Type, int Map, string? Field, bool Released, string? Name, string? Script, float X, float Y, int RoadMap,
    int Days, TravelCondition When);

/// <summary>A path of a region's travel map (#2195): its id (its row), the points it joins, its path type, its road map,
/// the 1-to-3 value read with that map (<paramref name="Days"/>, [NEEDS VERIFICATION]) and when it shows. The game
/// also hides a path when either end is hidden.</summary>
public sealed record TravelRoute(int Id, int From, int To, int Type, int RoadMap, int Days, TravelCondition When);

/// <summary>One region's travel network (#2195): its destinations and routes.</summary>
public sealed record TravelRegion(string Name, IReadOnlyList<TravelDestination> Destinations,
    IReadOnlyList<TravelRoute> Routes);

/// <summary>Builds a <see cref="TravelRegion"/> from its point and path tables (<c>TownmapPathData_&lt;region&gt;_point.bin</c>
/// and <c>_path.bin</c>). Columns on build 548ddc95, named by the script functions that read them
/// (docs/findings/travel-network-static.md).</summary>
public static class TravelRegionBuilder
{
    /// <summary>Cells per point row the columns below are for.</summary>
    public const int PointColumns = 34;

    /// <summary>Cells per path row the columns below are for.</summary>
    public const int PathColumns = 110;

    private const int PointName = 0;
    private const int PointType = 4;          // SortieMapUI_GetPointType
    private const int PointFirstFlag = 5;
    private const int PointSecondFlag = 6;
    private const int PointFirstSwitch = 7;
    private const int PointSecondSwitch = 8;
    private const int PointMap = 11;          // SortieMapUI_GetMapIDByPoint
    private const int PointScript = 13;
    private const int PointX = 15;
    private const int PointY = 16;
    private const int PointRoadMap = 25;      // read with PointDays by 0x5e74a0
    private const int PointDays = 33;

    private const int PathFrom = 0;
    private const int PathTo = 1;
    private const int PathFirstFlag = 3;
    private const int PathSecondFlag = 4;
    private const int PathFirstSwitch = 5;
    private const int PathSecondSwitch = 6;
    private const int PathType = 8;           // SortieMapUI_GetPathType
    private const int PathRoadMap = 22;       // SortieMapUI_GetPathMapID
    private const int PathDays = 49;          // read with PathRoadMap by 0x5e73f0

    /// <summary>The region <paramref name="name"/> from its tables, or null when either has a column count other than
    /// <see cref="PointColumns"/> and <see cref="PathColumns"/>. <paramref name="fieldOf"/> gives a map id's field (null
    /// when unknown) and <paramref name="released"/> whether a field is in a released chapter.</summary>
    public static TravelRegion? Build(string name, CellTable points, CellTable paths, Func<int, string?> fieldOf,
        Func<string, bool> released)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(fieldOf);
        ArgumentNullException.ThrowIfNull(released);
        if (points.Columns != PointColumns || (paths.Rows > 0 && paths.Columns != PathColumns))
        {
            return null;
        }
        var destinations = new List<TravelDestination>();
        for (var row = 0; row < points.Rows; row++)
        {
            var map = points.Number(row, PointMap);
            var field = map >= 0 ? fieldOf(map) : null;
            destinations.Add(new TravelDestination(
                row, points.Number(row, PointType), map, field, field is not null && released(field),
                points.Text(row, PointName), points.Text(row, PointScript), points.Real(row, PointX),
                points.Real(row, PointY), points.Number(row, PointRoadMap), points.Number(row, PointDays),
                TravelCondition.From(points.Number(row, PointFirstFlag), points.Number(row, PointFirstSwitch),
                    points.Number(row, PointSecondFlag), points.Number(row, PointSecondSwitch))));
        }
        var routes = new List<TravelRoute>();
        for (var row = 0; row < paths.Rows; row++)
        {
            routes.Add(new TravelRoute(
                row, paths.Number(row, PathFrom), paths.Number(row, PathTo), paths.Number(row, PathType),
                paths.Number(row, PathRoadMap), paths.Number(row, PathDays),
                TravelCondition.From(paths.Number(row, PathFirstFlag), paths.Number(row, PathFirstSwitch),
                    paths.Number(row, PathSecondFlag), paths.Number(row, PathSecondSwitch))));
        }
        return new TravelRegion(name, destinations, routes);
    }
}
