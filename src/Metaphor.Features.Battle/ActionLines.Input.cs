using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>What feeds <see cref="ActionLines"/>: hits, notes, commands and banners taken into the action under way
/// (the fields and the gate are in ActionLines.cs).</summary>
public sealed partial class ActionLines
{
    /// <summary>Takes a hit into the action under way; false when off, for its own line.</summary>
    public bool Add(ActionHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        if (!On())
        {
            return false;
        }
        if (Unbannered(hit) is { } attack)
        {
            Named(attack);
        }
        lock (gate)
        {
            hits.Add(hit);
            lastHitAt = time.GetUtcNow().ToUnixTimeMilliseconds();
            Settle();
        }
        return true;
    }

    /// <summary>A command panel closed as a member's chosen command ran (<see cref="MemberTurnLine.CommandRan"/>): the
    /// next action is that member's, whose turn line was said.</summary>
    public void CommandRan()
    {
        lock (gate)
        {
            commandPending = true;
        }
    }

    // #2131: a basic attack shows no move banner, or one of skill 0 that names nothing (#2146; the 2026-12-17 boss fight,
    // game build 548ddc95…: none before the command-panel member's attack at 761590 ms nor the guest's at 625547, 707011,
    // 724602 and 739068, each excerpted on #2131), so its first hit on an enemy names it: "Attack" after a command the panel ran, or the guest's, at least
    // GuestAfterMilliseconds after the last hit (logged 1.8 s or more), so a late hit of the action before isn't one.
    // Anything else, such as a counter or a hit after the turn started, stays unnamed.
    private string? Unbannered(ActionHit hit)
    {
        if (hit.Hit is not { Side: BattleSide.Enemy, HpChange: < 0 })
        {
            return null;
        }
        // Read before the gate: it takes the member turn line's own lock.
        var who = Unpanelled();
        lock (gate)
        {
            // A hit within the settle of the last one is that action's, such as a popup after a winning hit ended it.
            if (name is not null || bannered || hits.Count > 0 || notes.Count > 0 ||
                time.GetUtcNow().ToUnixTimeMilliseconds() - lastHitAt <= SettleMilliseconds)
            {
                return null;
            }
            var panelled = commandPending;
            commandPending = false;
            return panelled ? "Attack"
                : who is not null && time.GetUtcNow().ToUnixTimeMilliseconds() - lastHitAt >= GuestAfterMilliseconds
                    ? $"{who}: Attack"
                    : null;
        }
    }

    /// <summary>Takes a part about a hit's target, such as a new condition ("Anxiety"), into the action's exceptions,
    /// after the target's label; false when off.</summary>
    public bool Note(BattleHit hit, string part)
    {
        ArgumentNullException.ThrowIfNull(hit);
        if (!On())
        {
            return false;
        }
        lock (gate)
        {
            notes.Add((hit, part));
            Settle();
        }
        return true;
    }

    // Under the gate: the line is said SettleMilliseconds after this hit or note unless another comes first (#1679).
    private void Settle()
    {
        settle?.Dispose();
        var armed = ++settleSerial;
        settle = time.CreateTimer(
            _ => Settled(armed), null, TimeSpan.FromMilliseconds(SettleMilliseconds), Timeout.InfiniteTimeSpan);
    }

    // The settle timer fired: the action ends unless a later hit re-armed it or something else ended it first.
    private void Settled(long armed) => End(armed);

    /// <summary>A situation banner was said during the action, such as "…is powering up!" after "Charge" (#1449): the
    /// game's own line said what it did, so a turn starting ends the action rather than holding it open for hits
    /// (<see cref="TurnStarted"/>); its name was said as it started (#1709). Nothing when
    /// <paramref name="heard"/> is false: the banners' own setting is off, so the line wasn't said.</summary>
    public void BannerSaid(bool heard = true)
    {
        lock (gate)
        {
            bannerSaid |= heard;
        }
    }
}
