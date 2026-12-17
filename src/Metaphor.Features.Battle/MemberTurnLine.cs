using System.Globalization;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Each member's turn line (#252): as the battle command panel shows for a party member, "Rowan's turn, 550
/// max HP", with any condition after ("320 of 480 HP, condition 17"), queued behind the turn line and the hit lines. The
/// HP is worded by <see cref="HpWording"/> (#1287); its max is known only once a hit has shown it, as for the HP key, so
/// until then it says "550 HP" (no unit-record word holds max HP, docs/findings/party-unit-level-and-max-hp-logged.md).
/// A condition <see cref="Name"/> names is said by name, any other by its bit number, as <see cref="NewConditions"/> says
/// a new one; the knock-out and stun bits (<see cref="NewConditions.SaidElsewhere"/>) are left out. The panel showing
/// again for the same member with the turn icons unchanged since, as backing out of a command's screen may do, says
/// nothing again; any icon change in between (polled on each input read) lets the same member be said again. Safe to
/// call from any of the game's threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the panel's <c>+0x128</c> is the member whose turn it is and
/// <c>+0x50</c> is its state, leads from docs/findings/battle-command-panel-static.md; <c>+0x128</c> is a unit record
/// (the one <see cref="IBattleParty.Find"/> matches, docs/findings/battle-command-panel-member-record-static.md). The
/// state goes to <see cref="OpenState"/> as the member's turn starts and stays there until the player's first press
/// (docs/findings/battle-command-panel-returns-after-an-action-logged.md; on 2026-12-17 for 58 s, #2157), with the
/// member already in place in all 58 entries logged that day, so the line is made as the state enters
/// <see cref="OpenState"/> with a member, or as it leaves it if none was read until then. Whether this line comes after
/// the turn line's "Your turn" rather than being cut off by it is <c>[NEEDS VERIFICATION]</c> by ear. Unit <c>n</c>
/// goes by character
/// <c>n</c>'s name (docs/findings/menu-values-party-unit-static.md). A party member's condition word read <c>0x0</c>
/// before an enemy skill set a bit (docs/findings/battle-condition-bits-on-hits-logged.md); a bit's name is
/// <c>[NEEDS VERIFICATION]</c> (see <see cref="NewConditions"/>).</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleMemberTurn)]
public sealed class MemberTurnLine : IBattleCommandPanelObserver, IInputControls
{
    /// <summary>The panel's state as it opens for a member, held until the player's first press.</summary>
    public const int OpenState = 1;

    /// <summary>The panel's state while an action plays: on 2026-12-04 it went to 0 as each chosen command ran and from
    /// 0 to 27 0.7 to 1.9 s after that action's last hit, before its open state
    /// (docs/findings/battle-command-panel-returns-after-an-action-logged.md).</summary>
    public const int ClosedState = 0;

    /// <summary>The least time between two polls of the icons.</summary>
    public const long ReadEveryMilliseconds = 100;

    private readonly IBattleParty party;
    private readonly IBattleUnits units;
    private readonly IBattleTurnIcons icons;
    private readonly Func<int, string?> nameOf;
    private readonly IAnnouncer announcer;
    private readonly Lock gate = new();
    private readonly TimeProvider time;
    private int lastState;
    // The panel entered the open state and its member hasn't been said or skipped yet.
    private bool opening;
    private int actingUnit = -1;
    private long iconsRead = long.MinValue / 2;
    // The member and turn icons last said, and whether the icons have changed since, so a reopening for the same
    // member with no action spent stays quiet.
    private long saidMember;
    private TurnIcons? saidIcons;
    private bool changed;
    // The units whose panel showed this player turn (#2131), so the one left can be named.
    private readonly HashSet<int> panelled = [];

    /// <summary>Members read through <paramref name="party"/> and <paramref name="units"/>, named by
    /// <paramref name="nameOf"/> (a unit's character name, or null), said through <paramref name="announcer"/>; the
    /// icons polled on each input read, timed by <paramref name="time"/>.</summary>
    public MemberTurnLine(IBattleParty party, IBattleUnits units, IBattleTurnIcons icons, Func<int, string?> nameOf,
        IAnnouncer announcer, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(icons);
        ArgumentNullException.ThrowIfNull(nameOf);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        this.party = party;
        this.units = units;
        this.icons = icons;
        this.nameOf = nameOf;
        this.announcer = announcer;
        this.time = time;
    }

    /// <summary>The game's name for a condition mask with a single bit ("Poison"), or null to say its bit number (#164,
    /// <see cref="ConditionNames"/>).</summary>
    public Func<int, string?> Name { get; init; } = _ => null;

    /// <summary>The max HP of the member whose command panel showed last (#924), as the hits have shown it; null before
    /// a panel shows or while no hit has shown it. Read at call time, so a later hit's max counts.</summary>
    public int? ActingMaxHp() => Volatile.Read(ref actingUnit) is var unit and >= 0 ? party.Member(unit)?.HpMax : null;

