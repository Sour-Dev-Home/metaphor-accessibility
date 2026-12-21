using System.Text.RegularExpressions;
using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>Where an event happens: the field (<c>f_0150_004</c>) and, when a table links the function, the object:
/// its kind (<c>volume</c>, <c>door</c>, <c>npc</c>, <c>gimmick</c>) and the key #1869's world model files it under
/// (<c>volumes[].function</c>, <c>doors[].name</c>), with the placed names (a volume's collision names, a talk's NPCs).
/// </summary>
public sealed record EventPlace(string Field, string? Kind = null, string? Key = null, IReadOnlyList<string>? Names = null)
{
    /// <summary>The other fields that hold the same event (#1871 row 23: an NPC script several fields' tables name),
    /// each a candidate place besides this one; empty when the event has one.</summary>
    public IReadOnlyList<EventPlace> Also { get; init; } = [];

    /// <summary>For a helper placed on the things whose functions call it, those functions (#2397: <c>suimencheck</c>,
    /// which levers <c>s_1</c> to <c>s_6</c> call; <c>DNG_G_D7_NPC_TALKEDEVENT</c>, which an NPC's <c>talk01</c> calls).
    /// It runs after them, so it reads what they set. Null for an event its thing runs itself.</summary>
    public IReadOnlyList<string>? CalledBy { get; init; }

    /// <summary>This place and <see cref="Also"/>: every candidate, the first this one.</summary>
    public IEnumerable<EventPlace> All() => [this, .. Also];
}

/// <summary>One story event (#1870): a guarded block of a script function, what sets it off and where.</summary>
/// <param name="Node">The block: the flags it needs, sets and clears, its scenes, its calendar slot.</param>
/// <param name="Place">The field and object, or null when the script belongs to none.</param>
/// <param name="Trigger"><c>walk-in</c>, <c>interact</c> or <c>volume</c> (a hit-table row of kind 1, 2 or another),
/// <c>talk</c>, <c>entry</c> (a field's <c>init</c>), <c>calendar</c> (a scheduler slot), <c>scene</c> (an event
/// script), <c>battle</c>, <c>menu</c> (a UI script), the script folder (<c>gimmick</c>, <c>tbox</c>, ...) for an object no
/// table here links, or <c>call</c> for a function no table names (a helper, or code something else calls).</param>
public sealed record StoryEvent(StoryNode Node, string Trigger, EventPlace? Place)
{
    /// <summary>The entry-script functions the block's function registers as the battle its enemies start
    /// (<c>FldEntryEnemyCheckScript_Register</c>: map 189's lever <c>s_3</c> registers <c>e_2</c>, #2397); empty for
    /// none.</summary>
    public IReadOnlyList<string> Registers { get; init; } = [];
}

/// <summary>A flag call no static read names, at its call site, with the number of scripts holding the same one (a
/// library each field's script includes counts once per script). <see cref="Code"/> fingerprints the function's
/// instructions, so two functions that only share a name stay apart.</summary>
public sealed record UnknownSetter(string Script, string Function, UnknownFlag Call, int Scripts = 1)
{
    /// <summary>A hash of the function's instructions.</summary>
    public int Code { get; init; }
}

/// <summary>The tables that link script functions to triggers, by field (<c>f_0150_004</c>).</summary>
public sealed class TriggerTables
{
    /// <summary>Each field's hit-table rows.</summary>
    public Dictionary<string, IReadOnlyDictionary<string, HitRow>> Hits { get; } = new(StringComparer.Ordinal);

    /// <summary>Each field's door names.</summary>
    public Dictionary<string, IReadOnlySet<string>> Doors { get; } = new(StringComparer.Ordinal);

    /// <summary>Each field's <c>.gmk</c> record names (#1870): a gimmick script function of the same name on the same
    /// field is that record's.</summary>
    public Dictionary<string, IReadOnlySet<string>> Gimmicks { get; } = new(StringComparer.Ordinal);

    /// <summary>Each NPC script's talks, by script name, with the fields whose tables name them.</summary>
    public Dictionary<string, List<(string Field, NpcTalk Talk)>> Talks { get; } = new(StringComparer.Ordinal);
}

/// <summary>Assigns each story node its trigger and place from its script's folder and the trigger tables.</summary>
public static partial class StoryEvents
{
    [GeneratedRegex("([0-9]{4})_([0-9]{3})", RegexOptions.CultureInvariant)]
    private static partial Regex FieldNumber();

