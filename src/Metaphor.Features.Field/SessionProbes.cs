using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Pairs = System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, string>>;

namespace Metaphor.Features.Field;

/// <summary>Dev mode with the playthrough probes' opt-in only (#1619 item 7): what the next by-ear session needs to
/// check the static data against, raised as events for the field's trail. Reads only what the mod already reads, through
/// the field reads the nearby list and the sonar use; speaks nothing.
/// <list type="bullet">
/// <item><c>area</c>: on entering a map, once it has settled (<see cref="SettleMilliseconds"/> after the change, in free
/// roam, the same unit count on two reads in a row, or <see cref="SettleTries"/> reads), each unit read: per kind, its
/// id (or its first raw id) and spot, at most <see cref="KindLimit"/> a kind. <c>what</c> is the map id.</item>
/// <item><c>screen</c>: a menu screen's cursor entered on another screen class (<c>what</c>). The likely prompt bar,
/// <c>GuideLayout</c>, is filled in <c>.ecode</c> and the mod has no read of it
/// (docs/findings/button-prompt-guide-bar-static.md), so its entries aren't logged; the screen class says which
/// screen's bar was on.</item>
/// <item><c>evt</c>: a scene's message file compiled (<c>what</c> is its EVT id), with the map and the field camera. The
/// timeline writes its frame to a context's <c>+0xd0</c> (docs/findings/event-first-box-hold-static.md); no path from
/// a global to that context is known [NEEDS VERIFICATION], so no frame is read.</item>
/// </list>
/// Anything unread or throwing raises nothing.</summary>
public sealed class SessionProbes : IMessageFileObserver, IScreenObserver
{
    /// <summary>The least time between two reads.</summary>
    public const long PollMilliseconds = 1000;

    /// <summary>How long after a map change the first snapshot read waits, for the load to finish.</summary>
    public const long SettleMilliseconds = 2000;

    /// <summary>The most reads a snapshot waits for the unit count to hold still.</summary>
    public const int SettleTries = 5;

    /// <summary>The most units of one kind an <c>area</c> line lists; the rest are counted in <c>&lt;kind&gt;More</c>.
    /// </summary>
    public const int KindLimit = 32;

    /// <summary>The longest id, screen class or EVT id a line keeps.</summary>
    public const int TextLimit = 48;

    private readonly IFieldReads field;
    private readonly PlaythroughEvents events;
    private readonly Func<long> milliseconds;
    private readonly Lock gate = new();

    private string? scene;
    private string? screen;
    private bool polled;
    private long polledAt;
    private int? snapped;
    private int? settling;
    private long settlingSince;
    private int? lastCount;
    private int tries;

    /// <summary>Probes that read <paramref name="field"/> and raise what they see on <paramref name="events"/>, keeping
    /// time by <paramref name="milliseconds"/>.</summary>
    public SessionProbes(IFieldReads field, PlaythroughEvents events, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.field = field;
        this.events = events;
        this.milliseconds = milliseconds;
    }

    /// <summary>Adds the playthrough probes (#1598), these, the follower probes (#196) and the story flag log (#1870)
    /// to <paramref name="context"/>, only with the reads dev mode provides with their opt-in file: the playthrough
    /// probes on <paramref name="gameField"/>, these on <paramref name="gated"/>, the reads the nearby list and the
    /// sonar use, and the flag log on the field <paramref name="fieldName"/> names (<c>f_0150_004</c>).</summary>
    public static void AddTo(FeatureContext context, IFieldReads gameField, IFieldReads gated, Func<string?> fieldName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(fieldName);
        if (context.Find<IPlaythroughProbeReads>() is not { } reads || PlaythroughEvents.In(context) is not { } raised)
        {
            return;
        }
        var probes = new PlaythroughProbes(reads, gameField, raised, context.Clock);
        context.AddControls(new EveryKeysRead(probes.Poll));
        context.Events.ObserveFiles(probes);
        var session = new SessionProbes(gated, raised, context.Clock);
        context.AddControls(new EveryKeysRead(session.Poll));
        context.Events.ObserveFiles(session);
        context.Screens.Observe(session);
        var followers = new FollowerProbes(reads, raised, context.Clock);
        context.AddControls(new EveryKeysRead(followers.Poll));
        context.Screens.Observe(followers);
        var predicted = PredictedSetters.Load(Path.Combine(context.ModFolder, "data", "objectives"),
            problem => context.Log?.FieldRead("objectives: " + problem));
        var flagLog = new StoryFlagLog(reads, predicted, fieldName, raised, () => Environment.TickCount64);
        context.AddControls(new EveryKeysRead(flagLog.Poll));
    }

