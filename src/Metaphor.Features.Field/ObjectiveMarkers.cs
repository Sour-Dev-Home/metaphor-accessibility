namespace Metaphor.Features.Field;

/// <summary>Which of a field's icon points mark the current objective (#1097, #1582): a kind-4 point of the field mission
/// row or a kind-5 point of the dungeon mission row, and whether a gate on a row's markers is still shut. Split from
/// <see cref="ObjectiveGuide"/> (#1778), which chooses the target from them.</summary>
internal sealed class ObjectiveMarkers(Func<int, bool?> storyFlag, IReadOnlyList<MarkerGate> markerGates)
{
    /// <summary>Whether no marker gate on <paramref name="field"/>'s markers for <paramref name="row"/> is shut.</summary>
    public bool Open(string field, int row) => markerGates.All(
        marker => marker.Field != field || marker.Row != row || marker.Gate.IsOpen(storyFlag));

    /// <summary>The points of <paramref name="loaded"/> that mark <paramref name="row"/>, none while it isn't read.</summary>
    public IEnumerable<MapIconPoint> For(FieldIconPoints? loaded, int row)
    {
        if (loaded is null)
        {
            return [];
        }
        var dungeon = DungeonMissionFlags.CurrentRow(storyFlag);
        return loaded.Points.Where(point => Marks(point, row, dungeon));
    }

    /// <summary>Whether <paramref name="point"/> is a kind-4 point of the field mission <paramref name="row"/>, or a
    /// kind-5 point of the <paramref name="dungeon"/> mission row.</summary>
    public static bool Marks(MapIconPoint point, int? row, int? dungeon) =>
        (point.Kind == MapIconPoints.MissionKind && point.Index == row) ||
        (point.Kind == DungeonMissionFlags.Kind && point.Index == dungeon);
}
