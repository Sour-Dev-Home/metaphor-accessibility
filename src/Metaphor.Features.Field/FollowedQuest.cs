using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>A followed quest's current step (#2240): what O says of it, and the places it leads to.</summary>
/// <param name="Said">The step, as "Next:" says it: "talk to the giver".</param>
/// <param name="Name">What the beacon calls the place.</param>
/// <param name="Spots">The places on fields that lead, nearest first wins; none when the step leads nowhere.</param>
/// <param name="Fields">The fields the step is on, the spots' and a destination's, which exits lead toward.</param>
/// <param name="Target">Whether it is the accepted quest's target, which the side dungeons' guide leads to inside one.
/// </param>
public sealed record FollowStep(
    string Said, string Name, IReadOnlyList<QuestSpot> Spots, IReadOnlyCollection<string> Fields, bool Target = false)
{
    /// <summary>Whether it leads anywhere: a place, a field or a side dungeon's way.</summary>
    public bool Leads => Fields.Count > 0;
}

/// <summary>The quest the player chose to follow on the quest list (#2240), for O: the choice, its current step by the
/// quest's live state, and going back to the story when the quest completes. The state is the quest record's
/// (<c>QuestState</c>, #2433): 0 none, 1 obtained, 2 accepted, 3 ready, 4 completed, 5 expired.
/// <list type="bullet">
/// <item>Not accepted (0 or 1): its giver, the bounty clerk for a bounty; a follower's quest says so and leads nowhere.
/// </item>
/// <item>Accepted (2): its target's proven place, else its destination field only (#2239); in a side dungeon the side
/// dungeons' guide leads.</item>
/// <item>Ready (3): whoever takes it in, the giver or the bounty clerk; one that ends at a follower's rank-up or an
/// event says so instead.</item>
/// </list>
/// Completed or expired, it goes back to the story: said when seen happening, on the same map as the state before it,
/// which was accepted or ready; quietly otherwise, as after a load into a save where it's finished. The choice is kept for
/// the session only: the mod reads nothing that tells one save from another (as <see cref="VisitedAreas"/> says), so
/// it can't keep it per save. The line back to the story waits for free roam (rule 19), as the turn-in ends in a talk.
/// Safe to call from any thread.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.FollowQuest)]
public sealed class FollowedQuest
{
    /// <summary>Said when the followed quest completes.</summary>
    public const string DoneText = "Quest done, back to the story";

    /// <summary>Said when the followed quest expires.</summary>
    public const string ExpiredText = "Quest expired, back to the story";

    /// <summary>Said when the player stops following.</summary>
    public const string StoryText = "Back to the story";

    /// <summary>The state of a quest not yet taken (#2433).</summary>
    public const int ObtainedState = 1;

    /// <summary>The accepted state.</summary>
    public const int AcceptedState = 2;

    /// <summary>The ready-to-report state.</summary>
    public const int ReadyState = 3;

    /// <summary>The completed state.</summary>
    public const int CompletedState = 4;

    /// <summary>The expired state.</summary>
    public const int ExpiredState = 5;

    private readonly Lazy<QuestRoutes> routes;
    private readonly Func<int, int?> questState;
    private readonly Func<bool> isOn;
    private readonly IAnnouncer? speech;
    private readonly FreeRoamGate? roam;
    private readonly Lock gate = new();
    private int? chosen;
    private int? lastState;
    private int? lastMap;
    private string? pending;

    /// <param name="routes">The quests' places, read on first use.</param>
    /// <param name="questState">A quest's live state by number, null when unread.</param>
    /// <param name="isOn">Whether following is on, read at each use: off, nothing is followed.</param>
    /// <param name="speech">Where the line back to the story is said; nothing when null.</param>
    /// <param name="roam">The free-roam gate the line waits for; said at once when null.</param>
    public FollowedQuest(
        Func<QuestRoutes> routes, Func<int, int?> questState, Func<bool> isOn, IAnnouncer? speech = null,
        FreeRoamGate? roam = null)
    {
        this.roam = roam;
        ArgumentNullException.ThrowIfNull(routes);
        this.routes = new(routes);
        this.questState = questState ?? throw new ArgumentNullException(nameof(questState));
        this.isOn = isOn ?? throw new ArgumentNullException(nameof(isOn));
        this.speech = speech;
    }

    /// <summary>The quest followed, or null for the story, or while following is off.</summary>
    public int? Followed
    {
        get
        {
            lock (gate)
            {
                return isOn() ? chosen : null;
            }
        }
    }

