using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue;

/// <summary>A line the game asked for while the line before it was still up (#1759): the game keeps the request and
/// shows the line later, so it is kept here until it shows. If no show comes within <see cref="Limit"/> it is said
/// anyway: a line said early is better than one lost. A request alone waits only <see cref="AnswerLimit"/> for the window's
/// answer, which comes in the same call. Safe from any game thread.</summary>
/// <param name="time">Times the limits: the mod's clock (#1872).</param>
/// <param name="say">Says a line whose show never came.</param>
public sealed class EarlyLine(TimeProvider time, Action<GameMessage> say)
{
    /// <summary>How long a line waits for its show. The longest wait seen is 3.4 s; the game waits for the voice and the
    /// player's confirm, so it can be longer.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    /// <summary>How long a request waits for the window to show or keep its line, in case that is never seen: the two
    /// came at most 8 ms apart in the sessions.</summary>
    public static readonly TimeSpan AnswerLimit = TimeSpan.FromMilliseconds(250);

    private readonly Lock gate = new();
    private GameMessage? kept;
    private ITimer? timer;
    private int id;

    /// <summary>Keeps <paramref name="message"/> until <see cref="Take"/>, or for <see cref="Limit"/> from when the window
    /// <paramref name="answered"/> that it keeps it too. Returns another line it takes the place of, which the caller
    /// says, or null.</summary>
    public GameMessage? Keep(GameMessage message, bool answered)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (gate)
        {
            var before = Clear();
            kept = message;
            var mine = id;
            timer = time.CreateTimer(
                _ => Expire(mine), null, answered ? Limit : AnswerLimit, Timeout.InfiniteTimeSpan);
            return before?.Label == message.Label ? null : before;
        }
    }

    /// <summary>Stops keeping the line with <paramref name="label"/>, if it is the one kept.</summary>
    public void Drop(string label)
    {
        lock (gate)
        {
            if (kept?.Label == label)
            {
                Clear();
            }
        }
    }

    /// <summary>Stops keeping the line and returns it, or null when none is kept.</summary>
    public GameMessage? Take()
    {
        lock (gate)
        {
            return Clear();
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "It runs on a timer thread, where an exception nobody catches ends the game.")]
    private void Expire(int expired)
    {
        GameMessage? message;
        lock (gate)
        {
            // Shown, or another kept, as the timer fired.
            if (expired != id)
            {
                return;
            }
            message = Clear();
        }
        if (message is null)
        {
            return;
        }
        try
        {
            say(message);
        }
        catch (Exception)
        {
        }
    }

    private GameMessage? Clear()
    {
        var message = kept;
        kept = null;
        id++;
        timer?.Dispose();
        timer = null;
        return message;
    }
}
