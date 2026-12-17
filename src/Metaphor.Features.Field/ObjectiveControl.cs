using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Features.Field;

/// <summary>The objective key (#652, #724): reads the current map's markers ahead of a press, and on one starts the
/// beacon toward the current objective's nearest marker or waypoint, or says why there is none.
/// <see cref="FieldControls"/> takes the reads and speaks the lines.</summary>
internal sealed class ObjectiveControl(
    ObjectiveGuide objective, IFieldReads field, Func<long> milliseconds, Action<string>? log, Beacon beacon,
    Func<bool> isOn)
{
    private const string UnreadText = "Can't read the field";

    // Asked again after an interruption (#2073), so a story that has moved on gives its new target.
    private readonly BeaconSource source = new(true, isOn, (map, pose) =>
    {
        log?.Invoke(objective.Describe("again", map, pose));
        return objective.Find(map, pose);
    });

    /// <summary>Starts reading the current map's markers ahead of a press. A read that throws does nothing.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it does nothing.")]
    public void Poll()
    {
        try
        {
            objective.Poll(field.MapId, milliseconds());
        }
        catch (Exception)
        {
        }
    }

    /// <summary>The dev-mode record key (#652, #1097): writes <see cref="ObjectiveGuide.Record"/>'s line for the current map
    /// and the player's position to <paramref name="write"/>, and returns what to say. A read that throws is the caller's
    /// to catch.</summary>
    public string Record(Action<string> write)
    {
        var record = objective.Record(field.MapId(), field.ReadPose());
        write(record.Line);
        return record.Entry is null ? ObjectiveGuide.NotRecordedText : ObjectiveGuide.RecordedText;
    }

    // Whether the player's time is free here (#2111); a read that throws says no.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; the press is the cancel it was.")]
    private bool IsFree()
    {
        try
        {
            return field.ReadPose() is { } pose && objective.Find(field.MapId(), pose).Free;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Stops the beacon when it's on, or keeps it on while it is coming back after an interruption, as the guide
    /// key does (#1445, #2073), toward the objective even when that was a thing picked; otherwise starts it toward the
    /// current objective's nearest marker or waypoint, or returns why there is none; with a log, writes the marker walk's
    /// record first. Where the target still has to be picked the beacon says what it can and picks it off the game's
    /// thread (#2040). Where the player's time is free (#2111) it says so, and guidance to a thing picked goes on. While
    /// guidance waits with nothing to guide to (<see cref="Beacon.Held"/>) each press says why, and the wait goes on. A
    /// read that throws starts nothing, and says so only during that wait.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public string? Guide()
    {
        if (beacon.Active)
        {
            if (!beacon.IsFrom(source) && IsFree())
            {
                return ObjectiveFreeTime.Text;
            }
            if (beacon.KeepOn(source))
            {
                return null;
            }
            // Waiting with nothing to guide to makes no sound to switch off (#2111): the press asks as if it were off, and
            // without a target the wait goes on.
            if (!beacon.Held)
            {
                beacon.Stop();
                return null;
            }
        }
        ObjectiveAnswer answer;
        try
        {
            var map = field.MapId();
            var pose = field.ReadPose();
            log?.Invoke(objective.Describe("key", map, pose));
            if (pose is not { } at)
            {
                return UnreadText;
            }
            answer = objective.Find(map, at);
        }
        catch (Exception)
        {
            // While guidance waits a press is always answered; off, the key says nothing, as before.
            return beacon.Held ? UnreadText : null;
        }
        if (answer.Target is { } target)
        {
            beacon.Start(target, source);
            return null;
        }
        if (answer.Choice is { } choice)
        {
            beacon.Start(choice, source);
            return null;
        }
        return answer.Text;
    }
}
