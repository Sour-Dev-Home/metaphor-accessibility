using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Features.Field;

/// <summary>The objective key (#652, #724): reads the current map's markers ahead of a press, and on one starts the
/// beacon toward the current objective's nearest marker or waypoint, or says why there is none.
/// <see cref="FieldControls"/> takes the reads and speaks the lines.</summary>
internal sealed class ObjectiveControl(
    ObjectiveGuide objective, IFieldReads field, Func<long> milliseconds, Action<string>? log, Beacon beacon)
{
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

    /// <summary>Starts the beacon toward the current objective's nearest marker or waypoint, in place of any target
    /// before, or returns why there is none; with a log, writes the marker walk's record first. A read that throws
    /// starts nothing and says nothing.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public string? Guide()
    {
        ObjectiveAnswer answer;
        try
        {
            var map = field.MapId();
            var pose = field.ReadPose();
            log?.Invoke(objective.Describe("key", map, pose));
            if (pose is not { } at)
            {
                return "Can't read the field";
            }
            answer = objective.Find(map, at);
        }
        catch (Exception)
        {
            return null;
        }
        if (answer.Target is { } target)
        {
            beacon.Start(target);
            return null;
        }
        return answer.Text;
    }
}
