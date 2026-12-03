using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Ends the dialogue's scene (#1408) when free roam comes back and holds for <see cref="SettleMilliseconds"/>,
/// once per return. Free roam is the hook layer's read (no menu, no message window, the field's idle scene; game build
/// 548ddc95, Steam 18330018): the most conservative scene boundary the mod already reads. The settle is the field
/// beacon's (#709: free roam read true for a moment between the lines of one scene). That no scene holds free roam that
/// long between its lines, and that one scene doesn't run into the next with no free roam between (a battle or a map
/// change straight after it), is [NEEDS VERIFICATION]: no by-ear session has checked it yet. It reads free roam at most
/// once per <see cref="PollMilliseconds"/> and hands every input read on untouched.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.SpeakerOncePerScene)]
public sealed class SceneEnds : IInputControls
{
    /// <summary>How long free roam must hold before the scene ends: the beacon's settle (#709).</summary>
    public const long SettleMilliseconds = 1000;

    /// <summary>The least time between two reads of free roam.</summary>
    public const long PollMilliseconds = 100;

    private readonly Func<bool> freeRoam;
    private readonly Func<long> milliseconds;
    private readonly Action endScene;
    private readonly Lock gate = new();
    private long? roamingSince;
    private long? lastPoll;
    private bool ended;

    /// <summary>Asks <paramref name="freeRoam"/>, timed by <paramref name="milliseconds"/>, and calls
    /// <paramref name="endScene"/> on each settled return to free roam.</summary>
    public SceneEnds(Func<bool> freeRoam, Func<long> milliseconds, Action endScene)
    {
        ArgumentNullException.ThrowIfNull(freeRoam);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(endScene);
        this.freeRoam = freeRoam;
        this.milliseconds = milliseconds;
        this.endScene = endScene;
    }

    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made)
    {
        Check();
        return buttons;
    }

    /// <inheritdoc/>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Check();
        return keys;
    }

    private void Check()
    {
        bool end;
        lock (gate)
        {
            var now = milliseconds();
            if (lastPoll is { } last && now - last < PollMilliseconds)
            {
                return;
            }
            lastPoll = now;
            if (!freeRoam())
            {
                roamingSince = null;
                ended = false;
                return;
            }
            roamingSince ??= now;
            end = !ended && now - roamingSince >= SettleMilliseconds;
            ended |= end;
        }
        // Outside the lock: the dialogue takes its own.
        if (end)
        {
            endScene();
        }
    }
}