    /// <summary>A press of the follow key on quest <paramref name="quest"/>, named <paramref name="name"/> (the game's
    /// own text, or null): follows it and returns "Following &lt;name&gt;. Next: &lt;step&gt;"; on the quest followed,
    /// goes back to the story. A finished quest, or one the data doesn't list, isn't followed and says so.</summary>
    public string Toggle(int quest, string? name)
    {
        var called = string.IsNullOrWhiteSpace(name) ? "this quest" : name.TrimEnd('.');
        var state = questState(quest);
        lock (gate)
        {
            if (chosen == quest)
            {
                chosen = null;
                return StoryText;
            }
        }
        if (state is CompletedState or ExpiredState)
        {
            return $"{Capital(called)} is already {(state == CompletedState ? "done" : "over")}";
        }
        if (routes.Value.Of(quest) is not { } route)
        {
            return $"No places known for {called}";
        }
        lock (gate)
        {
            (chosen, lastState, lastMap, pending) = (quest, state, null, null);
        }
        return $"Following {called}. Next: {StepOf(route, state).Said}";
    }

    /// <summary>The followed quest's step now, or null while none is followed or it is finished: the story leads again
    /// at once, before <see cref="Poll"/> drops the choice.</summary>
    public FollowStep? Step() =>
        Followed is { } quest && routes.Value.Of(quest) is { } route && questState(quest) is var state &&
        state is not (CompletedState or ExpiredState)
            ? StepOf(route, state)
            : null;

    /// <summary>The fields the followed quest's step is on, for the travel map's objective key, or null while none is
    /// followed.</summary>
    public IReadOnlyList<string>? Fields() => Step() is { } step ? [.. step.Fields] : null;

    /// <summary>Reads the followed quest's state, with the map read now: completed or expired, goes back to the story,
    /// saying so only when seen happening (<see cref="FollowedQuest"/>).</summary>
    public void Poll(int? map)
    {
        if (Followed is { } quest && questState(quest) is { } state)
        {
            lock (gate)
            {
                if (chosen == quest && state is CompletedState or ExpiredState)
                {
                    var seen = lastState is AcceptedState or ReadyState && map is not null && lastMap == map;
                    chosen = null;
                    pending = seen ? state == CompletedState ? DoneText : ExpiredText : null;
                }
                else if (chosen == quest)
                {
                    (lastState, lastMap) = (state, map);
                }
            }
        }
        Say();
    }

    // The line back to the story, once the player roams freely again.
    private void Say()
    {
        string? said;
        lock (gate)
        {
            said = pending;
        }
        if (said is null || roam?.Open() == false)
        {
            return;
        }
        lock (gate)
        {
            pending = null;
        }
        speech?.Announce(new Announcement(said, Interrupt: false));
    }

    /// <summary>Quest <paramref name="route"/>'s step at state <paramref name="state"/> (null when unread).</summary>
    public static FollowStep StepOf(QuestRoute route, int? state)
    {
        ArgumentNullException.ThrowIfNull(route);
        return state switch
        {
            null => new("its state can't be read yet", "", [], []),
            AcceptedState => Target(route),
            ReadyState => TurnIn(route),
            CompletedState => new("it's done", "", [], []),
            ExpiredState => new("it's over", "", [], []),
            _ => Giver(route),
        };
    }

    private static FollowStep Giver(QuestRoute route)
    {
        if (route.Bounty)
        {
            return Spots("talk to the bounty clerk", "the bounty clerk", route.Givers);
        }
        if (route.Follower is not null)
        {
            return new("a follower gives it, so there's nowhere to lead", "", [], []);
        }
        return route.Givers.Count == 0
            ? new("talk to the giver, but where they stand isn't known", "", [], [])
            : Spots("talk to the giver", "the giver", route.Givers);
    }

    private static FollowStep Target(QuestRoute route)
    {
        var fields = route.Targets.Select(spot => spot.Field).Append(route.Destination).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return route.Targets.Count > 0
            ? new("go to the target", "the quest's target", route.Targets, fields, Target: true)
            : fields.Count > 0
                ? new("go to the destination", "the quest's destination", [], fields, Target: true)
                : new("go to the target, but where it is isn't known", "", [], []);
    }

    private static FollowStep TurnIn(QuestRoute route) => route.Closing switch
    {
        QuestClosing.Talk when route.Bounty => Spots("report to the bounty clerk", "the bounty clerk", route.TurnIns),
        QuestClosing.Talk => Spots("report to the giver", "the giver", route.TurnIns),
        QuestClosing.RankUp => new("it ends at a follower's rank-up, so there's nowhere to lead", "", [], []),
        QuestClosing.Event => new("an event ends it, so there's nowhere to lead", "", [], []),
        _ => new("report back, but to whom isn't known", "", [], []),
    };

    private static FollowStep Spots(string said, string name, IReadOnlyList<QuestSpot> spots) =>
        new(said, name, spots, spots.Select(spot => spot.Field).ToHashSet(StringComparer.Ordinal));

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
