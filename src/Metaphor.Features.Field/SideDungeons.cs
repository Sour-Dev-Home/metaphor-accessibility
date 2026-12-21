using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The optional side dungeons (#2420): fields <c>f_0170</c> to <c>f_0186</c> but <c>f_0176</c>, each a quest's
/// entrance, floor and end room, whose ways in are the travel map's gates. Their floors hold no kind-4 or kind-5
/// point, so no objective row's marker stands there (one entrance, <c>f_0178_041</c>, has a hand-written row 89
/// waypoint, which still leads); what the floors hold is kind-6 points, the nearest 2,400 to 3,000 units
/// from the floor's door that loads no map on each of the eleven floors that have them
/// (docs/findings/optional-side-dungeons-static.md, game build 548ddc95). That a kind-6 point marks the dungeon's end, as the guide takes it, is [NEEDS VERIFICATION: by
/// ear], and the floor's boss door is the end (docs/findings/side-dungeon-entrances-and-ends-static.md), so
/// <see cref="SideDungeonGuide"/> leads there first and these points are only its fallback; the main dungeons' kind-6 points (<c>f_0154</c> to <c>f_0157</c>) are never read, as those fields aren't side
/// dungeons. Read only while <see cref="FieldFeature.ObjectiveSideDungeons"/> is on.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.ObjectiveSideDungeons)]
public static class SideDungeons
{
    /// <summary>The icon point kind the guide leads to in a side dungeon.</summary>
    public const int GoalKind = 6;

    /// <summary>Whether field file number <paramref name="fileA"/> is a side dungeon's.</summary>
    public static bool Holds(int fileA) => fileA is >= 170 and <= 186 and not 176;

    /// <summary>The kind-6 points of <paramref name="loaded"/>, field <c>f_&lt;fileA&gt;_*</c>'s icon points, when that is a
    /// side dungeon; none otherwise, and none while the points aren't read.</summary>
    public static IReadOnlyList<MapIconPoint> Goals(FieldIconPoints? loaded, int fileA) =>
        loaded is not null && Holds(fileA) ? [.. loaded.Points.Where(point => point.Kind == GoalKind)] : [];
}
