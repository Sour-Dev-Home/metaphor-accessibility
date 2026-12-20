using System.Globalization;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Battle;

/// <summary>The action's start and the turn signals around it: its name and aim, the next action, a turn starting, a
/// line held behind it and the battle's end (the fields and the gate are in ActionLines.cs).</summary>
public sealed partial class ActionLines
{
    /// <summary>The action started: its move name, from its banner (<see cref="MoveNames"/>), is said now with the
    /// target the player aimed it at (<see cref="Aimed"/>), "Move on Spear Foe", and the action's line after its hits
    /// says only the result (#1709, the maintainer's decision of 2026-12-05). In run 3 of 2026-12-05 (game build
    /// 548ddc95…, Steam 18330018; the Debug message log's <c>BattleMessageShow kind=0</c> records at 141621 and 317735 ms
    /// and the hits' <c>BattleHitResult</c> at 143169 and 319271, replayed in ActionLineStartTests) the banner came about
    /// 65 ms after the confirm press and 1.55 s before the hit, which was silent till then. An enemy's action has no
    /// target aimed, so its start says the move alone and its line keeps the target. Queued and lasting, in its own set,
    /// so neither the hit sounds nor the result line cut it. The same move named again before any hit is the same
    /// action's banner and says nothing more; an action still open with hits ends first. False when off.
    /// </summary>
    public bool Named(string move)
    {
        if (!On())
        {
            return false;
        }
        bool open;
        lock (gate)
        {
            if (name == move && hits.Count == 0 && notes.Count == 0)
            {
                return true;
            }
            open = hits.Count > 0 || notes.Count > 0;
        }
        if (open)
        {
            // The banner came before the last action settled: its result first, with its own target.
            Ended();
        }
        string line;
        long action;
        lock (gate)
        {
            name = move;
            startTarget = aimed is [var one] ? one : null;
            line = aimed is { Count: > 0 } targets ? $"{move} on {Listed(targets)}" : move;
            aimed = null;
            action = ++serial;
        }
        announcer.Announce(new Announcement(line, Interrupt: false)
        {
            Kind = SpeechKind.BattleEvent,
            Set = new SpeechSet(string.Create(CultureInfo.InvariantCulture, $"action {action} start")),
            Lasting = true,
        });
        return true;
    }

    /// <summary>The target line said <paramref name="target"/> (<see cref="TargetNames.Aimed"/>): the plain name, or
    /// "all enemies"; <paramref name="first"/> starts the targets afresh, else it joins a burst's. The next move banner
    /// says it (<see cref="Named"/>). Which target is the confirmed one is the last said before the banner; one aimed
    /// then left for a move with no target screen, such as a buff, would be said with it, <c>[NEEDS VERIFICATION]</c> by
    /// ear.</summary>
    public void Aimed(string target, bool first)
    {
        ArgumentNullException.ThrowIfNull(target);
        lock (gate)
        {
            if (first || aimed is null)
            {
                // Not [target]: that lowers to CollectionsMarshal, which the raw-memory rule refuses.
                aimed = new List<string> { target };
            }
            else if (!aimed.Contains(target))
            {
                aimed.Add(target);
            }
        }
    }

    /// <summary>A party member's command panel showed (<see cref="MemberTurnLine.PanelShown"/>): a target aimed before
    /// it isn't this member's, and the action under way ends.</summary>
    public void MemberTurn()
    {
        lock (gate)
        {
            aimed = null;
        }
        Ended();
    }

    // "A", "A and B", "A, B and C".
    private static string Listed(List<string> targets) => targets.Count == 1
        ? targets[0]
        : $"{string.Join(", ", targets.Take(targets.Count - 1))} and {targets[^1]}";

    /// <summary>A new action started (its move or item banner): the one before it is said. A basic attack's banner
    /// (<paramref name="basicAttack"/>, <see cref="BattleBanners.BasicAttackSkill"/>) names no move, so its first hit is
    /// still named as one with no banner is (#2146).</summary>
    public void Next(bool basicAttack = false)
    {
        Ended();
        if (basicAttack)
        {
            return;
        }
        lock (gate)
        {
            bannered = true;
            commandPending = false;
        }
    }

    /// <summary>A turn started (<see cref="TurnLine.TurnStarting"/>): the action under way ends, unless its banner has
    /// shown and none of its hits has landed yet. The 2026-12-04 Opening Volley (#1486, game build 548ddc95…, Steam
    /// 18330018, docs/findings/battle-command-panel-returns-after-an-action-logged.md) showed its banner at 1720885 ms,
    /// the player's turn icons at 1721442 and its three hits from 1722555: ended at the icons, its name was said alone
    /// and its numbers without it. Such an action stays open, and the turn's line waits behind it
    /// (<see cref="HoldBehind"/>). Only at the battle's first turn (<paramref name="battlesFirst"/>): in every Debug
    /// message log with battles (2026-11-24 to 2026-12-04, same build) a move banner followed by a player turn start
    /// with no hit between was banner id 225, the Opening Volley, at the battle's first turn (2026-11-29 3978796 ms,
    /// 2026-11-30b 3885854, 2026-12-04 1720885; docs/findings/battle-hitless-banner-before-turn-start-logged.md). A
    /// later hitless action, such as a buff, ends at once, so "Your turn"
    /// isn't held ~2 s for the command panel.</summary>
    public void TurnStarted(bool battlesFirst)
    {
        lock (gate)
        {
            // A target aimed in an earlier turn is no action's of this one (#1709).
            aimed = null;
            commandPending = false;
            if (battlesFirst && name is not null && hits.Count == 0 && notes.Count == 0 && !bannerSaid)
            {
                awaitingHits = true;
                return;
            }
        }
        Ended();
    }

    /// <summary>Takes <paramref name="line"/>, a turn's line, to say right after the action kept open across its turn
    /// start (<see cref="TurnStarted"/>), so "Your turn" still follows the action before it; false when no action is
    /// kept open or when off, for the caller to say it now.</summary>
    public bool HoldBehind(Announcement line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (!On())
        {
            return false;
        }
        lock (gate)
        {
            if (!awaitingHits)
            {
                return false;
            }
            held.Add(line);
            return true;
        }
    }

    /// <summary>The battle is over: the action under way ends, and a command run in it is no next battle's (#2131).
    /// </summary>
    public void BattleOver()
    {
        Ended();
        lock (gate)
        {
            commandPending = false;
        }
    }
}
