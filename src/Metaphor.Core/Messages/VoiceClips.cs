using System.Text.RegularExpressions;

namespace Metaphor.Core.Messages;

/// <summary>Whether a message's voice clip reads the whole line (#551). The rule comes from the clip family survey in
/// docs/findings/voice-clip-families.md (PR #552), approved by the maintainer on #551 on 2026-11-20: only the families
/// below are full readings; every other clip (<c>v_co_</c>, <c>v_en_</c>, <c>v_fm</c>, <c>v_tr_travel_voice</c>, or
/// one not seen) is a reused generic sound, so the line counts as unvoiced and its text is read. The narrator's day cards
/// and the game-over lines are the exception (#2528): their clips are named <c>v_co_</c> but run as long as a full
/// reading, so they are listed by number (the same finding, "The narrator's cards"). Dialogue and the corner lines
/// (#1245) both use it.</summary>
public static partial class VoiceClips
{
    [GeneratedRegex("""<VOICE\s+"(?<clip>[^"]*)"\s*>""", RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    [GeneratedRegex("^(v_e[0-9]|v_f[0-9]|v_BE_|v_du_|v_br_|v_tr_nar)", RegexOptions.CultureInvariant)]
    private static partial Regex FullReading();

    // Each is on one message only and runs 306 to 708 ms a word; the same speaker's barks have a median of 45.
    [GeneratedRegex(
        "^(v_co_51(219|220|224|226|234|235|236|30[0-6]|308|311)_c051|v_co_680(1[7-9]|2[0-2])_c068)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex NarratorCard();

    // One clip for several day counts, so its voice can't say the number.
    [GeneratedRegex("^v_co_51(217|307|309)_c051$", RegexOptions.CultureInvariant)]
    private static partial Regex DayCountCard();

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex AnyTag();

    /// <summary>True when the message carries a VOICE tag whose clip is a full reading of the line.</summary>
    public static bool ReadsTheWholeLine(string message)
    {
        var clips = Clips(message);
        return clips.Any(clip => FullReading().IsMatch(clip) || NarratorCard().IsMatch(clip))
            || (clips.Any(DayCountCard().IsMatch) && !Words(message).Any(char.IsDigit));
    }

    /// <summary>The day count a narrator's card shows but its clip can't say, as the message writes it ("7 days
    /// remain."): what follows its last ellipsis, when that holds a number. Null for any other line, and for a language
    /// that writes the card otherwise, whose whole text is then read.</summary>
    public static string? UnvoicedCount(string message)
    {
        if (!Clips(message).Any(DayCountCard().IsMatch))
        {
            return null;
        }
        var words = Words(message);
        var end = Math.Max(words.LastIndexOf("...", StringComparison.Ordinal) + 2, words.LastIndexOf('…'));
        var count = end > 1 ? words[(end + 1)..].Trim() : "";
        return count.Any(char.IsDigit) ? count : null;
    }

    private static string Words(string message) => AnyTag().Replace(message, "");

    /// <summary>The clip names of the message's VOICE tags, in order (#1015's script table).</summary>
    public static IReadOnlyList<string> Clips(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return [.. Tag().Matches(message).Select(tag => tag.Groups["clip"].Value)];
    }
}