    /// <summary>A message file compiled: an event scene's id is raised on the next read.</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (EventStartHold.SceneOf(file.Path) is { } started)
        {
            Volatile.Write(ref scene, started);
        }
    }

    /// <summary>A menu screen changed: a cursor entering on another screen class is raised at once.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode probe must never reach the game.")]
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        try
        {
            if (change.Change != ScreenChange.Entered || string.IsNullOrEmpty(change.ScreenClass))
            {
                return;
            }
            var screenClass = Bounded(change.ScreenClass);
            if (Interlocked.Exchange(ref screen, screenClass) == screenClass)
            {
                return;
            }
            events.Raise(new PlaythroughEvent("screen", screenClass,
                [new("name", change.Screen?.Name is { } name ? Bounded(name) : "")]));
        }
        catch (Exception)
        {
            // Nothing from this screen change.
        }
    }

    /// <summary>Reads, when due, the scene started and the map entered, and raises them.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode probe must never reach the game.")]
    public void Poll()
    {
        lock (gate)
        {
            try
            {
                var now = milliseconds();
                var started = Interlocked.Exchange(ref scene, null);
                if (started is not null)
                {
                    Evt(started);
                }
                if (polled && now - polledAt < PollMilliseconds)
                {
                    return;
                }
                polled = true;
                polledAt = now;
                Area(now);
            }
            catch (Exception)
            {
                // Nothing more this read.
            }
        }
    }

    private void Evt(string started)
    {
        // Initializers, not collection expressions: a non-empty list expression compiles to CollectionsMarshal, a
        // raw-memory API plain libraries don't use (architecture rule 2).
        var data = new Pairs { new("map", field.MapId() is { } map ? Number(map) : "") };
        if (field.ReadPose() is { CameraHeading: { } heading } pose)
        {
            data.Add(new("cameraHeading", Angle(heading)));
            data.Add(new("cameraPitch", pose.CameraPitch is { } pitch ? Angle(pitch) : ""));
        }
        events.Raise(new PlaythroughEvent("evt", Bounded(started), data));
    }

    // A map change starts the settling; a snapshot ends it. An unread map (a load, a battle) changes nothing.
    private void Area(long now)
    {
        if (field.MapId() is not { } map)
        {
            return;
        }
        if (map == snapped)
        {
            // Back on the map snapped last before another settled: that one settles afresh next time.
            settling = null;
        }
        else if (map != settling)
        {
            settling = map;
            settlingSince = now;
            lastCount = null;
            tries = 0;
        }
        if (settling != map || now - settlingSince < SettleMilliseconds || !field.InFreeRoam() ||
            field.Read() is not { } view)
        {
            return;
        }
        tries++;
        if (lastCount != view.Units.Count && tries < SettleTries)
        {
            lastCount = view.Units.Count;
            return;
        }
        snapped = map;
        settling = null;
        events.Raise(new PlaythroughEvent("area", Number(map), Snapshot(view.Units)));
    }

    /// <summary>The <c>area</c> line's data for <paramref name="units"/>: <c>units</c>, the count read, then per kind
    /// (<c>person</c>, <c>door</c>, ...) each unit as <c>id@x,y,z</c>, <c>;</c> between, and <c>&lt;kind&gt;More</c>
    /// past <see cref="KindLimit"/>.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Snapshot(IReadOnlyList<FieldUnit> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        var data = new Pairs { new("units", Number(units.Count)) };
        foreach (var kind in Enum.GetValues<FieldKind>())
        {
            var all = units.Where(unit => unit.Kind == kind).ToList();
            if (all.Count == 0)
            {
                continue;
            }
            var key = kind.ToString().ToLowerInvariant();
            data.Add(new(key, string.Join(";", all.Take(KindLimit).Select(Entry))));
            if (all.Count > KindLimit)
            {
                data.Add(new(key + "More", Number(all.Count - KindLimit)));
            }
        }
        return data;
    }

    // An id the mod keys the unit by, else the first of its raw ids (numbers only, such as enemyRow=12), else "-".
    private static string Entry(FieldUnit unit)
    {
        var id = unit.Id ?? unit.Raw.Split(' ', 2)[0];
        return string.Create(CultureInfo.InvariantCulture,
            $"{(id.Length == 0 ? "-" : Bounded(id))}@{unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}");
    }

    private static string Bounded(string text) => text.Length <= TextLimit ? text : text[..TextLimit];

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Angle(double radians) => radians.ToString("0.###", CultureInfo.InvariantCulture);
}