    /// <summary>Told each change of the panel's state and member, for dev mode's log; null logs nothing.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>Told each time a member's command panel shows, said or not (#1449: it ends the action before it). None
    /// when null.</summary>
    public Action? PanelShown { get; init; }

    public int Pad(int pad, int buttons, bool made)
    {
        Poll();
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Poll();
        return keys;
    }

    // The icons, read at most every ReadEveryMilliseconds: any change since the last line, a spend, an enemy turn or a
    // new battle, lets the same member be said again.
    private void Poll()
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        lock (gate)
        {
            if (now - iconsRead < ReadEveryMilliseconds)
            {
                return;
            }
            iconsRead = now;
            var read = icons.Read();
            changed |= read != saidIcons;
            // Out of battle the icons read null, so a battle won on the player's turn keeps none for the next.
            if (read is null or { Side: not TurnIcons.PlayerSide })
            {
                panelled.Clear();
            }
        }
    }

    /// <summary>Told each time the command panel comes back after an action, from <see cref="ClosedState"/> to any
    /// other with a member (#1486: it ends the action before it, whose line is then said before the player's menu).
    /// None when null.</summary>
    public Action? PanelReturned { get; init; }

    /// <summary>Told each time the panel closes, to <see cref="ClosedState"/> with a member, as the chosen command runs
    /// (#2131: the next action is that member's). None when null.</summary>
    public Action? CommandRan { get; init; }

    /// <summary>The name of the one standing party member whose panel hasn't shown this player turn, once another's
    /// has, such as a guest who acts with no panel (#2131); null when none or more than one is left, or no panel has
    /// shown. That a guest never gets a panel is from one fight's log (2026-12-17, excerpted on #2131), so
    /// <c>[NEEDS VERIFICATION]</c> for other guests.</summary>
    public string? Unpanelled()
    {
        lock (gate)
        {
            if (panelled.Count == 0)
            {
                return null;
            }
            var left = party.Members().Where(member => member.Hp > 0 && !panelled.Contains(member.Unit)).ToList();
            return left is [var one] ? nameOf(one.Unit) : null;
        }
    }

    public void Frame(int state, long member)
    {
        string said;
        bool shown;
        bool returned;
        bool ran;
        lock (gate)
        {
            returned = lastState == ClosedState && state != ClosedState && member != 0;
            ran = lastState != ClosedState && state == ClosedState && member != 0;
            // The member's turn starts as the panel enters the open state (#2157: leaving it waited for a press); a
            // member read only as it leaves is said then.
            opening |= state == OpenState && lastState != OpenState;
            shown = opening && member != 0 && (state == OpenState || lastState == OpenState);
            opening &= !shown && state == OpenState;
            if (state != lastState)
            {
                Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"panel state={state} was={lastState} member=0x{member:x}"));
            }
            lastState = state;
        }
        if (returned)
        {
            PanelReturned?.Invoke();
        }
        if (ran)
        {
            CommandRan?.Invoke();
        }
        if (!shown)
        {
            return;
        }
        // A member's command panel showing ends the action before it (#1449), whose line goes first.
        PanelShown?.Invoke();
        lock (gate)
        {
            var now = icons.Read();
            // Whose turn it is, kept for the Synthesis list's HP cost (#924), said again or not.
            if (party.Find(member) is { } acting)
            {
                Volatile.Write(ref actingUnit, acting.Unit);
                panelled.Add(acting.Unit);
            }
            if (member == saidMember && !changed && now == saidIcons)
            {
                return;
            }
            if (party.Find(member) is not { } at || party.Member(at.Unit) is not { } read)
            {
                Log?.Invoke(string.Create(CultureInfo.InvariantCulture, $"panel member=0x{member:x} not in the party"));
                return;
            }
            saidMember = member;
            saidIcons = now;
            changed = false;
            said = Says(read, units.Conditions(member) ?? 0);
        }
        // A battle event (#1459's reviewer: with no kind the policy passed it on ahead of the action lines). Each showing
        // a set of the one source, so a later member's line takes the place of one still waiting.
        announcer.Announce(new Announcement(said, Interrupt: false)
        {
            Kind = SpeechKind.BattleEvent,
            Set = new SpeechSet("member turn"),
        });
    }

    private string Says(PartyMember member, int conditions)
    {
        var name = nameOf(member.Unit) is { Length: > 0 } known ? known : HitWords.Ordinal(member.Slot + 1, "ally");
        var parts = new List<string> { $"{name}'s turn", $"{HpWording.Of(member.Hp, member.HpMax)} HP" };
        for (var bits = (uint)(conditions & ~NewConditions.SaidElsewhere); bits != 0; bits &= bits - 1)
        {
            var bit = BitOperations.TrailingZeroCount(bits);
            parts.Add(Name(1 << bit) ?? string.Create(CultureInfo.InvariantCulture, $"condition {bit}"));
        }
        return string.Join(", ", parts);
    }
}
