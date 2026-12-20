using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Plays the new-archetype sound, then says "New archetype for Strohl: Warrior", queued, when a member gains
/// an archetype (#625; the maintainer's "a short sound cue plus 'New archetype: &lt;name&gt;'", 2026-11-22, with the
/// member added). Learns within <see cref="Burst"/> of the first are one sound and one line: a bond's rank-up and the
/// previous round's royal classes learn one class for every member in one loop, so several members drop the member
/// ("New archetype: Warrior") and several classes are named together ("New archetypes: Warrior, Knight"). The class ID
/// is the class's position in <see cref="MessageSerials.ClassNames"/> counted from 1; a class without a spoken name,
/// or a member without one, is left out of the line. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the ID-to-name mapping is from the 2026-12-01 Debug session, where
/// all seven party members' current class IDs plus 1081 were the seven class serials the party menu fetched
/// (docs/findings/class-id-is-class-name-position.md); the loops are in
/// docs/findings/archetype-gain-paths-static.md, which also shows the story's awakenings learning through
/// <c>FldPresetCharaArchitype</c>, not <c>LearnClass</c>. What the game says itself then is
/// <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.NewArchetype)]
public sealed class NewArchetypeNotice(
    MessageSerials serials, TextCleaner cleaner, IAnnouncer announcer, Func<int, string?> nameOf, ICuePlayer cues,
    TimeProvider time) : IArchetypeLearnObserver
{
    /// <summary>How long after the first learn a burst's later learns still join its line. The game's loops run in
    /// one call on one thread, so a short window holds a whole burst.</summary>
    public static readonly TimeSpan Burst = TimeSpan.FromMilliseconds(250);

    private readonly object gate = new();
    private readonly List<(int Member, int ClassId)> pending = [];
    private ITimer? timer;

    /// <summary>Whether it is on (<see cref="MenusFeature.NewArchetype"/>); on when unset. Read when a learn arrives
    /// and again when its burst is heard.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <inheritdoc/>
    public void Learned(int member, int classId)
    {
        if (!On())
        {
            return;
        }
        lock (gate)
        {
            pending.Add((member, classId));
            if (pending.Count == 1)
            {
                timer ??= time.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                timer.Change(Burst, Timeout.InfiniteTimeSpan);
            }
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "It runs on a timer thread, where an exception nobody catches ends the game.")]
    private void Flush()
    {
        List<(int Member, int ClassId)> burst;
        lock (gate)
        {
            burst = [.. pending];
            pending.Clear();
        }
        if (burst.Count == 0 || !On())
        {
            return;
        }
        try
        {
            cues.Play(Cue.NewArchetype);
            announcer.Announce(new Announcement(Line(burst), Interrupt: false));
        }
        catch (Exception)
        {
        }
    }

    private string Line(List<(int Member, int ClassId)> burst)
    {
        var classes = burst.Select(b => b.ClassId).Distinct().ToList();
        var members = burst.Select(b => b.Member).Distinct().ToList();
        var names = classes.Select(Name).OfType<string>().ToList();
        // Plural when more than one is named, or, with none named, more than one was gained.
        var line = (names.Count == 0 ? classes.Count : names.Count) == 1 ? "New archetype" : "New archetypes";
        if (members.Count == 1 && nameOf(members[0]) is { } who)
        {
            line += " for " + who;
        }
        return names.Count == 0 ? line : line + ": " + string.Join(", ", names);
    }

    private string? Name(int classId) =>
        serials.SerialAt(MessageSerials.ClassNames, classId - 1) is { } serial
            ? ClassNames.Text(serials, serial, cleaner)
            : null;
}
