using System.Buffers.Binary;
using System.Text;
using Metaphor.Core.Messages;

namespace Metaphor.Core;

/// <summary>The text a UI text pane shows (#1975), read through its text element (<see cref="PaneDrawn.Element"/>), kept
/// here so it is tested without the game. On build 548ddc95 (Steam build 18330018) the element is a
/// <c>fw::font::FontElem</c>; the object its <see cref="StringOffset"/> points at starts with a vector's begin and end
/// pointers to 32-bit code points, as the message log's strings do (<see cref="MessageLogRows"/>). Evidence:
/// docs/findings/ui-text-pane-text-static.md.</summary>
public static class PaneText
{
    /// <summary>The <c>FontElem</c> vtable, from the module's base.</summary>
    public const long ElementVtable = 0x23622b8;

    /// <summary>The string object's pointer, in the element.</summary>
    public const int StringOffset = 0xf0;

    /// <summary>Where the text is, as the message log's <c>pane</c> records name it.</summary>
    public const string At = "elem+0xf0";

    /// <summary>The text of the element at <paramref name="element"/>, or null when there is none, it is of another
    /// class, or any of it can't be read. <paramref name="read"/> reads that many bytes at an address, or null.
    /// </summary>
    public static string? Read(long element, long moduleBase, Func<long, int, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (element == 0 ||
            read(element, StringOffset + sizeof(long)) is not { } fields ||
            BinaryPrimitives.ReadInt64LittleEndian(fields) != moduleBase + ElementVtable ||
            BinaryPrimitives.ReadInt64LittleEndian(fields.AsSpan(StringOffset)) is var text && text == 0 ||
            read(text + MessageLogRows.TextBeginOffset, 2 * sizeof(long)) is not { } vector)
        {
            return null;
        }
        var begin = BinaryPrimitives.ReadInt64LittleEndian(vector);
        var end = BinaryPrimitives.ReadInt64LittleEndian(vector.AsSpan(sizeof(long)));
        return MessageLogRows.TextLength(begin, end) is { } length && read(begin, length) is { } units
            ? Decode(units)
            : null;
    }

    /// <summary>The text of <paramref name="units"/>, UTF-32LE: line breaks kept, one between lines that hold text;
    /// other runs of spaces as one space; zeros, controls, private-use glyphs (such as button icons) and invalid units
    /// left out. Null when nothing is left. Unlike <see cref="MessageLogRows.Decode"/> a zero doesn't end it, as it
    /// doesn't end the game's own glyph loop.</summary>
    public static string? Decode(ReadOnlySpan<byte> units)
    {
        var text = new StringBuilder(units.Length / 4);
        char? gap = null;
        for (var at = 0; at + 4 <= units.Length; at += 4)
        {
            var unit = BinaryPrimitives.ReadUInt32LittleEndian(units[at..]);
            if (unit is '\n' or '\r')
            {
                gap = '\n';
            }
            else if (unit is ' ' or '\t' or 0xA0 or 0x3000)
            {
                gap ??= ' ';
            }
            else if (Rune.IsValid(unit) && !MessageLogRows.IsLeftOut(new Rune(unit)))
            {
                if (gap is { } between && text.Length > 0)
                {
                    text.Append(between);
                }
                gap = null;
                text.Append(new Rune(unit).ToString());
            }
        }
        return text.Length == 0 ? null : text.ToString();
    }
}
