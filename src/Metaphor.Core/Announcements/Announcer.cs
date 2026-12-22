namespace Metaphor.Core.Announcements;

/// <summary>Text for the screen reader to speak (glossary: announcement).</summary>
/// <param name="Text">What is said.</param>
/// <param name="Interrupt">Whether it stops what is still being said. False queues it after.</param>
/// <param name="Private">Whether the text is personal data, such as the name the player types (#585): it is spoken but
/// never recorded, so the transcript holds its length only.</param>
public sealed record Announcement(string Text, bool Interrupt, bool Private = false)
{
    /// <summary>What the line is, from which the speech policy (#1326), while on, decides how it is said in place of
    /// <see cref="Interrupt"/>. Null for a call not yet given one: said as today, by <see cref="Interrupt"/>.</summary>
    public SpeechKind? Kind { get; init; }

    /// <summary>Whether the mod's own F2 settings menu said the line (#1462): the speech timing log counts it as menu
    /// whatever the game is doing behind it. Only the log reads it; the speech policy does not.</summary>
    public bool FromSettingsMenu { get; init; }

    /// <summary>Whether the line, waiting its turn, never goes stale (#1326: the battle results).</summary>
    public bool Lasting { get; init; }

    /// <summary>The set the line was sent in (#1385), or null for a line on its own: while the policy holds it waiting,
    /// only a later set of the same source replaces it.</summary>
    public SpeechSet? Set { get; init; }

    /// <summary>Called once, on whatever thread, when the speech policy or a hold drops the line unsaid after holding it
    /// waiting (no longer fitting, replaced, stale, dropped by a focus move or a stop): #1385's first-time tips are heard only once said. Never
    /// called for a line passed on, nor for one filtered as an exact repeat of the line just said.</summary>
    public Action? OnDropped { get; init; }

    /// <summary>Set on a tip (#2490): the voice hold says it only if it still fits, after the lines the player needs now.
    /// Null for any other line.</summary>
    public TipLine? Tip { get; init; }

    /// <summary>The announcement as a record would show it: for a private one, its length only.</summary>
    public override string ToString() => (Private
        ? $"Announcement {{ Private, {Text.Length} characters, Interrupt = {Interrupt}"
        : $"Announcement {{ Text = {Text}, Interrupt = {Interrupt}")
        + (Kind is { } kind ? $", Kind = {kind}" : "") + (Lasting ? ", Lasting" : "")
        + (Set is { } set ? $", Set = {set.Source}" : "") + " }";
}

/// <summary>The one interface every feature hands its announcements to (ADR 0004). Behind it sit the speech backend
/// and, in dev builds, the transcript. Implementations run inside the game, so a failure to speak or to record never
/// throws; only a null announcement, a caller's bug, does.</summary>
public interface IAnnouncer
{
    void Announce(Announcement announcement);
}

/// <summary>An announcer that says nothing: what features speak through when no speech backend could start, so they
/// never need to check.</summary>
public sealed class SilentAnnouncer : IAnnouncer
{
    public void Announce(Announcement announcement)
    {
    }
}

/// <summary>An announcer that only remembers what it was asked to say, in order: for tests.</summary>
public sealed class RecordingAnnouncer : IAnnouncer
{
    private readonly List<Announcement> said = [];

    /// <summary>Every announcement so far, in order.</summary>
    public IReadOnlyList<Announcement> Said => said;

    public void Announce(Announcement announcement) => said.Add(announcement);
}
