using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field;

/// <summary>Says a door or chest as it comes into reach (#644), the moment the game's action prompt would show: "Door, in
/// reach". It's said once, and again only after the thing has been out of reach for <see cref="LeaveMilliseconds"/>
/// and come back; a slightly wider reach (<see cref="Nearby.NearReach"/>) holds it meanwhile, so standing at the edge
/// doesn't flicker. Reach is the game's own test with its distance 20% longer (<see cref="Nearby.CalloutReach"/>). The
/// game's action prompt itself, and the target it picks, sit behind <c>.text1</c> and aren't read
/// (docs/findings/field-interaction-prompt-static.md); its words from <c>AccessPointName.msg</c> are
/// <c>[NEEDS VERIFICATION]</c>, so the kind word stands in.
/// <para>The field controls call <see cref="Check"/> on every keyboard read, which the game makes once a frame by its
/// poll sites (that they run every frame is [NEEDS VERIFICATION]: docs/raw-sources/input-route-2026-11-16.md). It reads the field only in free
/// roam and at most once per <see cref="CheckIntervalMilliseconds"/>; the calls between allocate nothing. The callout
/// cuts off what is being said (by ear 2026-12-01b, #1168): queued, several people passed in a row piled up until the
/// callouts no longer matched where the player was. It may also cut the end of a line still playing as free roam comes
/// back.</para>
/// <para>With the people setting on (#1168), a person is said, by the name the nearby list says or as "Person", when the
/// game's talk prompt comes onto them (<see cref="FieldUnit.TalkPrompt"/>): only someone the game lets the player talk
/// to, at the game's own talk reach (docs/findings/field-npc-talk-prompt-flag-static.md). The prompt is on one person at
/// a time, so each move of it to someone else is said at once, however quickly the player runs between people; the same
/// person is said again only after the prompt has been off them for <see cref="LeaveMilliseconds"/> in free roam. By ear
/// 2026-12-01c the distance-held people stopped being said after running back and forth: one who came back within a
/// second was still held, and two standing within <see cref="SameThingDistance"/> shared one hold. A thing the names
/// table calls something else isn't said as a person.</para></summary>
[Metaphor.Core.Settings.FeatureSetting<FieldFeature>(FieldFeature.Reach, FieldFeature.PeopleReach)]
public sealed class ReachCallouts
{
    /// <summary>The least time between two reads of the field: ten a second, quick enough for a walk.</summary>
    public const long CheckIntervalMilliseconds = 100;

    /// <summary>How long a thing must stay out of near reach (<see cref="Nearby.NearReach"/>) before it counts as gone
    /// and may be said again: one second, so a read that misses it, or the player's idle sway at the edge, isn't a new
    /// arrival (#644). Time outside free roam counts: what stays in reach through a dialogue is still held after it. A
    /// person's talk prompt is held as long, but time outside free roam doesn't count, so a dialogue with them isn't
    /// followed by their name.</summary>
    public const long LeaveMilliseconds = 1000;

    /// <summary>Ground distance within which a thing of the same kind is the one already held, a step.</summary>
    public const double SameThingDistance = 100;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly FreeRoamGate roam;
    private readonly IAnnouncer announcer;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> people;
    private readonly List<Held> held = [];
    private FieldUnit? prompted;
    private long promptedAt;
    private long checkedAt;
    private bool checkedOnce;

    /// <summary>Callouts that read <paramref name="field"/>, speak through <paramref name="announcer"/> and keep time by
    /// <paramref name="milliseconds"/>; people are said too while <paramref name="people"/> says so (#1168).</summary>
    public ReachCallouts(IFieldReads field, IAnnouncer announcer, Func<long> milliseconds, Func<bool>? people = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.field = field;
        roam = new FreeRoamGate(field);
        this.announcer = announcer;
        this.milliseconds = milliseconds;
        this.people = people ?? (() => false);
    }

