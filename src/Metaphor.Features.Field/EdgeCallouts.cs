using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;

namespace Metaphor.Features.Field;

/// <summary>While walking, by hand or by auto-walk, says a drop, one of the game's own drops or jumps, or stairs just
/// ahead or beside (#2215, #2216), found by <see cref="EdgeCalloutScan"/> in the map's shipped edges data
/// (docs/findings/field-edges-and-heights-static.md, game build 548ddc95…).
/// <para>As the side paths (<see cref="SidePaths"/>): it looks only in free roam (<see cref="FreeRoamGate"/>), after the
/// player has walked <see cref="SidePaths.StepUnits"/> since the last look, along that walk; it says one thing per look,
/// the nearest, never while anything is being said, queued behind nothing (a callout, not an interrupt). A thing said
/// is not said again until the player is <see cref="LeaveUnits"/> from every spot of it, so walking along a ledge or
/// standing at stairs is said once per approach (#1462: the speech load). Whether the game lets the player off a ledge
/// it says, or an invisible wall stops them, is [NEEDS VERIFICATION by ear] (#2215).</para>
/// <para>With <see cref="SoundFeature.DropRumble"/> (#2288, testing) a drop said also pulses the controller, at the same
/// moment and never without the words (<see cref="RumblePatterns.ForLedge"/>), one pattern per ledge band.</para>
/// </summary>
[Metaphor.Core.Settings.FeatureSetting<SoundFeature>(SoundFeature.DropCallouts, SoundFeature.StairsCallouts)]
public sealed class EdgeCallouts : IInputControls
{
    /// <summary>How far from every spot of a thing said the player must be before it can be said again.</summary>
    public const float LeaveUnits = 600;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> drops;
    private readonly Func<bool> stairs;
    private readonly Func<int, Task<EdgePlaces?>> places;
    private readonly Func<bool> speaking;
    private readonly Func<int?, bool> usable;
    private readonly Action<string>? log;
    private readonly IPadRumble rumble;
    private readonly FreeRoamGate roam;
    private readonly OncePerApproach said = new(LeaveUnits);
    private int? map;
    private Vector2? anchor;

    /// <summary>Edge callouts that read <paramref name="field"/>, speak through <paramref name="announcer"/>, keep time
    /// by <paramref name="milliseconds"/>, tell drops and crossings while <paramref name="drops"/> says so and stairs
    /// while <paramref name="stairs"/> does, take each map's data from <paramref name="places"/>, wait while
    /// <paramref name="speaking"/>, tell a crossing only when <paramref name="usable"/> says its story flag lets it be
    /// used, write each callout to <paramref name="log"/> when there is one (dev mode), and pulse each drop said on
    /// <paramref name="rumble"/> (#2288, none when null).</summary>
    public EdgeCallouts(
        IFieldReads field, IAnnouncer announcer, Func<long> milliseconds, Func<bool> drops, Func<bool> stairs,
        Func<int, Task<EdgePlaces?>> places, Func<bool> speaking, Func<int?, bool> usable, Action<string>? log = null,
        IPadRumble? rumble = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(drops);
        ArgumentNullException.ThrowIfNull(stairs);
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(speaking);
        ArgumentNullException.ThrowIfNull(usable);
        this.field = field;
        this.announcer = announcer;
        this.drops = drops;
        this.stairs = stairs;
        this.places = places;
        this.speaking = speaking;
        this.usable = usable;
        this.log = log;
        this.rumble = rumble ?? NoPadRumble.Instance;
        roam = new FreeRoamGate(field, SidePaths.FreeRoamSettleMilliseconds, milliseconds);
    }

    /// <summary>Whether a callout's side is a clock hour (#2450, <see cref="FieldFeature.ClockHours"/>), read on each
    /// scan; words when not set.</summary>
    public Func<bool> ClockHours { get; init; } = () => false;

    /// <summary>Each map's <see cref="EdgePlaces"/>, named by <paramref name="fileFor"/> (which reads the archive's map
    /// table the first time, as <see cref="MapEdges"/>) inside <paramref name="run"/>: a task that ends with them, or
    /// with null for a map with no file. The last map asked for is kept. Returns at once.</summary>
    public static Func<int, Task<EdgePlaces?>> Loader(
        Func<int, (int A, int B)?> fileFor, Func<Func<EdgePlaces?>, Task<EdgePlaces?>> run)
    {
        ArgumentNullException.ThrowIfNull(fileFor);
        ArgumentNullException.ThrowIfNull(run);
        var cache = new Lock();
        (int Map, Task<EdgePlaces?> Places)? last = null;
        return mapId =>
        {
            lock (cache)
            {
                if (last is not { } kept || kept.Map != mapId)
                {
                    last = kept = (mapId, run(() => fileFor(mapId) is { } file ? EdgePlaces.For(file.A, file.B) : null));
                }
                return kept.Places;
            }
        };
    }

    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Looks on every keyboard read (<see cref="Tick"/>), as the side paths do; takes no key.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Tick();
        return keys;
    }

    /// <summary>Reads the field and says what is due. A read that throws says nothing and starts the walk afresh, so it
    /// never reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it goes quiet.")]
    public void Tick()
    {
        EdgeCallout? told;
        lock (gate)
        {
            try
            {
                told = Look();
            }
            catch (Exception)
            {
                anchor = null;
                return;
            }
        }
        if (told is { Text: { } text })
        {
            announcer.Announce(new Announcement(text, Interrupt: false) { Kind = SpeechKind.Callout });
            if (told.Band is { } band)
            {
                rumble.Play(RumblePatterns.ForLedge(band));
            }
        }
    }

    // Under the gate: what to say now, if anything.
    private EdgeCallout? Look()
    {
        var dropsOn = drops();
        var stairsOn = stairs();
        if ((!dropsOn && !stairsOn) || !roam.Open() || field.MapId() is not { } mapId ||
            field.ReadPose() is not { } pose)
        {
            anchor = null;
            return null;
        }
        if (map != mapId)
        {
            map = mapId;
            said.Clear();
            anchor = null;
        }
        var at = new Vector2(pose.X, pose.Z);
        if (anchor is not { } from || Vector2.Distance(at, from) > SidePaths.JumpUnits)
        {
            anchor = at;
            return null;
        }
        if (Vector2.Distance(at, from) < SidePaths.StepUnits)
        {
            return null;
        }
        anchor = at;
        said.Leave(at);
        if (speaking() || places(mapId) is not { IsCompletedSuccessfully: true, Result: { } data })
        {
            return null;
        }
        foreach (var callout in EdgeCalloutScan.Find(
                     data, new(pose.X, pose.Y, pose.Z), at - from, dropsOn, stairsOn, usable, ClockHours()))
        {
            if (said.Told(callout.Key))
            {
                continue;
            }
            said.Mark(callout.Key, callout.Spots);
            if (callout.Text is null)
            {
                continue;
            }
            log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"edgeCallouts: map={mapId} {callout.Key} \"{callout.Text}\" {callout.Distance:F0} away from ({at.X:F0}, {at.Y:F0})"));
            return callout;
        }
        return null;
    }
}
