using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>One hit of an action as the hit lines hand it on (#1449).</summary>
/// <param name="Hit">The hit.</param>
/// <param name="Order">The party slot, or the enemy's place in the hit lines' order (first hit, the enemy list, or
/// left to right on screen with <c>battleScreenOrder</c>, #1447).</param>
/// <param name="Number">The number as said: "34", "34 healed".</param>
/// <param name="Style">"critical" or "weak", or null.</param>
/// <param name="Outcome">"knocked out", "defeated" or "revived", or null.</param>
/// <param name="Line">The line the hit says on its own.</param>
/// <param name="Cues">The sounds that line plays first, or null.</param>
public sealed record ActionHit(
    BattleHit Hit, int Order, string Number, string? Style, string? Outcome, string Line, Action? Cues = null);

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
/// <para>A hit with no number comes as a note from <see cref="HitLines.ResultWord"/> (#1679): "missed", "nulled".</para>
/// </remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleActionLines)]
public sealed class ActionLines : ILayoutAnimationObserver
{
    /// <summary>The share of max HP under which a party member's HP is said (the maintainer, 2026-12-03).</summary>
    public const double LowHpShare = 0.25;

    /// <summary>The steps an enemy's bar is said in (#855: eighths).</summary>
    public const int BarSteps = 8;

    /// <summary>How long after an action's latest hit or note its line is said when nothing has ended it sooner (#1679).
    /// Sized from the logged hit spacing (docs/findings/battle-action-hit-spacing-logged.md): one action's hits came at
    /// most 269 ms apart, the next result at least 467 ms after an action's last hit. The margins are thin, so a hitch
    /// could split an action in two, <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public const int SettleMilliseconds = 400;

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
    /// (#636) are spaced by <paramref name="time"/>, the system clock when null.</summary>
    public ActionLines(IAnnouncer announcer, Func<BattleHit, string> label, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(label);
        this.announcer = announcer;
        this.label = label;
        this.time = time ?? TimeProvider.System;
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
        lock (gate)
        {
            hits.Add(hit);
            Settle();
        }
        return true;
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

    /// <summary>A new action started (its move or item banner): the one before it is said.</summary>
    public void Next() => Ended();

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

    /// <summary>The action under way ended: its line is said, if it has one, then any line held behind it.</summary>
    public void Ended() => End(null);

    // Ends the action; with <paramref name="armed"/>, only while that settle is still the latest, checked under the same
    // lock that takes the action, so a stale timer never says the next action's name early.
    private void End(long? armed)
    {
        string? line;
        IReadOnlyList<Action> cues;
        string? heals;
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
            (line, cues, heals) = Compose();
            damaged = lineHadDamage;
            hits.Clear();
            notes.Clear();
            name = null;
            startTarget = null;
            bannerSaid = false;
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
        if (line is not null)
        {
            // The placed hit sounds just before the line (#636), so the hits are heard.
            sounds.Play(cues);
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

    // Under the gate.
    private (string? Line, IReadOnlyList<Action> Cues, string? Heals) Compose()
    {
        // The move's name was said as the action started (Named, #1709), so nothing is left without a hit or a note.
        if (hits.Count == 0 && notes.Count == 0)
        {
            return (null, [], null);
        }
        var sentences = new List<string>();
        if (hits.Count == 1 && hits[0] is var only)
        {
            var onlyLine = only.Line;
            var damage = only.Hit.HpChange < 0 && SaysDamage();
            if (TargetSaidAlone())
            {
                // The start named the target: "533 damage, weak".
                onlyLine = string.Join(", ", new[] { only.Number + (damage ? " damage" : ""), only.Style, only.Outcome }
                    .OfType<string>());
            }
            else if (damage && onlyLine.LastIndexOf(only.Number, StringComparison.Ordinal) is >= 0 and var at)
            {
                onlyLine = onlyLine.Insert(at + only.Number.Length, " damage");
            }
            sentences.Add(onlyLine);
            sentences.AddRange(Exceptions(styled: false));
            // Today's line as it was when nothing follows it.
            return (string.Join(". ", sentences) + (sentences.Count > 1 ? "." : ""),
                only.Hit.HpChange < 0 && only.Cues is { } cue ? [cue] : [], null);
        }
        // A party member healed during an action that hit an enemy, such as by an accessory during Slam Shatter, is its
        // own line naming who (#1555), not a number among the enemies' damage: "Basilio healed 26".
        var enemyHit = hits.Any(hit => hit.Hit.Side == BattleSide.Enemy);
        // A revive (a gain equal to the HP left) keeps its number, as its exception says "revived".
        bool Healed(ActionHit hit) => enemyHit && hit.Hit.Side == BattleSide.Ally && hit.Hit.HpChange > 0
            && hit.Hit.HpLeft != hit.Hit.HpChange;
        var healed = hits.Where(Healed).ToList();
        var heals = healed.Count == 0 ? null : string.Join(". ", healed
            .GroupBy(hit => hit.Hit.Target)
            .OrderBy(group => group.First().Order)
            .Select(group => string.Create(CultureInfo.InvariantCulture,
                $"{label(group.First().Hit)} healed {group.Sum(hit => hit.Hit.HpChange)}")));
        var ordered = hits.Where(hit => !Healed(hit)).Select((hit, at) => (hit, at))
            .OrderBy(entry => entry.hit.Hit.Side == BattleSide.Ally ? 1 : 0)
            .ThenBy(entry => entry.hit.Order)
            .ThenBy(entry => entry.at)
            .Select(entry => entry.hit)
            .ToList();
        var numbers = string.Join(", ", ordered.Select(hit => hit.Number));
        if (ordered.All(hit => hit.Hit.HpChange < 0) && SaysDamage())
        {
            numbers += " damage";
        }
        // Several hits on one target keep its name, as its own lines did: "Second enemy 50, 60".
        if (ordered.Count > 0)
        {
            sentences.Add(ordered.Select(hit => hit.Hit.Target).Distinct().Count() == 1 && !TargetSaidAlone()
                ? $"{label(ordered[0].Hit)} {numbers}"
                : numbers);
        }
        sentences.AddRange(Exceptions(styled: true));
        // One placed hit sound per target damaged, in the numbers' order: left to right (#636). A heal is no hit.
        var cues = ordered.Where(hit => hit.Hit.HpChange < 0).GroupBy(hit => hit.Hit.Target)
            .Select(group => group.First().Cues).OfType<Action>().ToList();
        return (string.Join(". ", sentences) + ".", cues, heals);
    }

    // Under the gate: the start line named one target and the action came down on that one enemy alone, the name the
    // cursor gave it (EnemyName) the start's, so its result leaves the name out (#1709). An enemy of another or no known
    // name keeps it. A party member healed during it, its own line, doesn't count.
    private bool TargetSaidAlone() => startTarget is { } named && hits
        .Where(hit => hit.Hit.Side == BattleSide.Enemy || hit.Hit.HpChange <= 0)
        .Select(hit => hit.Hit)
        .Concat(notes.Select(note => note.Hit))
        .DistinctBy(hit => hit.Target)
        .ToList() is [{ Side: BattleSide.Enemy } only] && EnemyName(only) == named;

    // The exceptions, as the maintainer's example orders them ("Hulkenberg weak. Basilio Anxiety. Strohl 3 HP."): what
    // the hits were (critical, weak, knocked out, defeated), an enemy's bar, new conditions, then the party's low HP
    // last; each a sentence per target, in the numbers' order. A lone hit's own line already says what it was.
    private List<string> Exceptions(bool styled)
    {
        var said = new List<string>();
        if (styled)
        {
            said.AddRange(Grouped(hits.SelectMany(hit =>
                new[] { hit.Style, hit.Outcome }.OfType<string>().Select(part => (hit.Hit, hit.Order, part)))));
            var bars = Bars().ToList();
            // Every enemy the action hit left at one level is said once for the group (#1486): "All about 6 eighths
            // left", not the sentence three times.
            var targets = hits.Where(hit => hit.Hit.Side == BattleSide.Enemy).Select(hit => hit.Hit.Target).Distinct()
                .Count();
            said.AddRange(bars.Count > 1 && bars.Count == targets && bars.All(bar => bar.Steps == bars[0].Steps)
                ? new[] { $"All {BarSays(bars[0].Steps)}" }
                : bars.Count > 1
                    ? new[] { Summary(bars) }
                    // One bar by its place too, as the summary names them (#1555: one scheme, no names).
                    : bars.Select(bar => TargetSaidAlone()
                        ? Capital(BarSays(bar.Steps))
                        : $"{(Place ?? label)(bar.Last.Hit)} {BarSays(bar.Steps)}"));
        }
        said.AddRange(Sentences(notes.Select(note => (note.Hit,
            hits.FirstOrDefault(known => known.Hit.Target == note.Hit.Target)?.Order ?? int.MaxValue, note.Part))));
        said.AddRange(LowHp());
        return said;
    }

    // A part every enemy the action hit shares is said once for them all (#1555: "All weak", not "Spear weak. Sword
    // weak. Bow weak."), then the rest per target.
    private List<string> Grouped(IEnumerable<(BattleHit Hit, int Order, string Part)> parts)
    {
        var all = parts.ToList();
        var enemies = hits.Where(hit => hit.Hit.Side == BattleSide.Enemy).Select(hit => hit.Hit.Target).Distinct()
            .ToList();
        var shared = enemies.Count < 2 ? [] : all.Select(part => part.Part).Distinct()
            .Where(part => enemies.All(enemy => all.Any(each => each.Hit.Target == enemy && each.Part == part)))
            .ToList();
        var said = new List<string>();
        if (shared.Count > 0)
        {
            said.Add($"All {string.Join(", ", shared)}");
        }
        said.AddRange(Sentences(all.Where(part => part.Hit.Side != BattleSide.Enemy || !shared.Contains(part.Part))));
        return said;
    }

    // Several enemies' bars as one summary by position, in the numbers' order, with no names (#1555, the maintainer's
    // decision of 2026-12-04): "First 5, second 6, third 6 eighths." The position is the hit lines' numbering
    // (ActionHit.Order), left to right on screen with battleScreenOrder (#1447).
    private static string Summary(List<(ActionHit Last, int Steps)> bars)
    {
        var sorted = bars.OrderBy(bar => bar.Last.Order).ToList();
        var lastNumber = sorted.FindLastIndex(bar => bar.Steps < BarSteps);
        var parts = sorted.Select((bar, at) =>
        {
            var position = HitLines.OrdinalWord(bar.Last.Order + 1);
            position = at == 0 ? position : position.ToLowerInvariant();
            var level = bar.Steps >= BarSteps
                ? "nearly full"
                : string.Create(CultureInfo.InvariantCulture, $"{bar.Steps}");
            var unit = at != lastNumber ? "" : sorted.Count(each => each.Steps < BarSteps) == 1 && bar.Steps == 1
                ? " eighth"
                : " eighths";
            return $"{position} {level}{unit}";
        });
        return string.Join(", ", parts);
    }

    // One sentence per target, its parts joined, the targets in the numbers' order: "Strohl weak, knocked out".
    private List<string> Sentences(IEnumerable<(BattleHit Hit, int Order, string Part)> parts) => parts
        .GroupBy(part => part.Hit.Target)
        .Select(group => (group.First().Hit, group.First().Order, Parts: group.Select(part => part.Part).Distinct()))
        .OrderBy(target => target.Hit.Side == BattleSide.Ally ? 1 : 0)
        .ThenBy(target => target.Order)
        .Select(target => TargetSaidAlone()
            ? Capital(string.Join(", ", target.Parts))
            : $"{TargetOf(target.Hit)} {string.Join(", ", target.Parts)}")
        .ToList();

    // A sentence the start line's target was dropped from starts with a capital: "Missed."
    private static string Capital(string sentence) =>
        sentence.Length == 0 ? sentence : char.ToUpperInvariant(sentence[0]) + sentence[1..];

    // An exception's target: an enemy by the name the cursor gave it when one is known, else as the hit lines label it.
    private string TargetOf(BattleHit hit) =>
        hit.Side == BattleSide.Enemy && EnemyName(hit) is { Length: > 0 } name ? name : label(hit);

    // Each party member the action left under LowHpShare of max HP, alive, in party order: "Strohl 3 HP".
    private IEnumerable<string> LowHp() => hits
        .Where(hit => hit.Hit.Side == BattleSide.Ally)
        .GroupBy(hit => hit.Hit.Target)
        .Select(group => group.Last())
        .Where(hit => hit.Hit.HpLeft > 0 && hit.Hit.HpMax is > 0 and var max && hit.Hit.HpLeft < max * LowHpShare)
        .OrderBy(hit => hit.Order)
        .Select(hit => string.Create(CultureInfo.InvariantCulture, $"{label(hit.Hit)} {hit.Hit.HpLeft} HP"));

    // Each enemy whose bar the action moved across an eighth, still standing: from before its first hit to after its
    // last, as "about 3 eighths left", with its last hit.
    private IEnumerable<(ActionHit Last, int Steps)> Bars()
    {
        foreach (var group in hits.Where(hit => hit.Hit.Side == BattleSide.Enemy).GroupBy(hit => hit.Hit.Target))
        {
            var first = group.First().Hit;
            var last = group.Last();
            if (last.Hit.HpMax is not (> 0 and var max) || last.Hit.HpLeft <= 0)
            {
                continue;
            }
            var before = Steps(Math.Clamp(first.HpLeft - first.HpChange, 0, max), max);
            var after = Steps(last.Hit.HpLeft, max);
            if (before != after)
            {
                yield return (last, after);
            }
        }
    }

    /// <summary>The eighths a bar shows for <paramref name="hp"/> of <paramref name="max"/>, rounded up, so a unit
    /// still standing shows at least one.</summary>
    public static int Steps(int hp, int max) => hp <= 0 || max <= 0
        ? 0
        : (int)Math.Min(BarSteps, Math.Ceiling((double)hp * BarSteps / max));

    /// <summary>What a bar of <paramref name="steps"/> eighths says: "about 3 eighths left", "about 1 eighth left",
    /// "nearly full" at eight.</summary>
    public static string BarSays(int steps) => steps switch
    {
        >= BarSteps => "nearly full",
        1 => "about 1 eighth left",
        _ => string.Create(CultureInfo.InvariantCulture, $"about {steps} eighths left"),
    };
}
