using Metaphor.Core.Menus;

namespace Metaphor.Features.Field;

/// <summary>A row of the field objective table and the fields that hold a target for it (#1593).</summary>
public sealed record AheadTarget(int Row, IReadOnlyList<string> Fields);

/// <summary>The look-ahead rule (#1593): when the objective's row has no marker where the player is, such as "Choose a
/// destination", the next rows' marker maps say where the story goes, so guidance heads for the first of the next
/// <see cref="Reach"/> rows that has one.</summary>
public static class ObjectiveLookAhead
{
    /// <summary>How many rows past the current one the rule looks.</summary>
    public const int Reach = 3;

    /// <summary>The first row from <paramref name="row"/> (itself only with <paramref name="withCurrent"/>) to
    /// <see cref="Reach"/> past it, below <paramref name="rowCount"/>, that <paramref name="fields"/> gives a field
    /// for, with those fields; null when none does.</summary>
    public static AheadTarget? Next(int row, int rowCount, Func<int, IReadOnlyList<string>> fields, bool withCurrent)
    {
        ArgumentNullException.ThrowIfNull(fields);
        for (var next = withCurrent ? row : row + 1; next <= row + Reach && next < rowCount; next++)
        {
            if (fields(next) is { Count: > 0 } found)
            {
                return new(next, found);
            }
        }
        return null;
    }
}

