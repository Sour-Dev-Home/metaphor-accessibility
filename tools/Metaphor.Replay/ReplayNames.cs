using Metaphor.Core.Logging;
using Metaphor.Core.Messages;
using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>The player's name in a replay (#1991). A recording has <see cref="LogScrubber.Name"/> where the name, or a
/// word spelled like it, stood. In a message's text that stand-in has the shape of one of the game's own tags, so the
/// mod cleaned it away and said a line without the word the live run said. A replay runs on a plain word instead, and
/// gives the stand-in back in the lines it reports.</summary>
public static class ReplayNames
{
    /// <summary>The word the replayed mod sees for the name: letters only, so nothing reads it as a tag, one of them outside base64, so bytes
    /// the scrubber cut a name from stay unreadable rather than decode to others, and in no
    /// message of the game's that a recording has held.</summary>
    public const string Word = "Qnam\u00e9";

    private const string TypedName = "Names.TypedName";

    /// <summary><paramref name="entries"/> with the name's stand-in as <see cref="Word"/>.</summary>
    public static IReadOnlyList<RecordEntry> Plain(IReadOnlyList<RecordEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return [.. entries.Select(entry => entry with
        {
            Args = Replace(entry.Args),
            Value = entry is { Kind: RecordKind.Read, Name: TypedName } ? Typed(entry.Value) : Replace(entry.Value),
        })];
    }

    /// <summary><paramref name="line"/> as the recording writes it: the stand-in for the name.</summary>
    public static string StandIn(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Replace(Word, LogScrubber.Name, StringComparison.Ordinal);
    }

    private static string? Replace(string? json) => json?.Replace(LogScrubber.Name, Word, StringComparison.Ordinal);

    // The typed-name field's own bytes: one 32-bit unit a character, zeros after it.
    private static string? Typed(string? json)
    {
        if (json is null || RecordJson.Read<byte[]>(json) is not { } field
            || TypedNameText.Decode(field) != LogScrubber.Name)
        {
            return json;
        }
        Array.Clear(field);
        System.Text.Encoding.UTF32.GetBytes(Word, field);
        return RecordJson.Of(field);
    }
}
