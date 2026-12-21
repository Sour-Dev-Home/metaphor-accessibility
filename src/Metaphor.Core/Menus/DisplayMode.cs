namespace Metaphor.Core.Menus;

/// <summary>One entry of the game's display-mode list (#2464): the text the Display page's Resolution row shows, which
/// the game formats as <c>"%dx%d"</c>, width then height, into a global buffer of <see cref="MostEntries"/> entries of
/// <see cref="EntryLength"/> bytes; setting 44 is the focused mode's index in it. Game build 548ddc95… (Steam build
/// 18330018), docs/findings/display-mode-list-static.md. A recording lacking a side reads it as 0 (ADR 0035), which no
/// entry gives.</summary>
public sealed record DisplayMode(int Width = 0, int Height = 0)
{
    /// <summary>Bytes per entry: the formatter's buffer size and the index's shift.</summary>
    public const int EntryLength = 0x40;

    /// <summary>The most entries the game fills.</summary>
    public const int MostEntries = 128;

    // Wider than any display's side; more digits is an entry read wrong.
    private const int MostDigits = 5;

    /// <summary>The mode in <paramref name="entry"/>, the bytes from an entry's start: ASCII digits, <c>x</c>, digits,
    /// then a NUL. Null for anything else, such as an entry never filled (all NUL) or a side of 0.</summary>
    public static DisplayMode? Of(ReadOnlySpan<byte> entry)
    {
        var end = entry.IndexOf((byte)0);
        if (end < 0)
        {
            return null;
        }
        var text = entry[..end];
        var cross = text.IndexOf((byte)'x');
        return cross < 0 || Side(text[..cross]) is not { } width || Side(text[(cross + 1)..]) is not { } height
            ? null
            : new DisplayMode(width, height);
    }

    // A side's digits as a positive number, or null.
    private static int? Side(ReadOnlySpan<byte> digits)
    {
        if (digits.Length is 0 or > MostDigits)
        {
            return null;
        }
        var value = 0;
        foreach (var digit in digits)
        {
            if (digit is < (byte)'0' or > (byte)'9')
            {
                return null;
            }
            value = (value * 10) + (digit - '0');
        }
        return value > 0 ? value : null;
    }
}
