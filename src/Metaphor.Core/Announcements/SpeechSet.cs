namespace Metaphor.Core.Announcements;

/// <summary>Lines sent as one set (#1385, the maintainer's decision of 2026-12-03): a settings reload's lines, a win's
/// results, its level-ups or rank-ups, an action's hit lines. A caller makes one set and puts it on each of its lines
/// (<see cref="Announcement.Set"/>). While the speech policy holds them waiting, no line replaces a line of the set,
/// except a line of a later set from the same <see cref="Source"/>, which replaces the set's waiting lines of its kind.
/// Two sets are the same only when they are the same object.</summary>
/// <param name="source">What sends the set, such as "hits": a later set of the same source replaces this one.</param>
public sealed class SpeechSet(string source)
{
    /// <summary>What sends the set.</summary>
    public string Source { get; } = !string.IsNullOrWhiteSpace(source)
        ? source
        : throw new ArgumentException("A speech set needs a source.", nameof(source));

    /// <inheritdoc/>
    public override string ToString() => $"SpeechSet {{ {Source} }}";
}