/// <summary>Which fields hold a target for a row (#1593), from what the mod already has: the hand-placed waypoints (not
/// the drafts, #1097) and
/// marker gates (<c>waypoints.json</c>) and the game's markers of every field read so far
/// (<see cref="MapIconPointSource"/>). A later row's gates aren't checked, as its flags aren't set yet. Thread-safe.
/// </summary>
public sealed class ObjectiveFieldIndex(
    MapIconPointSource points, IReadOnlyList<ObjectiveWaypoint> waypoints, IReadOnlyList<MarkerGate> markerGates)
{
    private readonly MapIconPointSource points = points ?? throw new ArgumentNullException(nameof(points));
    private readonly IReadOnlyList<ObjectiveWaypoint> waypoints = waypoints ?? throw new ArgumentNullException(nameof(waypoints));
    private readonly IReadOnlyList<MarkerGate> markerGates = markerGates ?? throw new ArgumentNullException(nameof(markerGates));

    /// <summary>The fields with a target for <paramref name="row"/>, hand-written ones first, each once.</summary>
    public IReadOnlyList<string> Fields(int row) => Fields(row, null);

    /// <summary>As <see cref="Fields(int)"/>, leaving out a waypoint, or a field's markers, whose gate
    /// <paramref name="storyFlag"/> reads as shut: for the current row, whose flags are set.</summary>
    public IReadOnlyList<string> Fields(int row, Func<int, bool?>? storyFlag)
    {
        // A gate set off (#1871) takes the game's marker out of the guide, not the row off its field.
        bool Shut(FlagGate? gate) => storyFlag is not null && gate is { Shut: false } && !gate.IsOpen(storyFlag);
        bool MarkersShut(string field) =>
            markerGates.Any(marker => marker.Field == field && marker.Row == row && Shut(marker.Gate));
        return
        [
            // A draft (#1097) is a field's way out at every row, not where the row's objective is.
            .. waypoints.Where(waypoint => waypoint.Row == row && !waypoint.Draft && !Shut(waypoint.Gate))
                .Select(waypoint => waypoint.Field)
                .Concat(markerGates.Where(marker => marker.Row == row && !Shut(marker.Gate)).Select(marker => marker.Field))
                .Concat(points.Loaded()
                    .Where(field => field.Points.Points.Any(point => point.Kind == MapIconPoints.MissionKind && point.Index == row))
                    .Select(field => MapIconPoints.FieldName(field.A, field.B)).Where(field => !MarkersShut(field))
                    .Order(StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal),
        ];
    }

    /// <summary>The fields of the first row after <paramref name="row"/> with a target, by the look-ahead rule, in
    /// <paramref name="table"/> (null while it loads); empty when none.</summary>
    public IReadOnlyList<string> Later(int row, IReadOnlyList<MainMissionRow>? table) =>
        table is null ? [] : ObjectiveLookAhead.Next(row, table.Count, Fields, withCurrent: false)?.Fields ?? [];
}

/// <summary>The travel map's objective key's answer (#1593): the current row's fields, or by the look-ahead rule a later
/// row's, turned into places by <see cref="TravelPlaceLinks"/>. <paramref name="here"/> is the field the player is on,
/// or null.</summary>
public sealed class ObjectivePlaces(
    Func<int, bool?> storyFlag, Func<IReadOnlyList<MainMissionRow>?> objectives, ObjectiveFieldIndex index,
    TravelPlaceLinks links, Func<string?> here) : IObjectivePlaces
{
    /// <summary>Said when no row from the current one has a known map.</summary>
    public const string NoMapText = "No map known for the objective";

    /// <summary>Said when the objective's maps aren't linked to a travel map place.</summary>
    public const string NoPlaceText = "The objective's area has no travel map place yet";

    private readonly Func<int, bool?> storyFlag = storyFlag ?? throw new ArgumentNullException(nameof(storyFlag));
    private readonly Func<IReadOnlyList<MainMissionRow>?> objectives = objectives ?? throw new ArgumentNullException(nameof(objectives));
    private readonly ObjectiveFieldIndex index = index ?? throw new ArgumentNullException(nameof(index));
    private readonly TravelPlaceLinks links = links ?? throw new ArgumentNullException(nameof(links));
    private readonly Func<string?> here = here ?? throw new ArgumentNullException(nameof(here));

    /// <summary>Said when the followed quest's step is in the area the travel map was opened from.</summary>
    public const string QuestHereText = "The quest's next step is in this area";

    /// <summary>Said when the followed quest's step leads nowhere, or its state is unread.</summary>
    public const string NoQuestStepText = "The quest's next step has no place to travel to";

    /// <summary>Said when the followed quest's step has no travel map place.</summary>
    public const string NoQuestPlaceText = "The quest's area has no travel map place yet";

    /// <summary>The fields of the followed quest's step (#2240), or null while the story is followed: their places come
    /// first then. None when not given.</summary>
    public Func<IReadOnlyList<string>?> Followed { get; init; } = static () => null;

    /// <inheritdoc/>
    public ObjectivePlaceAnswer Find()
    {
        if (Followed() is { } quest)
        {
            var at = here();
            var found = quest.Where(field => field != at).Select(links.PlaceOf).OfType<TravelPlace>().Distinct().ToList();
            return new(found, false, found.Count > 0 ? null
                : quest.Count == 0 ? NoQuestStepText
                : at is not null && quest.Contains(at) ? QuestHereText
                : NoQuestPlaceText);
        }
        if (objectives() is not { } table || MainMissionFlags.CurrentIndex(storyFlag, table) is not { } row)
        {
            return new([], false, ObjectiveGuide.NoObjectiveText);
        }
        // The current row's open targets only, and not on the map the travel map was opened from, which isn't somewhere
        // to travel to: the rule looks past a row whose only marker is there. That the field reader still names that
        // map while the travel map is up is [NEEDS VERIFICATION] by ear.
        var from = here();
        IReadOnlyList<string> Fields(int next) =>
            next == row ? [.. index.Fields(next, storyFlag).Where(field => field != from)] : index.Fields(next);
        if (ObjectiveLookAhead.Next(row, table.Count, Fields, withCurrent: true) is not { } target)
        {
            return new([], false, NoMapText);
        }
        var places = target.Fields.Select(links.PlaceOf).OfType<TravelPlace>().Distinct().ToList();
        return new(places, target.Row != row, places.Count == 0 ? NoPlaceText : null);
    }
}
