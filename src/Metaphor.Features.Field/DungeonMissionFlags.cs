using System.Globalization;

namespace Metaphor.Features.Field;

/// <summary>What the Debug objective record says about the dungeon mission rows (#1097), so a session can settle what
/// icon point kind 5 is. <c>Mission_Dungeon_Data.bin</c> (<c>MSN_D</c>) has 141 rows, each with a <c>u16</c> flag from
/// <c>0x3c0c</c> up (docs/findings/objective-map-icon-points-static.md, game build 548ddc95…, Steam build 18330018).
/// That a kind-5 point's index is an <c>MSN_D</c> row, so its flag is <c>0x3c0c + index</c>, and that the current
/// dungeon row is the highest set flag, are <c>[NEEDS VERIFICATION]</c>: these lines are for that check and drive
/// nothing. Numbers only.</summary>
public static class DungeonMissionFlags
{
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
