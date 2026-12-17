using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The turn line (#252): "Your turn, 4 actions" as the player's turn starts, with ", 1 half action" for half
/// icons, and "Enemy turn" as the enemy's does, cutting off any hit lines still queued: queued, it came behind 17 of them
/// by ear on 2026-11-23 (build 4d936b2 Debug, Steam 18330018). A battle's first turn line queues instead, so it
/// doesn't cut off the battle-start lines (#772, by ear 2026-11-29, main cd3a2886 Debug, build 548ddc95…). A turn starts when the side changes or the full icons
/// rise, as a new turn refills them. Any other change in the player's icons is said, queued, as the new count ("2
/// actions, 3 half actions", #695, #936) once it has held for <see cref="SettleMilliseconds"/>. The idea of speaking turn-economy changes comes
/// from Arcana, the Persona 3 Reload accessibility mod (ChipsAhoiMcCoy/arcana, Zlib, <c>main</c> at
/// <c>ed3b005f86b1cde27e30ab299ae91af3d974c988</c>, <c>src/screens/battle.cpp</c>); no code was copied (CREDITS.md). Takes each input read only as a clock: it asks <see cref="IBattleScene"/> at
/// most once every <see cref="AskSceneEveryMilliseconds"/>, and while that says battle reads the icons at most once
/// every <see cref="ReadEveryMilliseconds"/>. Every read reaches the game unchanged. Safe to call from any of the
/// game's threads.</summary>
/// <remarks>The side and icon meanings are from four Debug session logs on build 548ddc95… (Steam build 18330018,
/// docs/findings/battle-turn-side-start-and-end-layouts-logged.md). Not yet heard: whether a battle's first turn is
/// missed when the last battle ended on the same side with the same icons, and whether a mid-turn gain ever adds a full
/// icon, are <c>[NEEDS VERIFICATION]</c> by ear. Each member's own turn ("name's turn, HP") is
/// <see cref="MemberTurnLine"/>'s.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleTurnLine, BattleFeature.BattleTurnGains)]
public sealed class TurnLine : IInputControls
{
    /// <summary>The least time between two questions to the scene.</summary>
    public const long AskSceneEveryMilliseconds = 1000;

    /// <summary>The least time between two reads of the icons in a battle.</summary>
    public const long ReadEveryMilliseconds = 100;

    /// <summary>How soon after the scene read as leaving a battle a read in battle again is the same battle (#2145): on
    /// 2026-12-17 (main 416221a8, game build 548ddc95…) the scene read out of battle once as the mine boss's intro
    /// resumed, 212 ms in the game's own log, so the next question a second later found it back and "Your turn" was
    /// said twice (docs/findings/battle-scene-reads-out-of-battle-as-boss-intro-resumes-logged.md). A new battle comes
    /// after the last one's results, well past this. A mid-turn count waiting to settle across the blip is dropped.
    /// </summary>
    public const long BlipMilliseconds = 1500;

    /// <summary>How long a mid-turn count holds before it is said: a guess to check by ear.</summary>
    public const long SettleMilliseconds = 400;

    private readonly IBattleTurnIcons icons;
    private readonly IBattleScene scene;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private long sceneAsked = long.MinValue / 2;
    private long iconsRead = long.MinValue / 2;
    private bool inBattle;
    private bool firstTurnPending;
    private TurnIcons? last;
    // The icons last said, and a mid-turn change waiting to settle.
    private TurnIcons? spoken;
    private TurnIcons? pending;
    private long pendingSince;
    private long turns;
    // The last ambush wipe, and a first enemy turn waiting to hear whether one comes (#1449).
    private long ambushAt = long.MinValue / 2;
    private long? firstEnemyTurnAt;
    // When the scene last read as leaving a battle, and the icons read and said then.
    private long leftAt = long.MinValue / 2;
    private (TurnIcons? Last, TurnIcons? Spoken)? leftWith;

    /// <summary>Turn lines said through <paramref name="announcer"/>, timed by <paramref name="time"/>.</summary>
    public TurnLine(IBattleTurnIcons icons, IBattleScene scene, IAnnouncer announcer, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(icons);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        this.icons = icons;
        this.scene = scene;
        this.announcer = announcer;
        this.time = time;
    }

    /// <summary>Dev mode's log of each icon read that differs from the one before (#254): by ear on 2026-11-23 a
    /// mid-turn gain was never said, and this shows whether the icons read changed. None, when not set.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>Whether a mid-turn count starts with what the action gave back or cost beyond an ordinary one
    /// (<see cref="BattleFeature.BattleTurnGains"/>, #695, see <see cref="Gain"/>); off when unset.</summary>
    public Func<bool> GainsOn { get; init; } = () => false;

    public int Pad(int pad, int buttons, bool made)
    {
        Tick();
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Tick();
        return keys;
    }

    /// <summary>What a turn's start says.</summary>
    public static string Says(TurnIcons turn)
    {
        ArgumentNullException.ThrowIfNull(turn);
        if (turn.Side == TurnIcons.EnemySide)
        {
            return "Enemy turn";
        }
        return $"Your turn, {Count(turn)}";
    }

    private void Tick()
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        if (WaitedForAmbush(now))
        {
            // No wipe came (#1459's reviewer: a missed one left the battle with no first turn line): said late, queued
            // as a first turn line is.
            Say(EnemyTurnLine().Text, turnStarted: true, interrupt: false);
        }
        string? said = null;
        var interrupt = false;
        var turnStarted = false;
        var firstTurn = false;
        string? superseded = null;
        lock (gate)
        {
            if (now - sceneAsked >= AskSceneEveryMilliseconds)
            {
                sceneAsked = now;
                var was = inBattle;
                inBattle = scene.InBattle();
                if (was && !inBattle)
                {
                    leftAt = now;
                    leftWith = (last, spoken);
                }
                else if (inBattle && !was && now - leftAt <= BlipMilliseconds
                    && leftWith is (var lastRead, var lastSaid))
                {
                    // The scene read out of battle for one question and back (#2145, the mine boss's intro on
                    // 2026-12-17): the same battle, whose turn was said.
                    last = lastRead;
                    spoken = lastSaid;
                    leftWith = null;
                    was = true;
                }
                firstTurnPending |= inBattle && !was;
                if (!inBattle)
                {
                    // A new battle's first icons are a turn start, even if they match the last battle's.
                    last = null;
                    spoken = null;
                    pending = null;
                    firstTurnPending = false;
                    firstEnemyTurnAt = null;
                }
            }
            if (!inBattle || now - iconsRead < ReadEveryMilliseconds)
            {
                return;
            }
            iconsRead = now;
            if (icons.Read() is not { } turn)
            {
                return;
            }
            // A player's side with no icons is a turn ending, not starting.
            var started = (last is not { } before || turn.Side != before.Side || turn.Full > before.Full) &&
                (turn.Side == TurnIcons.EnemySide || turn.Full + turn.Half > 0);
            var changed = last is { } previous && previous != turn;
            if (last != turn)
            {
                Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"icons side={turn.Side} full={turn.Full} half={turn.Half}"));
            }
            last = turn;
            if (started)
            {
                turnStarted = true;
                // A first enemy turn still waiting for a wipe is over: this turn's line says where the battle is.
                if (firstEnemyTurnAt is not null)
                {
                    firstEnemyTurnAt = null;
                    superseded = "turn";
                }
                // An ambush's first turn, the enemy's, says nothing when "Ambushed" says it (#1449): on 2026-12-03 "Enemy
                // turn" came just before "Ambushed". Both enemy-first starts in the layout logs were the ambush wipe
                // (docs/findings/battle-turn-side-start-and-end-layouts-logged.md). It waits for the wipe if none came
                // yet, and is said if none comes (AmbushWaitMilliseconds).
                said = Says(turn);
                if (firstTurnPending && turn.Side == TurnIcons.EnemySide && AmbushSaysIt())
                {
                    if (now - ambushAt <= AmbushWaitMilliseconds)
                    {
                        superseded = "ambush";
                    }
                    else
                    {
                        firstEnemyTurnAt = now;
                    }
                    said = null;
                }
                // A battle's first turn queues behind the battle-start lines (#772, by ear 2026-11-29); later turns cut
                // off the last turn's leftovers (#252), unless the action lines are kept (#1449).
                interrupt = !firstTurnPending && !WaitsForActions();
                firstTurn = firstTurnPending;
                firstTurnPending = false;
                spoken = turn;
                pending = null;
            }
            else if (changed && turn.Side == TurnIcons.PlayerSide && turn.Full + turn.Half > 0)
            {
                // A mid-turn change (#695) waits until the icons settle, so a spend and a gain read apart say one count.
                pending = turn;
                pendingSince = now;
            }
            else if (pending is { } waiting && waiting == turn && now - pendingSince >= SettleMilliseconds)
            {
                pending = null;
                if (waiting != spoken)
                {
                    said = Count(waiting);
                    if (GainsOn() && spoken is { } lastSaid && lastSaid.Side == waiting.Side &&
                        Gain(lastSaid, waiting) is { } gain)
                    {
                        said = $"{gain}, {said}";
                    }
                    spoken = waiting;
                }
            }
        }
        if (turnStarted)
        {
            // A turn starting ends the last action, whose line goes first (#1449).
            TurnStarting?.Invoke(firstTurn);
        }
        if (superseded is not null)
        {
            Dropped?.Invoke(EnemyTurnLine(), superseded);
        }
        if (said is not null)
        {
            Say(said, turnStarted, interrupt);
        }
    }

    // The first enemy turn's line, as a dropped one is told.
    private static Announcement EnemyTurnLine() =>
        new(Says(new TurnIcons(TurnIcons.EnemySide, 0, 0)), Interrupt: false) { Kind = SpeechKind.BattleEvent };

    // Whether a first enemy turn has waited AmbushWaitMilliseconds for a wipe that never came, and is now to be said.
    private bool WaitedForAmbush(long now)
    {
        lock (gate)
        {
            // Only while still read as in a battle: a battle that ended meanwhile has nothing to say it for.
            if (firstEnemyTurnAt is not { } at || now - at < AmbushWaitMilliseconds || !inBattle || !scene.InBattle())
            {
                return false;
            }
            firstEnemyTurnAt = null;
            return true;
        }
    }

    private void Say(string said, bool turnStarted, bool interrupt)
    {
        // Waiting for the action lines, a turn start is a queued battle event in a set of its own, so the speech policy
        // keeps it behind them rather than passing it on at once. Each its own source: a later turn's line taking an
        // earlier one's place would go ahead of the action lines between them.
        var queued = new Announcement(said, Interrupt: false)
        {
            Kind = SpeechKind.BattleEvent,
            Set = new SpeechSet(string.Create(CultureInfo.InvariantCulture, $"turn {Interlocked.Increment(ref turns)}")),
            Lasting = true,
        };
        if (turnStarted && WaitsForActions())
        {
            if (!HeldByActions(queued))
            {
                announcer.Announce(queued);
            }
            return;
        }
        announcer.Announce(new Announcement(said, Interrupt: interrupt));
    }

    /// <summary>Takes a turn start's line to say after an action still waiting for its hits (#1486,
    /// <see cref="ActionLines.HoldBehind"/>), returning true; false to say it now. Never when unset.</summary>
    public Func<Announcement, bool> HeldByActions { get; init; } = _ => false;

    /// <summary>Told as a turn starts, before its line (#1449: the last action's line is said first), with whether it is
    /// the battle's first turn (#1486: only that one keeps an action awaiting its hits). None when null.</summary>
    public Action<bool>? TurnStarting { get; init; }

    /// <summary>Whether the turn line queues behind the action lines rather than cutting them (#1449: "Your turn"
    /// waits for them); off when unset.</summary>
    public Func<bool> WaitsForActions { get; init; } = () => false;

    /// <summary>Whether "Ambushed" says a battle's first enemy turn, which then says nothing (#1449); off when unset.
    /// </summary>
    public Func<bool> AmbushSaysIt { get; init; } = () => false;

    /// <summary>How far apart a battle's first enemy turn and its ambush wipe count as one start (#1449). On 2026-12-03
    /// (mark 12, game build 548ddc95…, Steam 18330018) "Enemy turn" came at 1605620 ms and "Ambushed" at 1606481, 861
    /// ms later; one sample, so the margin is a guess, <c>[NEEDS VERIFICATION]</c> on more. With
    /// <see cref="AmbushSaysIt"/>, that first enemy turn waits this long for the wipe and is said if none came.</summary>
    public const long AmbushWaitMilliseconds = 2000;

    /// <summary>The ambush wipe played (<see cref="BattleStartLine"/>): a first enemy turn within
    /// <see cref="AmbushWaitMilliseconds"/> of it says nothing.</summary>
    public void Ambushed()
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        bool drop;
        lock (gate)
        {
            ambushAt = now;
            drop = firstEnemyTurnAt is not null;
            firstEnemyTurnAt = null;
        }
        if (drop)
        {
            Dropped?.Invoke(EnemyTurnLine(), "ambush");
        }
    }

    /// <summary>Told of each turn line dropped unsaid, with why, for the speech timing log (#1462). None when null.
    /// </summary>
    public Action<Announcement, string>? Dropped { get; init; }

    /// <summary>What a mid-turn change in the player's icons says: "3 actions, 1 half action", a half action counted as
    /// its own unit (#936).</summary>
    public static string Count(TurnIcons turn)
    {
        ArgumentNullException.ThrowIfNull(turn);
        var actions = Units(turn.Full, "action");
        return turn.Half > 0 ? $"{actions}, {Units(turn.Half, "half action")}" : actions;
    }

    /// <summary>What a mid-turn change from <paramref name="before"/> to <paramref name="after"/> gave back or cost
    /// beyond an ordinary action, which spends a half icon if there is one, else a full one: "Half turn gained" (a
    /// weakness or a critical turning a full icon half), "Turn lost", or null when it cost what an ordinary action
    /// does. Counted in half icons, as the turn-icon UI totals them; the halves-first spend is from
    /// docs/findings/turn-icon-count-changes-static.md (build 548ddc95…), and a weak hit's 4 to 3 and a half, then a
    /// plain hit's 2 and a half to 2, were logged on 2026-12-01 (#695). A miss's cost (the static note's doubled
    /// branch, a lead), a pass's and an item's are <c>[NEEDS VERIFICATION]</c> by ear. A gain of full icons never
    /// reaches here: the full icons rising reads as a new turn.</summary>
    public static string? Gain(TurnIcons before, TurnIcons after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var ordinary = before.Half > 0 ? 1 : 2;
        var beyond = (2 * after.Full + after.Half) - (2 * before.Full + before.Half - ordinary);
        if (beyond == 0)
        {
            return null;
        }
        var halves = Math.Abs(beyond);
        var turns = (halves / 2, halves % 2) switch
        {
            (0, _) => "Half turn",
            (1, 0) => "Turn",
            (var whole, 0) => string.Create(CultureInfo.InvariantCulture, $"{whole} turns"),
            (var whole, _) => string.Create(CultureInfo.InvariantCulture, $"{whole} and a half turns"),
        };
        return $"{turns} {(beyond > 0 ? "gained" : "lost")}";
    }

    private static string Units(int count, string unit) => count == 1
        ? $"1 {unit}"
        : string.Create(CultureInfo.InvariantCulture, $"{count} {unit}s");
}
