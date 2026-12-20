using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Field;

/// <summary>Where a Follower or a quest's giver stands now (#2246): their spots' gates checked against the date and the
/// story flags (<see cref="PlacementCheck"/>, the engine's test <c>0x5a3450</c> on game build 548ddc95…, Steam build
/// 18330018), named by the map's own name. A spot placed now gives "In Grand Trad now."; none placed now, but one at
/// another time of day or weekday, gives "Not around now; in Grand Trad at night."; none at all, "Not around now.". It
/// says nothing (null) when a gate can't be read, when the spots placed now are on maps of different names, or when the
/// map's name isn't known yet. The weather isn't read, so a spot gated by it can't be told.
/// <list type="bullet">
/// <item>A Follower's spots are their follower-layout group's records (<see cref="PeoplePlacements.OfGroup"/>). Every gate
/// of those is guessed [NEEDS VERIFICATION], as is that the group key is the follower ID (it holds for group 11 by the
/// data join in docs/findings/people-placements-static.md), so the line ends ", unconfirmed".</item>
/// <item>A quest giver's spots are <see cref="QuestGivers"/>' records, whose calendar gates are proven; a record with an
/// empty weekday list and no skip pair is never placed by the game's quest test (<c>0x55ce20</c>, #2249), so a script or a people-table row may
/// place the giver instead, and the line says nothing. A quest whose record has an appear or leave flag, which the mod
/// doesn't test, ends ", unconfirmed" too. A quest a follower gives says that Follower's
/// line.</item>
/// </list></summary>
public sealed class WhereNow : IPeopleWhereNow
{
    /// <summary>What a Follower's line ends with while their gates are guessed.</summary>
    public const string Unconfirmed = ", unconfirmed";

    private readonly Lazy<PeoplePlacements> placements;
    private readonly Lazy<QuestGivers> givers;
    private readonly Func<GameDate?> today;
    private readonly Func<int, bool?> storyFlag;
    private readonly Func<int, string?> mapName;

    /// <summary>Lines over <paramref name="placements"/> and <paramref name="givers"/> (each read once, on first use),
    /// the date from <paramref name="today"/> and the story flags through <paramref name="storyFlag"/> (null when
    /// unread), naming maps by <paramref name="mapName"/> (null when unknown).</summary>
    public WhereNow(
        Func<PeoplePlacements> placements, Func<QuestGivers> givers, Func<GameDate?> today, Func<int, bool?> storyFlag,
        Func<int, string?> mapName)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(givers);
        ArgumentNullException.ThrowIfNull(today);
        ArgumentNullException.ThrowIfNull(storyFlag);
        ArgumentNullException.ThrowIfNull(mapName);
        this.placements = new(placements);
        this.givers = new(givers);
        this.today = today;
        this.storyFlag = storyFlag;
        this.mapName = mapName;
    }

    /// <inheritdoc/>
    public void Warm()
    {
        if (!placements.IsValueCreated || !givers.IsValueCreated)
        {
            _ = Task.Run(() => (placements.Value, givers.Value));
        }
    }

    /// <inheritdoc/>
    public string? Follower(int follower) => FollowerLine(follower, null);

    /// <inheritdoc/>
    public string? QuestGiver(int quest)
    {
        if (givers.Value.Of(quest) is not { } giver)
        {
            return null;
        }
        if (giver.Follower is { } follower)
        {
            return FollowerLine(follower, "Giver");
        }
        // An empty weekday list never passes the quest test (#2249), and an empty time or weather list may only by a
        // skip; whatever places such a giver isn't read.
        if (giver.Spots.Any(spot => spot.Gates.Slots == 0 || spot.Gates.Weekdays == 0 || spot.Gates.Weather == 0))
        {
            return null;
        }
        return Line([.. giver.Spots.Select(spot => (spot.Map, spot.Gates))], "Giver", confirmed: !giver.Flagged);
    }

    private string? FollowerLine(int follower, string? who)
    {
        var spots = placements.Value.OfGroup(follower);
        return spots.Any(spot => spot.Map is null)
            ? null
            : Line([.. spots.Select(spot => (spot.Map!.Value, spot.Gates))], who, confirmed: false);
    }

    private string? Line(IReadOnlyList<(int Map, PlacementGates Gates)> spots, string? who, bool confirmed)
    {
        if (spots.Count == 0)
        {
            return null;
        }
        var date = today();
        var checks = spots.Select(spot => (spot.Map, spot.Gates, Check: PlacementCheck.Of(spot.Gates, date, storyFlag)))
            .ToList();
        var end = confirmed ? "." : Unconfirmed + ".";
        // A spot that can't be told may be where they are, so it says nothing, even beside one placed now.
        if (checks.Any(c => c.Check.State == PlacementState.Unknown))
        {
            return null;
        }
        var here = checks.Where(c => c.Check.State == PlacementState.Here).ToList();
        if (here.Count > 0)
        {
            return OneName(here.Select(c => c.Map)) is { } name ? Say(who, $"in {name} now{end}") : null;
        }
        var later = checks.Where(c => c.Check.State == PlacementState.NotNow).ToList();
        if (later.Count == 0)
        {
            return Say(who, $"not around now{end}");
        }
        var whens = later.Select(c => ObjectivePeople.When(c.Gates, c.Check)).Distinct().ToList();
        var when = whens.Count == 1 ? whens[0] : "at another time";
        return OneName(later.Select(c => c.Map)) is { } place
            ? Say(who, $"not around now; in {place} {when}{end}")
            : Say(who, $"not around now, only {when}{end}");
    }

    // The one name these maps share, or null when one is unknown or they differ.
    private string? OneName(IEnumerable<int> maps)
    {
        var names = maps.Distinct().Select(mapName).Distinct(StringComparer.Ordinal).ToList();
        return names is [{ } name] ? name : null;
    }

    private static string Say(string? who, string rest) =>
        who is null ? char.ToUpperInvariant(rest[0]) + rest[1..] : $"{who} {rest}";
}
