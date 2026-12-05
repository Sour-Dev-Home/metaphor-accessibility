using Metaphor.Core.Features;

namespace Metaphor.Core.Logging;

/// <summary>One thing that happened in a playthrough, for the Debug trail (#1586): what it was
/// (<paramref name="Why"/>, such as <c>battle</c> or <c>talk</c>), an optional name (<paramref name="What"/>) and its
/// details as text pairs, written as the line's <c>data</c> object.</summary>
public sealed record PlaythroughEvent(
    string Why, string? What = null, IReadOnlyList<KeyValuePair<string, string>>? Data = null);

/// <summary>Carries playthrough events from the feature that sees them to the field's Debug trail (#1586), which writes
/// each with where the player is. Debug builds only: <see cref="In"/> gives null without the message log. Raised from
/// any game thread; the trail queues each for its own thread.</summary>
public sealed class PlaythroughEvents
{
    /// <summary>Told each event, on the thread that raised it.</summary>
    public event Action<PlaythroughEvent>? Raised;

    /// <summary>Tells the listeners <paramref name="happened"/>.</summary>
    public void Raise(PlaythroughEvent happened)
    {
        ArgumentNullException.ThrowIfNull(happened);
        Raised?.Invoke(happened);
    }

    /// <summary>The events every module shares, made by the first to ask; null in a build without the message log.
    /// </summary>
    public static PlaythroughEvents? In(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Log is null)
        {
            return null;
        }
        if (context.Find<PlaythroughEvents>() is { } found)
        {
            return found;
        }
        var made = new PlaythroughEvents();
        context.Provide(made);
        return made;
    }
}
