namespace Metaphor.Core.Announcements;

/// <summary>How long a screen reader takes to say a line (#1699): the cap on how long a waiting line trusts a backend
/// whose end of speech comes late or only on the player's next press. NVDA through Prism did both in the by-ear run of
/// 2026-12-05: two battle lines waited 8 to 9 s and a target line went stale.
/// <para>The pace, 60 ms a character, is Arcana's for a screen reader (ChipsAhoiMcCoy/arcana, Zlib, commit
/// 06271adac5, <c>src/ad.cpp</c>, <c>kBoxAutoPerCharS</c>), taken as an idea, no code copied
/// (<c>docs/raw-sources/arcana-screen-reader-pace-2026-12-05.md</c>). Arcana's 2 s floor is not: it times a
/// description box's Auto, not a queue. The margin is ours: of the 56 lines in that run whose end came with no press,
/// 60 ms a character plus 1 s covered 49, the floor's rule 39.</para></summary>
public static class SpeakingEstimate
{
    /// <summary>The backend whose end of speech is capped by the estimate. OneCore is paced by
    /// <see cref="PacedBackend"/> instead, and the others keep their own answer.</summary>
    public const string Backend = "NVDA";

    /// <summary>A screen reader's time per character.</summary>
    public static readonly TimeSpan PerCharacter = TimeSpan.FromMilliseconds(60);

    /// <summary>How long past the estimated end a waiting line still trusts the backend's "speaking".</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(1);

    /// <summary>Whether <paramref name="progress"/> is the speech on <see cref="Backend"/> now, read at each wait so a
    /// change of backend counts.</summary>
    public static bool Applies(ISpeechProgress progress) =>
        progress is SwitchingAnnouncer { BackendName: Backend };

    /// <summary>The estimated time to say <paramref name="text"/>.</summary>
    public static TimeSpan Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return PerCharacter * text.Length;
    }
}
