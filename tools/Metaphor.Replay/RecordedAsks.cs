using System.Text;
using System.Text.Json;
using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>The shape of each read's arguments in a recording (#2100): a read is found by its arguments, and one that
/// takes a whole view (<c>Field.ReadOptIn</c>) holds every member of it, so a member added to the view later would make
/// every ask a read the recording lacks. An ask is cut to the members the recording's asks have. One with a member fewer
/// or another value is still another ask.</summary>
public sealed class RecordedAsks
{
    // Each read's objects, by their place in the arguments, with the members seen there.
    private readonly Dictionary<string, Dictionary<string, HashSet<string>>> reads = new(StringComparer.Ordinal);

    /// <summary>Takes the shape of each read in <paramref name="entries"/>.</summary>
    public RecordedAsks(IEnumerable<RecordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        foreach (var entry in entries)
        {
            if (entry.Kind == RecordKind.Read && entry.Args is { } args && args.Contains('{', StringComparison.Ordinal))
            {
                using var document = JsonDocument.Parse(args);
                if (!reads.TryGetValue(entry.Name, out var places))
                {
                    reads[entry.Name] = places = new(StringComparer.Ordinal);
                }
                Learn(places, document.RootElement, "");
            }
        }
    }

    /// <summary><paramref name="args"/> of the read <paramref name="name"/> without the members no recorded ask of it
    /// has, each told to <paramref name="lacked"/> by its place.</summary>
    public string Cut(string name, string args, ICollection<string> lacked)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(lacked);
        if (!args.Contains('{', StringComparison.Ordinal) || !reads.TryGetValue(name, out var places))
        {
            return args;
        }
        using var document = JsonDocument.Parse(args);
        var before = lacked.Count;
        var cut = new StringBuilder(args.Length);
        Write(places, document.RootElement, "", cut, lacked);
        return lacked.Count == before ? args : cut.ToString();
    }

    private static void Learn(Dictionary<string, HashSet<string>> places, JsonElement value, string place)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                Learn(places, item, place + "[]");
            }
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            if (!places.TryGetValue(place, out var members))
            {
                places[place] = members = new(StringComparer.Ordinal);
            }
            foreach (var member in value.EnumerateObject())
            {
                members.Add(member.Name);
                Learn(places, member.Value, $"{place}.{member.Name}");
            }
        }
    }

    // The values' own text is kept, so an ask with nothing cut is the recording's to the letter.
    private static void Write(
        Dictionary<string, HashSet<string>> places, JsonElement value, string place, StringBuilder cut,
        ICollection<string> lacked)
    {
        var first = true;
        switch (value.ValueKind)
        {
            case JsonValueKind.Array:
                cut.Append('[');
                foreach (var item in value.EnumerateArray())
                {
                    Comma();
                    Write(places, item, place + "[]", cut, lacked);
                }
                cut.Append(']');
                break;
            case JsonValueKind.Object:
                var known = places.GetValueOrDefault(place);
                cut.Append('{');
                foreach (var member in value.EnumerateObject())
                {
                    var inner = $"{place}.{member.Name}";
                    if (known?.Contains(member.Name) == false)
                    {
                        if (!lacked.Contains(inner))
                        {
                            lacked.Add(inner);
                        }
                        continue;
                    }
                    Comma();
                    cut.Append('"').Append(JsonEncodedText.Encode(member.Name, RecordJson.Options.Encoder)).Append("\":");
                    Write(places, member.Value, inner, cut, lacked);
                }
                cut.Append('}');
                break;
            default:
                cut.Append(value.GetRawText());
                break;
        }

        void Comma()
        {
            if (!first)
            {
                cut.Append(',');
            }
            first = false;
        }
    }
}
