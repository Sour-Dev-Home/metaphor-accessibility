namespace Metaphor.Core.Announcements;

/// <summary>Low-priority status lines (#1485, the maintainer's decision of 2026-12-04): the area, the date, the mission
/// and "Autosaving" queue behind what is being said and never cut it. Each is a <see cref="SpeechKind.Status"/> line,
/// queued, in a <see cref="SpeechSet"/> of its source's own: while it waits, only a later line of the same source takes
/// its place (a newer area for a waiting area), never one of another source. At their turn, those waiting together are
/// said as one line (#1091).</summary>
public static class StatusLine
{
    /// <summary>The source of the area line.</summary>
    public const string Area = "area";

    /// <summary>The source of the date line.</summary>
    public const string Date = "date";

    /// <summary>The source of the mission line.</summary>
    public const string Mission = "mission";

    /// <summary>The source of "Autosaving".</summary>
    public const string Autosave = "autosave";

    /// <summary>A status line saying <paramref name="text"/> for <paramref name="source"/>; a
    /// <paramref name="lasting"/> one, said once per change, is never dropped as stale while it waits.</summary>
    public static Announcement Of(string text, string source, bool lasting = false) =>
        new(text, Interrupt: false) { Kind = SpeechKind.Status, Set = new SpeechSet(source), Lasting = lasting };
}
