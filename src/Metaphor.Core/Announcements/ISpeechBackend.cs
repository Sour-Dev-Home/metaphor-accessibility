namespace Metaphor.Core.Announcements;

/// <summary>One started speech backend: a Prism backend in the hook layer, a fake in tests. Statuses are
/// <c>PrismError</c> values, 0 for success (<c>docs/raw-sources/prism-output-braille-2026-11-16.md</c>).</summary>
public interface ISpeechBackend : IDisposable
{
    /// <summary>The backend's name for the log, such as NVDA or OneCore.</summary>
    string Name { get; }

    /// <summary>Speaks the text and sends it to braille where the backend can.</summary>
    int Output(string text, bool interrupt);

    /// <summary>Speaks the text.</summary>
    int Speak(string text, bool interrupt);

    /// <summary>Stops what is being said, as an interrupting line does before its text, and says nothing after
    /// (<c>docs/raw-sources/prism-backend-stop-2026-11-21.md</c>).</summary>
    int StopSpeaking();

    /// <summary>Whether it is speaking now, or null when this backend can't tell (#1109,
    /// <see cref="ISpeechProgress.IsSpeaking"/>).</summary>
    bool? IsSpeaking() => null;
}
