using System.Text;

namespace Metaphor.Core.Messages;

/// <summary>One row of the game's message log (#685): its speaker as the row shows it, or null when it shows none, and
/// its text, its strings joined by spaces. <paramref name="IsChoice"/> is set for the player's own choice: its row has the
/// choice byte at +0x11e set and the picked option's index at +0x118 (docs/findings/message-log-rows-utf32.md).</summary>
public sealed record MessageLogRow(string? Speaker, string Text, bool IsChoice = false);

/// <summary>Reads the game's message log's rows (#685).</summary>
public interface IMessageLogRows
{
    /// <summary>Row <paramref name="index"/> of the log whose cursor is <paramref name="manager"/>, or null when it
    /// can't be read or holds no text.</summary>
    MessageLogRow? RowAt(long manager, int index);
}

/// <summary>Where the message log keeps its rows and how their text is stored (#685), kept here so they are tested
/// without the game. On build 548ddc95… (Steam build 18330018): the log's layout object at <see cref="LayoutOffset"/>
/// holds 30 rows of <see cref="RowLength"/> bytes from <see cref="RowsOffset"/>; each row is a count at
/// <see cref="StringCountOffset"/> of up to 15 <c>shared_ptr&lt;fw::font::StringData&gt;</c> from
/// <see cref="StringsOffset"/>, and the speaker's at <see cref="SpeakerOffset"/>. A <c>StringData</c> starts with a
/// vector's begin and end pointers to 32-bit units; that they are UTF-32LE code points ended by a zero is our reading
/// of their lengths and of the game's other message text (docs/findings/message-log-rows-utf32.md), and is
/// <c>[NEEDS VERIFICATION]</c> by ear.</summary>
public static class MessageLogRows
{
    /// <summary>The layout object's pointer, in the log.</summary>
    public const int LayoutOffset = 0x20;

    /// <summary>The first row, in the layout object: its 30-row array at <c>+0x28e20</c> plus the array's own header.
    /// </summary>
    public const int RowsOffset = 0x28e20 + 0x10;

    /// <summary>A row's length.</summary>
    public const int RowLength = 0x120;

    /// <summary>How many rows the log keeps.</summary>
    public const int RowCount = 30;

    /// <summary>The row's string count, in the row.</summary>
    public const int StringCountOffset = 0x8;

    /// <summary>The first string's <c>shared_ptr</c>, in the row; each next one is <see cref="StringStride"/> on.</summary>
    public const int StringsOffset = 0x10;

    /// <summary>The distance between two strings' <c>shared_ptr</c>s.</summary>
    public const int StringStride = 0x10;

    /// <summary>The most strings a row holds.</summary>
    public const int MaxStrings = 15;

    /// <summary>The speaker's <c>shared_ptr</c>, in the row; null when the row shows no speaker.</summary>
    public const int SpeakerOffset = 0x100;

    /// <summary>The byte set when the row has a speaker; the speaker's pointer isn't cleared when it has none.</summary>
    public const int SpeakerFlagOffset = 0x110;

    /// <summary>The chosen option's index among the row's strings, an <c>int</c>, when <see cref="ChoiceFlagOffset"/>
    /// is set.</summary>
    public const int ChosenOffset = 0x118;

    /// <summary>The byte set when the row is a reply choice, its strings the options.</summary>
    public const int ChoiceFlagOffset = 0x11e;

    /// <summary>The vector's begin pointer, in a <c>StringData</c>; its end pointer is 8 bytes on.</summary>
    public const int TextBeginOffset = 0x0;

    /// <summary>The most bytes read of one string: 1024 units, far more than a log line holds.</summary>
    public const int MaxTextBytes = 4096;

    /// <summary>The address of row <paramref name="index"/> in the layout object at <paramref name="layout"/>, or null
    /// when the index is outside the rows.</summary>
    public static long? RowAddress(long layout, int index) =>
        index is >= 0 and < RowCount && layout != 0 ? layout + RowsOffset + ((long)index * RowLength) : null;

    /// <summary>How many bytes of a string to read from its vector's begin and end pointers: whole units, at most
    /// <see cref="MaxTextBytes"/>; null when the vector is empty or its pointers are reversed, null or outside user address space.</summary>
    public static int? TextLength(long begin, long end)
    {
        if (!IsUserAddress(begin) || !IsUserAddress(end) || end <= begin)
        {
            return null;
        }
        // Both are in user space, so the subtraction can't overflow.
        var whole = (int)Math.Min(end - begin, MaxTextBytes) & ~3;
        return whole > 0 ? whole : null;
    }

    // The first 64 KiB are never mapped; x64 Windows user space ends below 0x7FFF'FFFF'0000.
    private static bool IsUserAddress(long address) => address is >= 0x10000 and <= 0x7FFF_FFFE_FFFF;

    /// <summary>A string's text from its UTF-32LE units, up to the first zero: line breaks and tabs as spaces, runs of
    /// spaces as one, and controls, private-use glyphs (such as button icons) and invalid units left out; null when
    /// nothing is left.</summary>
    public static string? Decode(ReadOnlySpan<byte> units)
    {
        var text = new StringBuilder(units.Length / 4);
        var space = false;
        for (var at = 0; at + 4 <= units.Length; at += 4)
        {
            var unit = BitConverter.ToUInt32(units.Slice(at, 4));
            if (unit == 0)
            {
                break;
            }
            if (unit is '\n' or '\r' or '\t' or ' ' or 0x3000)
            {
                space = text.Length > 0;
                continue;
            }
            if (unit > 0x10FFFF || !Rune.IsValid(unit) || IsLeftOut(new Rune(unit)))
            {
                continue;
            }
            if (space)
            {
                text.Append(' ');
                space = false;
            }
            text.Append(new Rune(unit).ToString());
        }
        return text.Length == 0 ? null : text.ToString();
    }

    /// <summary>A row from its speaker's text and its strings' texts, any of them null when unread: null when no
    /// string has text. A reply choice's row, with <paramref name="chosen"/> one of its strings, is that option alone;
    /// that the strings are the options and the index the one picked is our reading of the row build
    /// (docs/findings/message-log-rows-utf32.md), <c>[NEEDS VERIFICATION]</c>.</summary>
    public static MessageLogRow? Row(string? speaker, IReadOnlyList<string?> strings, int? chosen = null)
    {
        ArgumentNullException.ThrowIfNull(strings);
        var isChoice = chosen is { } picked && picked >= 0 && picked < strings.Count;
        var said = isChoice ? [strings[chosen!.Value]] : strings;
        var text = string.Join(' ', said.Where(one => !string.IsNullOrEmpty(one)));
        return text.Length == 0 ? null : new MessageLogRow(string.IsNullOrEmpty(speaker) ? null : speaker, text, isChoice);
    }

    /// <summary>Whether <paramref name="rune"/> is no text to say or record: a control, a format character or a
    /// private-use glyph, such as a button icon.</summary>
    internal static bool IsLeftOut(Rune rune) => Rune.GetUnicodeCategory(rune) is
        System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.PrivateUse or
        System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.Surrogate;
}
