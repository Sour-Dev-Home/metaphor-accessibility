using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Battle;

/// <summary>Ending the action: its line, cues and held lines said, and the text composed from its hits (the fields and
/// the gate are in ActionLines.cs).</summary>
public sealed partial class ActionLines
{
    /// <summary>The action under way ended: its line is said, if it has one, then any line held behind it.</summary>
    public void Ended() => End(null);

    // Ends the action; with <paramref name="armed"/>, only while that settle is still the latest, checked under the same
    // lock that takes the action, so a stale timer never says the next action's name early.
    private void End(long? armed)
    {
        string? line;
        IReadOnlyList<Action> cues;
        string? heals;
        HitResult? result;
        long action;
        Announcement[] after;
        bool damaged;
        lock (gate)
        {
            if (armed is { } at && at != settleSerial)
            {
                return;
            }
            lineHadDamage = false;
            (line, cues, heals, result) = Compose();
            damaged = lineHadDamage;
            hits.Clear();
            notes.Clear();
            name = null;
            startTarget = null;
            bannerSaid = false;
            bannered = false;
            awaitingHits = false;
            after = held.ToArray();
            held.Clear();
            // Ended now, so a settle still waiting has nothing left to say.
            settle?.Dispose();
            settle = null;
            settleSerial++;
            // Read under the gate, so two lines ended at once never share a source.
            action = ++serial;
        }
        var resultCue = ResultCue;
        if (line is not null || result is not null)
        {
            // The placed hit sounds just before the line (#636), so the hits are heard, then the result's (#2284).
            sounds.Play(cues, result is { } heard && resultCue is not null ? () => resultCue(heard) : null);
        }
        if (line is not null)
        {
            announcer.Announce(new Announcement(line, Interrupt: false)
            {
                Kind = SpeechKind.BattleEvent,
                // Its own set's source, so no later action's line replaces it while it waits (#1449).
                Set = new SpeechSet(string.Create(CultureInfo.InvariantCulture, $"action {action}")),
                Lasting = true,
            });
        }
        if (heals is not null)
        {
            // Its own set too, so it neither replaces the action's line nor is replaced by it.
            announcer.Announce(new Announcement(heals, Interrupt: false)
            {
                Kind = SpeechKind.BattleEvent,
                Set = new SpeechSet(string.Create(CultureInfo.InvariantCulture, $"action {action} heals")),
                Lasting = true,
            });
        }
        if (damaged && line is not null)
        {
            // Queued after the line, once ever by the tip store (#1577).
            Tip?.Invoke();
        }
        foreach (var waited in after)
        {
            announcer.Announce(waited);
        }
    }

    /// <summary>The turn panel's end animation (a win, an escape or a loss) ends the last action.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == BattleEndLine.Layout && played.Animation is BattleEndLine.VictoryAnimation
            or BattleEndLine.EscapedAnimation or BattleEndLine.DefeatedAnimation)
        {
            Ended();
        }
    }

    // Under the gate: this line has damage, so the tip follows it; true for the first <see cref="DamageWords"/> of them.
    private bool SaysDamage()
    {
        lineHadDamage = true;
        return damageSaid++ < DamageWords;
    }

    // Under the gate: the line's text, from this action's hits and notes (ActionLineText).
    private (string? Line, IReadOnlyList<Action> Cues, string? Heals, HitResult? Result) Compose() =>
        new ActionLineText(
                hits, notes, new ActionLineNames(label, Place, EnemyName), startTarget, SaysDamage, ResultLevel(),
                ResultHeard)
            .ComposeWithResult();
}
