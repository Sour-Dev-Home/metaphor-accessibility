using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says each battle action as one line once its hits are in (#1449, #855; the maintainer's decisions of
/// 2026-12-03), in place of a line per hit, which speech couldn't keep up with: four hits landed within 0.4 s and only
/// the first was heard. The move's name is said as the action starts (<see cref="Named"/>, #1709), then the numbers in
/// party or enemy order and the exceptions by name: "98, 170, 148, 125. Hulkenberg weak. Basilio Anxiety." A target the
/// start line named is left out of a result on it alone. A party member left under <see cref="LowHpShare"/> of max HP
/// gets their HP last ("Strohl 3 HP."); an enemy whose bar crosses an eighth gets its rough level ("about 3 eighths
/// left"), never its HP. A single hit on one target keeps the line it says on its own. Each line is its own
/// <see cref="SpeechSet"/> and lasting, so no later line replaces it or lets it go stale. Safe to call from several
/// threads.</summary>
/// <remarks>
/// <para>An action ends <see cref="SettleMilliseconds"/> after its latest hit or note (#1679), or sooner at the next
/// signal the battle code already hears: the next move or item banner
/// (<see cref="Next"/>, #1437), a turn starting (<see cref="TurnLine"/>, but see <see cref="TurnStarted"/>), a party
/// member's command panel coming back after the action (<see cref="MemberTurnLine.PanelReturned"/>, #1486: 0.7 to 1.9 s
/// after the action's last hit and before the player's menu,
/// docs/findings/battle-command-panel-returns-after-an-action-logged.md) or showing (<see cref="MemberTurnLine"/>), the turn panel's end animation (<see cref="BattleEndLine"/>, up to 3 s after the
/// last enemy's defeating hit, docs/findings/battle-turn-side-start-and-end-layouts-logged.md) or the battle ending
/// (<see cref="HitLines.BattleOver"/>). In the 2026-12-03 ambush (#1449, game build 548ddc95…, Steam 18330018) each
/// action's hits landed within 0.4 s (Myriad Shots, 1608561 to 1608958 ms), and the next action's hits came seconds
/// later (Raging Edge, 1615483); "Your turn" came about 0.1 s after the last hit line was started (1619901). An action
/// with no banner joins the one before it while that one hasn't settled, as hit sets did (#1437); after the settle it
/// is its own line, with no name.</para>
/// <para>A hit with no number comes as a note from <see cref="HitWords.ResultWord"/> (#1679): "missed", "nulled".</para>
/// </remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleActionLines)]
public sealed class ActionLines : ILayoutAnimationObserver
{
    /// <summary>The share of max HP under which a party member's HP is said (the maintainer, 2026-12-03).</summary>
    public const double LowHpShare = 0.25;

    /// <summary>How long after an action's latest hit or note its line is said when nothing has ended it sooner (#1679).
    /// Sized from the logged hit spacing (docs/findings/battle-action-hit-spacing-logged.md): one action's hits came at
    /// most 269 ms apart, the next result at least 467 ms after an action's last hit. The margins are thin, so a hitch
    /// could split an action in two, <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public const int SettleMilliseconds = 400;

    /// <summary>How long after the last hit a hit with no banner and no command may be the guest's attack (#2131).
    /// </summary>
    public const int GuestAfterMilliseconds = 1000;

    private readonly IAnnouncer announcer;
    private readonly Func<BattleHit, string> label;
    private readonly ActionLineCues sounds;
    private readonly TimeProvider time;
    private ITimer? settle;
    private long settleSerial;
    private readonly Lock gate = new();
    private readonly List<ActionHit> hits = [];
    private readonly List<(BattleHit Hit, string Part)> notes = [];
    private readonly List<Announcement> held = [];
    private string? name;
    private List<string>? aimed;
    private string? startTarget;
    private bool bannerSaid;
    private bool bannered;
    private bool commandPending;
    private long lastHitAt = long.MinValue / 2;
    private bool awaitingHits;
    private long serial;
    private int damageSaid;
    private bool lineHadDamage;

    /// <summary>The first lines that say "damage" in play (#1577); a few, so #1555's short lines stay short.</summary>
    public const int DamageWordLimit = 3;

    /// <summary>How many action lines of a session say "damage" after their number before the short form (#1577: the
    /// bare "Opening Volley: Enemy, 25" left the maintainer unsure what 25 was); <see cref="DamageWordLimit"/> in play.
    /// None when 0, the default.</summary>
    public int DamageWords { get; set; }

    /// <summary>The tip's id in the list of tips heard.</summary>
    public const string TipId = "battle-action-line";

    /// <summary>What the tip after the first damage line says (#1577), once ever through the tip store.</summary>
    public const string TipText =
        "The skill and target are said as a move starts, the damage after its hits. Eighths are the enemy's health left.";

    /// <summary>Told after a line with damage is said, so the one-time tip can follow it (#1577); the tip store says it
    /// once. None when null.</summary>
    public Action? Tip { get; set; }

    /// <summary>Action lines said through <paramref name="announcer"/>, each target named by <paramref name="label"/>
    /// (the hit lines' <see cref="HitLines.Label"/>) as the line is made, so an enemy numbered by a later hit of the
    /// same action is named by that number. The label must not call back into this. The hit sounds before a line
    /// (#636) are spaced by <paramref name="time"/>, the mod's clock (#1872).</summary>
    public ActionLines(IAnnouncer announcer, Func<BattleHit, string> label, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(time);
        this.announcer = announcer;
        this.label = label;
        this.time = time;
        sounds = new ActionLineCues(this.time);
    }

    /// <summary>Whether actions are said as one line (<see cref="BattleFeature.BattleActionLines"/>); off when unset.
    /// Off, every call here takes nothing, so the hits, names and conditions speak as before.</summary>
    public Func<bool> On { get; init; } = () => false;

    /// <summary>An enemy's name for the exceptions, such as the target cursor's (<see cref="EnemyNames"/>): "Spear weak"
    /// (#855's decision of 2026-12-03). Null keeps the hit lines' label ("Third enemy"). None when unset. The numbers'
    /// order stays <see cref="ActionHit.Order"/>, left to right with the screen order on (#1447).</summary>
    public Func<BattleHit, string?> EnemyName { get; set; } = _ => null;

    /// <summary>A target by its place, never its name, for a bar (#1555: by position, no names), such as
    /// <see cref="HitLines.Place"/>; the label given to the constructor when unset.</summary>
    public Func<BattleHit, string>? Place { get; set; }

    /// <summary>The one party member who could be acting with no command panel this turn, such as a guest, by name; null
    /// when none or more than one (<see cref="MemberTurnLine.Unpanelled"/>). None when unset.</summary>
    public Func<string?> Unpanelled { get; set; } = () => null;

    /// <summary>How the line gives its hits' results (#2284, <see cref="BattleChoices.HitResult"/>): words, as when
    /// unset; sounds, the most notable result as <see cref="ResultCue"/> after the hit sounds and its words left out
    /// where the sound says them all; or both.</summary>
    public Func<HitResultLevel> ResultLevel { get; set; } = () => HitResultLevel.Words;

    /// <summary>Plays an action's hit result sound (#2284, <see cref="HitResultCue"/>); none when null.</summary>
    public Action<HitResult>? ResultCue { get; set; }

    /// <summary>Whether a result's sound would be heard now (its cue on and above 0); a result whose sound wouldn't
    /// keeps its words in sounds. Every one is heard when unset.</summary>
    public Func<HitResult, bool> ResultHeard { get; set; } = _ => true;

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [BattleEndLine.Layout];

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
