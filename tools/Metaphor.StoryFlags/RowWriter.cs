using System.Globalization;
using System.Text.Json;

namespace Metaphor.StoryFlags;

/// <summary>Writes the objective rows' setters as <c>data/objectives/row-setters.json</c> (#1870), for guidance and the
/// oracle (#1871). It holds ids only (script paths, function names, field ids, placed object names, flag numbers),
/// never the <c>Flags.dat</c> names.</summary>
public static class RowWriter
{
    /// <summary>The format's version.</summary>
    public const int Format = 1;

    /// <summary>The game build the data is read from.</summary>
    public const string Build = "548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>The rows and the flags their setters need. A row no event ends is an explicit unknown, with the count
    /// of all unknown <c>BitOn</c> call sites, any of which might.</summary>
    /// <remarks><paramref name="alsoSet"/> is <see cref="RowSetters.AlsoSet(IReadOnlyList{StoryEvent}, IReadOnlyList{RowSetter})"/>. <paramref name="testedUnset"/> lists every flag any script event tests that no event sets, the explicit
    /// unknowns of validation (a).</remarks>
    public static string Json(IReadOnlyList<RowSetter> rows, NeededFlags needed, IReadOnlyList<UnknownSetter> unknowns,
        IReadOnlyList<int> testedUnset, IReadOnlyList<int>? alsoSet = null)
    {
        ArgumentNullException.ThrowIfNull(testedUnset);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(needed);
        ArgumentNullException.ThrowIfNull(unknowns);
        var unknownSets = unknowns.Count(u => u.Call.Call == "BitOn");
        var data = new
        {
            format = Format,
            build = Build,
            generatedBy = "tools/Metaphor.StoryFlags --events --rows, docs/findings/story-events-from-scripts-static.md",
            // Every flag the events that set a row's flag set too (a door's 0x2b2a beside its step), for the probes to
            // watch with the row flags.
            alsoSet = (alsoSet ?? []).Select(Hex),
            rows = rows.Select(r => new
            {
                row = r.Row,
                starts = Hex(r.Starts),
                endedBy = r.EndedBy is { } e ? Hex(e) : null,
                // No event sets endedBy: the setters are those of this later row's flag, which also ends the row.
                later = r.Later is { } later ? Hex(later) : null,
                // Whether an event with a place or a calendar slot is known to end the row (RowSetters.Proof).
                proof = RowSetters.Proof(r),
                // One entry per candidate field of an event (#1871 row 23's clerk is in two fields): consumers treat
                // the list as "any of these sets it".
                setters = r.Setters.SelectMany(s => Places(s).Select(p => new
                {
                    id = s.Node.Id,
                    trigger = s.Trigger,
                    field = p?.Field,
                    @object = p?.Kind,
                    key = p?.Key,
                    names = p?.Names,
                    when = s.Node.When,
                    needs = s.Node.Needs.Select(Hex),
                    needsOff = s.Node.NeedsOff.Select(Hex),
                    calendar = s.Node.Calendar,
                    afterChoice = s.Node.AfterChoice,
                })),
                unknown = r.Setters.Count > 0
                    ? null
                    : new
                    {
                        reason = r.EndedBy is null ? "the table's last row: no later row ends it" : "no event sets it or any later row flag",
                        allUnknownBitOnCallSites = unknownSets,
                    },
            }),
            needed = new
            {
                set = needed.Set.ToDictionary(p => Hex(p.Key), p => p.Value),
                unset = needed.Unset.Select(Hex),
            },
            testedUnset = testedUnset.Select(Hex),
        };
        return JsonSerializer.Serialize(data, Options) + "\n";
    }

    private static IEnumerable<EventPlace?> Places(StoryEvent e) =>
        e.Place is { } place ? place.All().Cast<EventPlace?>() : new EventPlace?[] { null };

    private static string Hex(int flag) => string.Create(CultureInfo.InvariantCulture, $"0x{flag:x}");
}
