namespace Metaphor.Features.Field;

/// <summary>An objective row on which the game names no place and leaves the time to the player (#2111): the days before
/// the sixth month's 22nd (row 19) and the days on the gauntlet runner (row 27).</summary>
/// <param name="Field">The field it holds on, <c>f_0001_001</c>; another field keeps its own answer.</param>
/// <param name="Row">The objective table's row.</param>
/// <param name="After">The story flag that must be on as well, or null.</param>
public sealed record FreeRow(string Field, int Row, int? After = null);

/// <summary>The rows of <c>waypoints.json</c>'s <c>free</c> list, read from the game's scripts
/// (docs/findings/objective-free-days-and-night-static.md, build 548ddc95). Only a listed row is free: any other without a
/// target is a gap in our data, and the objective key says so (<see cref="ObjectiveGuide.NoMarkerText"/>).</summary>
public sealed class ObjectiveFreeTime(IReadOnlyList<FreeRow> rows, Func<int, bool?> storyFlag)
{
    /// <summary>What the objective key says then, leading nowhere (maintainer decision 2026-12-16).</summary>
    public const string Text = "Your time is free; no set place to go";

    /// <summary>Whether <paramref name="row"/> is free on <paramref name="field"/>. A flag that can't be read leaves it not
    /// free, so a failed read never takes a target away.</summary>
    public bool Is(string field, int row) => rows.Any(free =>
        free.Field == field && free.Row == row && (free.After is not { } after || storyFlag(after) == true));
}

/// <summary>The calendar's own story flags that <c>waypoints.json</c> may gate by, beside the dungeon mission flags
/// (docs/findings/objective-free-days-and-night-static.md, build 548ddc95).</summary>
public static class CalendarFlags
{
    /// <summary>In town, it is night: the calendar's evening sets it, its morning clears it. It shuts the cathedral's
    /// dungeon, and is on inside that dungeon by day too.</summary>
    public const int Night = 0x1c2a;

    /// <summary>The runner's activities pass the time: on from row 27's scene, off while a night there ends.</summary>
    public const int RunnerFree = 0x914;

    /// <summary>Whether <paramref name="flag"/> is one of them.</summary>
    public static bool Has(int flag) => flag is Night or RunnerFree;
}
