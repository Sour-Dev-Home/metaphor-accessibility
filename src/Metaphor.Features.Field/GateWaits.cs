using System.Globalization;
using System.Numerics;

namespace Metaphor.Features.Field;

/// <summary>What a locked door waits for (#2223), said after its nearby-list row and its reach callout:
/// "Waits for a switch, 12 steps north", "Opens from one side only". It comes from the mechanism of
/// <see cref="FieldMechanisms"/> standing within <see cref="Within"/> of the thing, and says only what the data shows:
/// <list type="bullet">
/// <item>"Opens from one side only" when its function asks which side of the door the player is on;</item>
/// <item>"Needs an item" and "opens after a quest" when it tests a bag item or a quest;</item>
/// <item>for each flag it tests that it doesn't set itself and that is off: the switch, chest, pickup or walk-in spot of
/// the same field that sets it, with the nearby list's steps and direction; else, when every script that sets it is a
/// chest or gather point of this field, a person's talk, or a script of another field, that ("waits for a chest", "a
/// talk with someone", "something in another area": chapter 7's warship doors wait on scripts of its other
/// rooms).</item>
/// </list>
/// A flag no such thing sets is left unsaid, and a thing with nothing left to say, an open or unlocked door, or a flag
/// that can't be read says nothing. An item, quest or side isn't read in the game, so it is said while the door is
/// shut. Only the field's units are matched (doors, chests, pickups, objects): lifts and <c>.gmk</c> switches aren't
/// units, so they are never said. A flag that is on counts as done, since every setter turns it on; whether a gate
/// wants its flag on or off isn't read (docs/findings/dungeon-mechanisms-static.md, game build 548ddc95…, Steam build
/// 18330018) and is [NEEDS VERIFICATION], so this is testing until a by-ear session checks it.</summary>
/// <param name="data">The mechanisms.</param>
/// <param name="storyFlag">Reads one flag; null when it can't be read.</param>
/// <param name="on">Whether the line is said, read on each use.</param>
/// <param name="compass">Whether directions are compass points (<see cref="FieldFeature.Compass"/>), read on each use.
/// </param>
/// <param name="clock">Whether other directions are clock hours (#2450, <see cref="FieldFeature.ClockHours"/>), read on
/// each use; words when null.</param>
[Metaphor.Core.Settings.FeatureSetting<ExamineFeature>(ExamineFeature.GateWaits)]
public sealed class GateWaits(
    FieldMechanisms data, Func<int, bool?> storyFlag, Func<bool> on, Func<bool> compass, Func<bool>? clock = null)
{
    /// <summary>How far, in world units, a thing in memory may stand from the data's mechanism: as
    /// <see cref="DoorDestinationsGate.Within"/>, which matched the checked doors to 0.1.</summary>
    public const float Within = DoorDestinationsGate.Within;

    /// <summary>The lock state of a door the game holds unlocked (docs/findings/field-door-open-and-lock-state-static.md,
    /// static only: [NEEDS VERIFICATION] in memory).</summary>
    public const int Unlocked = 2;

    private readonly FieldMechanisms data = data ?? throw new ArgumentNullException(nameof(data));
    private readonly Func<int, bool?> storyFlag = storyFlag ?? throw new ArgumentNullException(nameof(storyFlag));
    private readonly Func<bool> on = on ?? throw new ArgumentNullException(nameof(on));
    private readonly Func<bool> compass = compass ?? throw new ArgumentNullException(nameof(compass));

    /// <summary>When a door the calendar shuts opens (#2208), or null for no such line.</summary>
    public DoorOpenTimes? Opening { get; init; }

    /// <summary>What <paramref name="unit"/> of <paramref name="view"/> waits for, as a sentence without its full stop,
    /// or null when the settings are off or there's nothing the data shows. A door the calendar shuts says when it
    /// opens (<see cref="Opening"/>) instead, with "Shut." first unless <paramref name="shutSaid"/>.</summary>
    public string? For(FieldView view, FieldUnit unit, bool shutSaid = false)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(unit);
        if (Opening?.For(view, unit) is { } opens)
        {
            return shutSaid ? Capital(opens) : $"Shut. {Capital(opens)}";
        }
        if (!on() || view.MapId is not { } map || unit.Kind is FieldKind.Person or FieldKind.Enemy ||
            unit.Door is { } door && (door.Opened || door.Lock == Unlocked))
        {
            return null;
        }
        var here = new Vector3(unit.X, unit.Y, unit.Z);
        var mechanisms = data.OnMap(map);
        var gate = mechanisms
            .Where(m => m.Kind != "trigger" && Vector3.Distance(m.At, here) <= Within)
            .MinBy(m => Vector3.Distance(m.At, here));
        if (gate is null)
        {
            return null;
        }
        var parts = new List<string>();
        if (gate.Side)
        {
            parts.Add("opens from one side only");
        }
        if (gate.Items)
        {
            parts.Add("needs an item");
        }
        if (gate.Quests)
        {
            parts.Add("opens after a quest");
        }
        foreach (var flag in gate.Flags.Where(flag => !gate.Sets.Contains(flag)))
        {
            switch (storyFlag(flag))
            {
                case null:
                    return null;
                case true:
                    continue;
            }
            if (Cause(view, gate, mechanisms, flag) is { } cause && !parts.Contains(cause))
            {
                parts.Add(cause);
            }
        }
        if (parts.Count == 0)
        {
            return null;
        }
        return Capital(string.Join(", ", parts));
    }

    private static string Capital(string line) => char.ToUpperInvariant(line[0]) + line[1..];

    // What turns flag on, as "waits for ...", or null when the data shows nothing the player can do.
    private string? Cause(FieldView view, Mechanism gate, IReadOnlyList<Mechanism> mechanisms, int flag)
    {
        var pose = view.Pose;
        var setter = mechanisms
            .Where(m => m != gate && m.Field == gate.Field && m.Kind is "switch" or "trigger" && m.Sets.Contains(flag))
            .MinBy(m => Ground(pose, m.At));
        if (setter is not null)
        {
            var what = setter.Kind == "trigger" ? "you to pass a spot" : Thing(setter.Name);
            return $"waits for {what}, {Where(pose, setter.At)}";
        }
        var kinds = data.SettersOf(flag).Select(script => ScriptKind(gate.Field, script)).Distinct().ToList();
        return kinds is [{ } kind] ? "waits for " + kind : null;
    }

    // A switch by what its name says it is: a chest or gather point the player uses, else a switch.
    private static string Thing(string name) =>
        name.StartsWith("tbox", StringComparison.Ordinal) ? "a chest"
        : name.StartsWith("gather", StringComparison.Ordinal) ? "a pickup"
        : "a switch";

    // What a setter "script function" is, when the player can tell: a chest or gather point of the gate's own field, a
    // person's talk, or any script of another field (its door, volume or start); null for anything else (the gate's own
    // field's other scripts, a shared helper, the calendar's).
    private static string? ScriptKind(string field, string setter)
    {
        var at = field.StartsWith("f_", StringComparison.Ordinal) ? field[2..] : field;
        var parts = setter.Split(' ');
        if (parts is not [var script, var function])
        {
            return null;
        }
        if (script.StartsWith("npc/", StringComparison.Ordinal) && function.StartsWith("talk", StringComparison.Ordinal))
        {
            return "a talk with someone";
        }
        // A field's scripts end in its number, as tbox/tbox_0153_003 or collision/f_0153_003.
        var of = FieldNumber(script);
        return of is null ? null
            : of != at ? "something in another area"
            : script.StartsWith("tbox/", StringComparison.Ordinal) ? "a chest"
            : script.StartsWith("gather/", StringComparison.Ordinal) ? "a pickup"
            : null;
    }

    // The field number a script's name ends in, "0153_003", or null.
    private static string? FieldNumber(string script)
    {
        const int Length = 8;
        if (script.Length <= Length || script[^(Length + 1)] != '_')
        {
            return null;
        }
        var number = script[^Length..];
        return number[4] == '_' && number.Remove(4, 1).All(char.IsAsciiDigit) ? number : null;
    }

    private static double Ground(FieldPose pose, Vector3 at) =>
        Math.Sqrt(((at.X - pose.X) * (double)(at.X - pose.X)) + ((at.Z - pose.Z) * (double)(at.Z - pose.Z)));

    // "12 steps north", "12 steps ahead" or "12 o'clock, 12 steps", as the nearby list says a row.
    private string Where(FieldPose pose, Vector3 at)
    {
        var steps = Nearby.Steps(Ground(pose, at));
        var bearing = CameraFrame.Bearing(pose, at.X, at.Z);
        return compass()
            ? string.Create(CultureInfo.InvariantCulture,
                $"{steps} {(steps == 1 ? "step" : "steps")} {Nearby.Compass(bearing + CameraFrame.Ahead(pose))}")
            : Directions.Steps(steps, bearing, clock?.Invoke() == true);
    }
}
