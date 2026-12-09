using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>How a known list screen's focus is spoken (spec #211): on entering the screen, its heading and the focused
/// item, then on each focus move "item, n of total", each cutting off the last.</summary>
internal static class ListFocus
{
    /// <summary>What to say for <paramref name="change"/> on <paramref name="screen"/>, a list of
    /// <paramref name="count"/> items headed <paramref name="heading"/>, or with no heading when it's null;
    /// <paramref name="label"/> gives an item's text from its position, or null to speak the position alone. Null when
    /// the change is another screen's, a screen left, or a position outside the list.</summary>
    public static Announcement? Of(
        ScreenEvent change, Screen screen, string? heading, int count, Func<int, string?> label)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(label);
        if (change.Screen != screen || change.Change == ScreenChange.Left || change.Index < 0 || change.Index >= count)
        {
            return null;
        }
        // The count here is the caller's own, which may differ from the game's (change.Total).
        var position = change.SayPositions ? $"{change.Index + 1} of {count}" : $"{change.Index + 1}";
        var item = label(change.Index) is { } text ? change.SayPositions ? $"{text}, {position}" : text : position;
        return new Announcement(
            change.Change == ScreenChange.Entered ? Headed(heading, item) : item,
            Interrupt: true)
        {
            Kind = SpeechKind.Navigation,
        };
    }

    /// <summary>The focus's position alone: "n of total", or "n" when the game's count can't be read or can't hold the
    /// focus.</summary>
    public static string Position(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return change.Position();
    }

    /// <summary><paramref name="item"/> after <paramref name="heading"/>, as an entered screen says them, or the item
    /// alone when there is no heading.</summary>
    public static string Headed(string? heading, string item) =>
        string.IsNullOrEmpty(heading) ? item : $"{heading}{Joiner(heading)}{item}";

    // A heading that ends a sentence, such as a dialog's question (#569), is followed by a space, not a comma.
    private static string Joiner(string heading) => heading[^1] is '.' or '?' or '!' ? " " : ", ";
}
