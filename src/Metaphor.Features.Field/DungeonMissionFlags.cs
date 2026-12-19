using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>The dungeon mission rows that place icon point kind 5 (#1097). <c>Mission_Dungeon_Data.bin</c>
/// (<c>MSN_D</c>) has 141 rows, each with a <c>u16</c> flag from <c>0x3c0c</c> up
/// (docs/findings/objective-map-icon-points-static.md, game build 548ddc95…, Steam build 18330018). One capture on
/// that build fits a kind-5 point's index being an <c>MSN_D</c> row (flag <c>0x3c0c + index</c>) and the current row
/// being the highest set flag: on <c>f_0150_004</c> the only point was index 1 with flags <c>0x3c0d</c> and
/// <c>0x3c0c</c> set (#1097, 2026-11-30). Wider than that one area it is <c>[NEEDS VERIFICATION]</c>.</summary>
public static class DungeonMissionFlags
{
    /// <summary>The current dungeon mission row: the highest set flag's row, or null when none is set or one above it
    /// couldn't be read.</summary>
    public static int? CurrentRow(Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        for (var row = Rows - 1; row >= 0; row--)
        {
            switch (storyFlag(FirstFlag + row))
            {
                case null:
                    return null;
                case true:
                    return row;
            }
        }
        return null;
    }

    /// <summary>The current dungeon objective (#1698): the row of the highest set flag among <paramref name="rows"/>'
    /// flags, the first row with it, in <paramref name="current"/> (null when none is set). False when a flag above it
    /// couldn't be read, so a caller can wait rather than fall back for one read.</summary>
    public static bool TryCurrent(
        Func<int, bool?> storyFlag, IReadOnlyList<MainMissionRow> rows, out MainMissionRow? current)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        ArgumentNullException.ThrowIfNull(rows);
        current = null;
        // OrderByDescending is stable, so of rows sharing a flag the first comes first.
        foreach (var row in rows.OrderByDescending(row => row.Flag))
        {
            switch (storyFlag(row.Flag))
            {
                case null:
                    return false;
                case true:
                    current = row;
                    return true;
            }
        }
        return true;
    }

    /// <summary>Whether field <c>f_&lt;a&gt;_…</c> is a story dungeon, where the field's mission box shows the dungeon
    /// objective (#1698). On game build 548ddc95… (Steam build 18330018) the kind-5 dungeon mission points first read
    /// sit on <c>f_015x</c> fields (docs/findings/objective-map-icon-points-static.md), and on <c>f_0150_002</c> the
    /// box showed the top set dungeon row's text (<c>0x3c0e</c>, <c>MissionText_Dungeon01_01</c>) while the field row
    /// was <c>0x116e</c>'s (by ear, 2026-12-05 run 3). In town (<c>f_0001_001</c>) with <c>0x3c0d</c> set the field
    /// row matched. The other <c>f_015x</c> fields, and that the game's own test is the field, are [NEEDS VERIFICATION].
    /// Chapter 10's dungeon, <c>f_0161</c>, is one too: its kind-5 points are dungeon rows 72 to 83, and its scripts
    /// set those rows' flags by constants (docs/findings/chapter10-story-steps-static.md, same build; not heard).
    /// Chapter 11's, <c>f_0162</c>, too: its kind-5 points are dungeon rows 84 and 85, set by its first and boss floors'
    /// <c>init</c> (docs/findings/chapter11-story-steps-static.md, same build; not heard).
    /// </summary>
    public static bool IsStoryDungeon(int fileA) => fileA is (>= 150 and <= 159) or 161 or 162;

    /// <summary>The first row's flag.</summary>
    public const int FirstFlag = 0x3c0c;

    /// <summary>The table's row count.</summary>
    public const int Rows = 141;

    /// <summary>The icon point kind whose meaning this checks.</summary>
    public const int Kind = 5;

    private const int TopCount = 4;

    /// <summary>The highest set flags of the table's range, highest first, at most four: <c>0x3c98,0x3c10</c>, or
    /// <c>none</c>; with <c> unread=n</c> when some flags couldn't be read.</summary>
    public static string Top(Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        var set = new List<string>();
        var unread = 0;
        for (var flag = FirstFlag + Rows - 1; flag >= FirstFlag; flag--)
        {
            switch (storyFlag(flag))
            {
                case null:
                    unread++;
                    break;
                case true when set.Count < TopCount:
                    set.Add(Hex(flag));
                    break;
            }
        }
        var top = set.Count == 0 ? "none" : string.Join(',', set);
        return unread == 0 ? top : top + " unread=" + unread.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Each kind-5 point's index, the row flag it would map to and that flag's state (1, 0 or ?):
    /// <c>i=1-&gt;0x3c0d:1</c>, or <c>i=141-&gt;?</c> past the table; <c>none</c> without kind-5 points.</summary>
    public static string Points(IEnumerable<MapIconPoint>? points, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        var entries = (points ?? []).Where(point => point.Kind == Kind).Select(point =>
        {
            var index = "i=" + point.Index.ToString(CultureInfo.InvariantCulture) + "->";
            if (point.Index is < 0 or >= Rows)
            {
                return index + "?";
            }
            var flag = FirstFlag + point.Index;
            var state = storyFlag(flag) switch { true => "1", false => "0", null => "?" };
            return index + Hex(flag) + ":" + state;
        }).ToList();
        return entries.Count == 0 ? "none" : string.Join(' ', entries);
    }

    private static string Hex(int flag) => "0x" + flag.ToString("x", CultureInfo.InvariantCulture);
}

/// <summary>Where the mission line finds the dungeon objective (#1698): the dungeon objective table's rows (null while
/// they load or when they can't be read), and whether the player is in a story dungeon
/// (<see cref="DungeonMissionFlags.IsStoryDungeon"/>).</summary>
public sealed record DungeonObjectives(Func<IReadOnlyList<MainMissionRow>?> Rows, Func<bool> InDungeon);
