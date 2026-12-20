using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The area description on arrival (#1037, testing): while <c>areaArrival</c> is on, the first time free roam
/// settles on an area the player hasn't been in, its hand-written description (<see cref="AreaDescriptions"/>) is said
/// once, queued behind what is being said, and the area is kept in <see cref="VisitedAreas"/>. An area with no
/// description yet is not kept, so it is described once one is written; while the setting is off nothing is kept, so
/// turning it on later still describes the areas met before. Polled on each read
/// of the keys and the pad, which hand their input on unchanged.
/// <para>Waiting for free roam to settle, so the line never speaks over a scene, is Unseen Desire's rule for its place
/// descriptions on arrival: the Persona 5 Royal accessibility mod by Haru (<c>AquaRose7/unseen-desire</c>, GPL-3.0,
/// commit <c>a849efc9baa7fd12f665f66d782ebe139b64c199</c>, <c>p5r.accessibility/Components/Describe/Describers.cs</c>,
/// <c>PlaceDescriptions.Entered</c> and <c>CanMove</c>; docs/raw-sources/unseen-desire-look-keys-2026-12-19.md). The
/// idea only; no code or text is copied.</para></summary>
[FeatureSetting<FieldFeature>(FieldFeature.AreaArrival)]
public sealed class AreaArrival : IInputControls
{
    /// <summary>How long free roam must hold after it ended before the area is described: the doors gone through wait
    /// as long (<see cref="ExitVisits.SettleMilliseconds"/>), past the arrival banner and a scene's short gaps.</summary>
    public const long SettleMilliseconds = ExitVisits.SettleMilliseconds;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly VisitedAreas visited;
    private readonly Func<bool> on;
    private readonly Func<int, string?> description;
    private readonly IAnnouncer announcer;
    private readonly FreeRoamGate roam;
    private int? handled;

    /// <summary>An arrival that reads <paramref name="field"/>'s map, keeps it in <paramref name="visited"/> and says
    /// <paramref name="description"/>'s line for it through <paramref name="announcer"/>, while <paramref name="on"/>
    /// says the setting is, by <paramref name="milliseconds"/>' clock.</summary>
    public AreaArrival(
        IFieldReads field, VisitedAreas visited, Func<bool> on, Func<int, string?> description, IAnnouncer announcer,
        Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(visited);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.field = field;
        this.visited = visited;
        this.on = on;
        this.description = description;
        this.announcer = announcer;
        roam = new FreeRoamGate(field, SettleMilliseconds, milliseconds);
    }

    /// <summary>One poll: describes the area once free roam has settled on it, the first time only.</summary>
    public void Poll()
    {
        string? line;
        lock (gate)
        {
            if (!on())
            {
                handled = null;
                return;
            }
            var open = roam.Open();
            if (field.MapId() is not { } map || map == handled || !open)
            {
                return;
            }
            handled = map;
            line = visited.Visited(map) ? null : description(map);
            if (line is null || !visited.Mark(map))
            {
                return;
            }
        }
        announcer.Announce(new Announcement(line, Interrupt: false) { Kind = SpeechKind.Notice });
    }

    /// <summary>Polls, and hands the pad's buttons on unchanged.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        Poll();
        return buttons;
    }

    /// <summary>Polls, and hands the keys on unchanged.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Poll();
        return keys;
    }
}
