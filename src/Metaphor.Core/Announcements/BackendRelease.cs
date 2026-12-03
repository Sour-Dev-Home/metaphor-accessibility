using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>Quiets and frees a backend that is no longer current; a throw changes nothing, as the move goes on either
/// way.</summary>
internal static class BackendRelease
{
    /// <summary>Stops a backend that is no longer current.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "The old voice failing to stop must not undo the move.")]
    public static void Silence(ISpeechBackend backend)
    {
        try
        {
            backend.StopSpeaking();
        }
        catch (Exception)
        {
            // It may talk on a moment, as before #1331.
        }
    }

    /// <summary>Disposes a backend that is no longer current.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A backend failing to free must not undo the switch.")]
    public static void Release(ISpeechBackend backend)
    {
        try
        {
            backend.Dispose();
        }
        catch (Exception)
        {
            // Dropped either way.
        }
    }
}