    /// <summary>Reads the field when a check is due and the player roams freely, and says what has come into reach since
    /// the last read. What stays in reach through a menu or a dialogue isn't said again after it; an unreadable field
    /// changes nothing. A read that throws says nothing, so it never reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public void Check()
    {
        string? text;
        lock (gate)
        {
            var now = milliseconds();
            if (checkedOnce && now - checkedAt < CheckIntervalMilliseconds)
            {
                return;
            }
            checkedOnce = true;
            checkedAt = now;
            try
            {
                if (!roam.Open())
                {
                    // Out of free roam the prompt is off everyone; the last person it was on stays theirs.
                    promptedAt = now;
                    return;
                }
                text = field.Read() is { } view ? Entered(view, now) : null;
            }
            catch (Exception)
            {
                return;
            }
        }
        if (text is not null)
        {
            // Interrupts, so passing several people in a row says the newest at once rather than a stale queue
            // (by ear 2026-12-01b, #1168).
            announcer.Announce(new Announcement(text, Interrupt: true) { Kind = SpeechKind.Callout });
        }
    }

    /// <summary>Holds on to what is still near reach, lets go of what has been away for <see cref="LeaveMilliseconds"/>,
    /// and returns what newly came into reach, or null for nothing.</summary>
    private string? Entered(FieldView view, long now)
    {
        foreach (var unit in view.Units)
        {
            if (Nearby.NearReach(view, unit) && Holding(unit) is { } thing)
            {
                thing.At(unit, now);
            }
        }
        held.RemoveAll(thing => now - thing.HeldAt >= LeaveMilliseconds);
        List<string>? entered = null;
        foreach (var thing in Nearby.CalloutReach(view))
        {
            var unit = thing.Unit;
            if (Holding(unit) is null)
            {
                var kept = new Held(unit.Kind);
                kept.At(unit, now);
                held.Add(kept);
                (entered ??= []).Add($"{unit.Name ?? Nearby.KindWord(unit.Kind)}, in reach");
            }
        }
        if (people() && Person(view, now) is { } person)
        {
            (entered ??= []).Add($"{person.Name ?? Nearby.KindWord(FieldKind.Person)}, in reach");
        }
        return entered is null ? null : string.Join(". ", entered);
    }

    /// <summary>The person the talk prompt has just come onto, or null: someone other than the last person it was on,
    /// or the same one after <see cref="LeaveMilliseconds"/> without it.</summary>
    private FieldUnit? Person(FieldView view, long now)
    {
        var on = view.Units.FirstOrDefault(unit =>
            unit.Kind == FieldKind.Person && unit.TalkPrompt && unit.Says == NearbyKind.Person);
        if (on is null)
        {
            return null;
        }
        var again = prompted is { } last && Same(last, on) && now - promptedAt < LeaveMilliseconds;
        (prompted, promptedAt) = (on, now);
        return again ? null : on;
    }

    /// <summary>Ground distance within which a person without a map id is the one the prompt was last on: under half a
    /// step, so two people standing a step apart, as by ear 2026-12-01c, are two (#1168). The mod's own choice.</summary>
    public const double SamePersonDistance = 40;

    /// <summary>Whether two reads of a person are the same person: the same map id when both have one, else the same
    /// name within <see cref="SamePersonDistance"/>. That the map id (<c>npc-kind-row</c>) is never shared by two people
    /// is [NEEDS VERIFICATION]; two sharing one would be said only once a second between them.</summary>
    private static bool Same(FieldUnit was, FieldUnit now)
    {
        if (was.Id is not null && now.Id is not null)
        {
            return was.Id == now.Id;
        }
        var dx = now.X - was.X;
        var dz = now.Z - was.Z;
        return was.Name == now.Name && dx * dx + dz * dz < SamePersonDistance * SamePersonDistance;
    }

    private Held? Holding(FieldUnit unit) => held.Find(thing => thing.Matches(unit));

    /// <summary>A thing in reach, told apart from the others by its kind and where it was last seen: within
    /// <see cref="SameThingDistance"/> is the same thing, so a door that shifts a little as it opens stays one
    /// door.</summary>
    private sealed class Held(FieldKind kind)
    {
        private float x;
        private float z;

        public long HeldAt { get; private set; }

        public bool Matches(FieldUnit unit)
        {
            var dx = unit.X - x;
            var dz = unit.Z - z;
            return unit.Kind == kind && dx * dx + dz * dz < SameThingDistance * SameThingDistance;
        }

        public void At(FieldUnit unit, long now)
        {
            (x, z, HeldAt) = (unit.X, unit.Z, now);
        }
    }
}
