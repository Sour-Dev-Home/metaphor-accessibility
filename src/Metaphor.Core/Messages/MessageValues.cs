using System.Globalization;
using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;

namespace Metaphor.Core.Messages;

/// <summary>Fills a line's <c>&lt;V n&gt;</c> and <c>&lt;CLASS 65535 0&gt;</c> from the game's message variables, as
/// the game does (#1974, docs/findings/value-and-class-tags-read-message-variables.md, build 548ddc95…, Steam build
/// 18330018): a value is its slot's int in digits or its serial's message, and an archetype numbered 65535 is slot 0's
/// archetype number, counted from 1, or name serial.
/// <para>Call it only as the game asks for the line or shows it. The game empties a slot as it draws the tag, so later
/// the slot is empty or holds another line's value. A tag whose slot holds nothing usable is left as it is, for the
/// cleaner's stand-in. A string (tag 3) is not read: one may hold the name the player typed (#585).</para></summary>
public sealed partial class MessageValues
{
    // The slot a tag numbered 65535 names.
    private const int ArchetypeSlot = 0;

    private static readonly TextCleaner Plain = new(TextCleanerRules.None);

    private readonly Func<int, int?> numbers;
    private readonly Func<int, int?> serials;
    private readonly MessageSerials messages;
    private readonly Func<bool> archetypesOn;

    /// <param name="numbers">The int message variable slot n holds now, or null.</param>
    /// <param name="serials">The message serial slot n holds now, or null.</param>
    /// <param name="messages">The messages by serial.</param>
    /// <param name="archetypesOn">Whether archetypes say their names, asked at each such tag.</param>
    public MessageValues(
        Func<int, int?> numbers, Func<int, int?> serials, MessageSerials messages, Func<bool> archetypesOn)
    {
        ArgumentNullException.ThrowIfNull(numbers);
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(archetypesOn);
        this.numbers = numbers;
        this.serials = serials;
        this.messages = messages;
        this.archetypesOn = archetypesOn;
    }

    /// <summary><paramref name="text"/> with each value that can be read now in place of its tag.</summary>
    public string Fill(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return RunTimeTag().Replace(text, tag =>
            (tag.Groups["slot"] is { Success: true } slot
                ? Value(int.Parse(slot.Value, CultureInfo.InvariantCulture))
                : archetypesOn() ? Archetype(ArchetypeSlot) : null) ?? tag.Value);
    }

    // A count or a price is never negative, so a negative int is a wrong read.
    private string? Value(int slot) =>
        numbers(slot) is { } number
            ? number >= 0 ? number.ToString(CultureInfo.InvariantCulture) : null
            : serials(slot) is { } serial ? messages.TextOf(serial, Plain) : null;

    private string? Archetype(int slot)
    {
        var serial = numbers(slot) is { } number
            ? number >= 1 ? messages.SerialAt(MessageSerials.ClassNames, number - 1) : null
            : serials(slot);
        return serial is { } name && messages.InFile(name, MessageSerials.ClassNames)
            ? messages.TextOf(name, Plain)
            : null;
    }

    // 65535 is the only run-time number the message files give a CLASS tag.
    [GeneratedRegex(@"<V (?<slot>[0-4])>|<CLASS 65535 0>")]
    private static partial Regex RunTimeTag();
}