    /// <summary>The field a script's file name holds (<c>f_0150_004</c> for <c>door_0150_004.cnut</c> or
    /// <c>npc_0150_004_KING_01.cnut</c>), or null.</summary>
    public static string? FieldOf(string script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var match = FieldNumber().Match(Path.GetFileNameWithoutExtension(script));
        return match.Success ? $"f_{match.Groups[1].Value}_{match.Groups[2].Value}" : null;
    }

    /// <summary>The event for <paramref name="node"/>; see <see cref="StoryEvent"/>. <paramref name="callers"/> gives, by
    /// function, the functions of the node's own script that call it: a gimmick script's helper that only its gimmick
    /// records call (<c>gimmick_0155_005</c>'s <c>suimencheck</c>, which <c>s_1</c> to <c>s_6</c> call, game build
    /// 548ddc95) is placed on those records, as <c>gimmick</c> with the first as key and all as names, and an NPC script's
    /// helper its talk calls (<c>DNG_G_D7_NPC_TALKEDEVENT</c>) on that talk (#2397).</summary>
    public static StoryEvent For(
        StoryNode node, TriggerTables tables, IReadOnlyDictionary<string, IReadOnlyList<string>>? callers = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(tables);
        var kind = ScriptInventory.Kind(node.Script);
        var field = FieldOf(node.Script);
        var place = field is null ? null : new EventPlace(field);
        var function = node.Function;
        switch (kind)
        {
            case "field/collision" when field is not null && tables.Hits.TryGetValue(field, out var hits):
                var rows = hits.Where(h => h.Value.Function == function).OrderBy(h => h.Key, StringComparer.Ordinal).ToList();
                if (rows.Count == 0)
                {
                    break;
                }
                var kinds = rows.Select(r => r.Value.Kind).Distinct().ToList();
                var trigger = kinds is [2] ? "interact" : kinds is [1] ? "walk-in" : "volume";
                return new(node, trigger, new(field, "volume", function, [.. rows.Select(r => r.Key)]));
            case "field/init" when field is not null && function == "init":
                return new(node, "entry", place);
            case "field/door" when field is not null && tables.Doors.TryGetValue(field, out var doors) &&
                doors.Contains(function):
                return new(node, "interact", new(field, "door", function, [function]));
            case "field/gimmick" when field is not null && tables.Gimmicks.TryGetValue(field, out var gimmicks) &&
                gimmicks.Contains(function):
                return new(node, "gimmick", new(field, "gimmick", function, [function]));
            case "field/gimmick" when field is not null && tables.Gimmicks.TryGetValue(field, out var records) &&
                callers is not null && callers.TryGetValue(function, out var by) &&
                by.Where(records.Contains).Order(StringComparer.Ordinal).ToList() is [var first, ..] used:
                return new(node, "gimmick", new(field, "gimmick", first, used) { CalledBy = used });
            case "field/npc" when tables.Talks.TryGetValue(Path.GetFileNameWithoutExtension(node.Script), out var talks):
                var named = talks.Where(t => t.Talk.Function == function).ToList();
                // A helper of the NPC's own script that its talk calls runs on that talk (#2397).
                var talkers = named.Count == 0 && callers is not null && callers.TryGetValue(function, out var calling)
                    ? calling.Where(caller => talks.Any(t => t.Talk.Function == caller)).ToList()
                    : null;
                if (talkers is { Count: > 0 })
                {
                    named = [.. talks.Where(t => talkers.Contains(t.Talk.Function))];
                }
                if (named.Count == 0)
                {
                    break;
                }
                var (talkField, talk) = named[0];
                // Every field whose table names the talk is a candidate place; the first stays the primary.
                var others = named.Skip(1).Where(t => t.Field != talkField).GroupBy(t => t.Field, StringComparer.Ordinal)
                    .Select(g => new EventPlace(g.Key, "npc", g.First().Talk.Script, g.First().Talk.Npcs)).ToList();
                return new(node, "talk", new EventPlace(talkField, "npc", talk.Script, talk.Npcs) { Also = others, CalledBy = talkers is { Count: > 0 } ? talkers : null });
            case "scheduler/script" when node.When is not null:
                return new(node, "calendar", null);
            case "event/script":
                return new(node, "scene", place);
            case var battle when battle.StartsWith("battle/", StringComparison.Ordinal):
                return new(node, "battle", place);
            case var ui when ui.StartsWith("ui/", StringComparison.Ordinal) || ui.StartsWith("game/", StringComparison.Ordinal):
                return new(node, "menu", place);
            case "field/gimmick" or "field/tbox" or "field/gather" or "field/obj" or "field/gem" or "field/enemy" or
                "field/mob" or "field/entry" or "field/hour":
                return new(node, kind["field/".Length..], place);
        }
        return new(node, "call", place);
    }
}
