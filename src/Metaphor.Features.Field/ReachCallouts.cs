using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field;

/// <summary>Says a door, chest or pickup as it comes into reach (#644, #1584), the moment the game's action prompt would
/// show: "Door, in reach", "Item, in reach". It's said once, and again only after the thing has been out of reach for <see cref="LeaveMilliseconds"/>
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
/// table calls something else isn't said as a person.</para>
/// <para>With the examine setting on (#1406), a thing to examine is said by its name as it comes into reach, with the
/// same queueing and holds. One the game stores as a person and prompts to check, such as the shop's igniter, is said
/// when the same prompt comes onto it, as a person is. An examine point (<see cref="ExaminePointsGate"/>), or a thing
/// named by one, is said within <see cref="ExamineDistance"/>, since the game's prompt on its volume isn't read.</para>
/// </summary>
[Metaphor.Core.Settings.FeatureSetting<FieldFeature>(FieldFeature.Reach, FieldFeature.PeopleReach,
    FieldFeature.ExamineReach)]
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
    private readonly Func<bool> examine;
    private readonly Action<string>? log;
    private readonly List<Held> held = [];
    private FieldUnit? prompted;
    private long promptedAt;
    private long checkedAt;
    private bool checkedOnce;

    /// <summary>Callouts that read <paramref name="field"/>, speak through <paramref name="announcer"/> and keep time by
    /// <paramref name="milliseconds"/>; people are said too while <paramref name="people"/> says so (#1168), and things
    /// to examine while <paramref name="examine"/> does (#1406). Each person the prompt comes onto goes to
    /// <paramref name="log"/>, dev mode only (#1455).</summary>
    public ReachCallouts(
        IFieldReads field, IAnnouncer announcer, Func<long> milliseconds, Func<bool>? people = null,
        Func<bool>? examine = null, Action<string>? log = null)
    {
        this.log = log;
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.field = field;
        roam = new FreeRoamGate(field);
        this.announcer = announcer;
        this.milliseconds = milliseconds;
        this.people = people ?? (() => false);
        this.examine = examine ?? (() => false);
    }

    /// <summary>Hears each callout's text before it is said, dev mode only: the trail marks it (#652).</summary>
    public Action<string>? Reached { get; init; }

    /// <summary>What a door, chest or pickup coming into reach waits for (#2223), said after it: "Door, in reach. Opens
    /// from one side only". The field controls' nearby list says the same after its stepped row. Null says nothing
    /// more.</summary>
    public GateWaits? Gates { get; init; }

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
            Reached?.Invoke(text);
            // Interrupts, so passing several people in a row says the newest at once rather than a stale queue
            // (by ear 2026-12-01b, #1168).
            announcer.Announce(new Announcement(text, Interrupt: true) { Kind = SpeechKind.Callout });
        }
    }

    /// <summary>Holds on to what is still near reach, lets go of what has been away for <see cref="LeaveMilliseconds"/>,
    /// and returns what newly came into reach, or null for nothing.</summary>
    private string? Entered(FieldView view, long now)
    {
        var examining = examine();
        foreach (var unit in view.Units)
        {
            if ((Nearby.NearReach(view, unit) ||
                    examining && ExamineReach(view, unit, Nearby.HoldDistanceSlack, Nearby.HoldFacingSlack)) &&
                Holding(unit) is { } thing)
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
                Hold(unit, now);
                var line = $"{unit.Name ?? Nearby.KindWord(unit.Kind)}, in reach";
                (entered ??= []).Add(Gates?.For(view, unit) is { } waits ? $"{line}. {waits}" : line);
            }
        }
        if (examining)
        {
            foreach (var unit in view.Units)
            {
                // One the prompt is on is said below, by the prompt.
                if (!(unit.Kind == FieldKind.Person && unit.TalkPrompt) && ExamineReach(view, unit, 0, 0) &&
                    Holding(unit) is null)
                {
                    Hold(unit, now);
                    (entered ??= []).Add($"{unit.Name}, in reach");
                }
            }
        }
        if (Prompted(view, now) is { } on)
        {
            // Which prompt type a person in reach has (#1455): that type 4 is "Listen" is [NEEDS VERIFICATION] by ear
            // against the prompt on screen (docs/findings/field-npc-prompt-type-static.md). Raw holds prompt= and label=.
            log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"reach prompted says={on.Says} id={on.Id ?? "?"} named={on.Name is not null} " +
                $"listen={on.ListenPrompt} check={on.CheckPrompt} {on.Raw}"));
            if (on.Says == NearbyKind.Person && people())
            {
                (entered ??= []).Add($"{on.Spoken}, in reach");
            }
            else if (on.Says == NearbyKind.Examine && examining && Holding(on) is null)
            {
                // Held too, so a named one the examine reach also covers (a names-table thing, not one to check) isn't
                // said again by it once the prompt goes; a thing to check is held by the prompt alone.
                Hold(on, now);
                (entered ??= []).Add($"{on.Name ?? Nearby.KindWord(NearbyKind.Examine)}, in reach");
            }
        }
        return entered is null ? null : string.Join(". ", entered);
    }

    /// <summary>The ground distance within which an examine point counts as in reach for its callout (#1406), before
    /// <see cref="Nearby.CalloutRangeScale"/>: two steps. The game's prompt on a <c>.hittbl</c> volume isn't read yet
    /// (the same prompt slot is filled by <c>fldScriptHit</c> and <c>fldActionHit</c> too,
    /// docs/findings/field-npc-prompt-type-static.md, a route not built), and the volume's size isn't decoded (docs/findings/field-examine-points-name-things-to-examine.md), so this is the
    /// mod's own choice and [NEEDS VERIFICATION] by ear, with the facing and height test of doors and chests.</summary>
    public const double ExamineDistance = 200;

    /// <summary>Whether <paramref name="unit"/> is a named thing to examine within <see cref="ExamineDistance"/> (with
    /// the slacks given): the examine points (<see cref="ExaminePointsGate"/>) and the things named by one
    /// (<see cref="ExamineNamesGate"/>). One the game prompts to check (<see cref="FieldUnit.CheckPrompt"/>) is left
    /// to its prompt.</summary>
    private static bool ExamineReach(FieldView view, FieldUnit unit, double slack, double facingSlack) =>
        unit.Says == NearbyKind.Examine && unit.Name is not null && !(unit.Kind == FieldKind.Person && unit.CheckPrompt) &&
        Nearby.Measure(view.Pose, unit, view.DoorReachValue, slack, facingSlack, Nearby.CalloutRangeScale,
            ExamineDistance).InReach;

    private void Hold(FieldUnit unit, long now)
    {
        var kept = new Held(unit.Kind);
        kept.At(unit, now);
        held.Add(kept);
    }

    /// <summary>The person the game's prompt has just come onto, or null: someone other than the last person it was on,
    /// or the same one after <see cref="LeaveMilliseconds"/> without it. The same prompt slot holds a person to talk to
    /// and a thing stored as a person with another prompt type, which is said as something to examine
    /// (docs/findings/field-npc-prompt-type-static.md; that the other type is "Check" is [NEEDS VERIFICATION]), so this
    /// is either. One the names table calls something else (a door, an item) holds the prompt but isn't said.
    /// </summary>
    private FieldUnit? Prompted(FieldView view, long now)
    {
        var on = view.Units.FirstOrDefault(unit => unit.Kind == FieldKind.Person && unit.TalkPrompt);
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
