using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says "Front row" or "Back row" when LB or RB toggles the focused member's row on the battle Order > Party
/// screen or its reserve list (#1669), interrupting, as the camp Party list does (#1101). The 2026-12-05 by-ear log
/// (game build 548ddc95…, Steam 18330018) showed the toggles only as pad presses (<c>0x0400</c>, <c>0x0800</c>) on a
/// reserve row, with no cursor or screen event, and the row's Formation bit (<see cref="PartyMember.BackRowBit"/>) set on
/// the next landing. So any new press, or new key down, while a member is focused has that member's row read on each
/// input read for <see cref="WatchMilliseconds"/>, and each change in that time is said; which button toggles is not
/// assumed, and a row that didn't change says nothing. How soon after the press the bit flips is
/// <c>[NEEDS VERIFICATION]</c> by ear; the camp list read it 100 ms later (#1101). Every read reaches the game unchanged.
/// Safe to call from any of the game's threads.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattlePartyScreen)]
public sealed class RowToggleLine : IInputControls
{
    /// <summary>How long after a press the row is watched: well past the camp list's 100 ms settle (#1101).</summary>
    public const long WatchMilliseconds = 500;

    /// <summary>How long a row said counts as recent for <see cref="SaidRecently"/>: past the formation watch's 200 ms
    /// reads (<see cref="FormationWatch.ReadEveryMilliseconds"/>).</summary>
    public const long RecentMilliseconds = 1000;

    private readonly IBattleParty party;
    private readonly IAnnouncer announcer;
    private readonly Func<long> millisecondsNow;
    private readonly Func<int?> focusedUnit;
    private readonly Lock gate = new();
    private readonly Dictionary<int, int> held = [];
    private HashSet<int> keysHeld = [];
    private int? unit;
    private bool? row;
    private long? watchUntil;
    private bool baselined;
    private (int Unit, long At)? said;

    /// <summary>Lines said through <paramref name="announcer"/>; <paramref name="focusedUnit"/> is the unit of the
    /// member the Party screen or reserve list has focused, null when neither has one.</summary>
    public RowToggleLine(IBattleParty party, IAnnouncer announcer, Func<long> millisecondsNow, Func<int?> focusedUnit)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        ArgumentNullException.ThrowIfNull(focusedUnit);
        this.party = party;
        this.announcer = announcer;
        this.millisecondsNow = millisecondsNow;
        this.focusedUnit = focusedUnit;
    }

    public int Pad(int pad, int buttons, bool made)
    {
        if (made)
        {
            bool pressed;
            lock (gate)
            {
                pressed = (buttons & ~held.GetValueOrDefault(pad)) != 0;
                held[pad] = buttons;
            }
            Read(pressed);
        }
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        bool pressed;
        lock (gate)
        {
            pressed = false;
            foreach (var key in keys)
            {
                pressed |= !keysHeld.Contains(key);
            }
            // Copied only when the keys held changed, so an idle read allocates nothing.
            if (pressed || keys.Count != keysHeld.Count)
            {
                keysHeld = [.. keys];
            }
        }
        Read(pressed);
        return keys;
    }

    /// <summary>Whether this line said <paramref name="unit"/>'s row in the last <see cref="RecentMilliseconds"/>, so
    /// the formation watch doesn't say "row changed" over it (#1669).</summary>
    public bool SaidRecently(int unit)
    {
        var now = millisecondsNow();
        lock (gate)
        {
            return said is { } last && last.Unit == unit && now - last.At <= RecentMilliseconds;
        }
    }

    private void Read(bool pressed)
    {
        var focused = focusedUnit();
        var now = millisecondsNow();
        int? due;
        lock (gate)
        {
            if (focused != unit)
            {
                // A new focus: its row was said with it, so it is what a toggle is told against, read once now.
                unit = focused;
                row = null;
                watchUntil = null;
                baselined = false;
            }
            if (focused is null)
            {
                return;
            }
            if (pressed)
            {
                watchUntil = now + WatchMilliseconds;
            }
            if (watchUntil is { } until && now > until)
            {
                watchUntil = null;
            }
            due = !baselined || watchUntil is not null ? focused : null;
            baselined = true;
        }
        if (due is not { } member || party.Member(member)?.RowBit is not { } bit)
        {
            return;
        }
        bool changed;
        lock (gate)
        {
            if (unit != member)
            {
                return;
            }
            changed = row is { } was && was != bit;
            row = bit;
            if (changed)
            {
                said = (member, now);
            }
        }
        if (changed && PartyMember.RowSays(bit) is { } says)
        {
            announcer.Announce(new Announcement(char.ToUpperInvariant(says[0]) + says[1..], Interrupt: true));
        }
    }
}
