using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says a battle's own objective (#2024), "Objective: " and the game's words, once a fight (#2130): on the
/// player's first turn, and again only when it changes. It waits <see cref="AfterTurnMilliseconds"/> from that turn
/// so <see cref="TurnLine"/> and a scripted line the turn brings speak first, then for the dialogue window to stay
/// closed <see cref="QuietAfterLineMilliseconds"/>. It is queued, lasting and in a set of its own, so it never cuts a
/// line and only a newer objective takes its place. A scripted line that opens the window within
/// <see cref="CutWithinMilliseconds"/> of it cuts it, so it is said once more after that line. A fight ends only after
/// <see cref="NewFightAfterMilliseconds"/> out of battle: the scene read "not in battle" for about 200 ms before each
/// player turn of the logged chapter 1 boss fight (by-ear session 2026-12-17, game build 548ddc95…; excerpt on #2130). An objective the
/// game gives mid-turn, as the one boss battle logged did 1.9 s after "Your turn", is said at the next look. A battle
/// without one, by <see cref="BattleObjective.Label"/>, says nothing; the battle status key says it on demand. Takes
/// each input read only as a clock; every read reaches the game unchanged. Safe to call from any of the game's
/// threads.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleObjective)]
public sealed class BattleObjectiveLine : IWindowInputControls
{
    /// <summary>The least time between two looks.</summary>
    public const long LookEveryMilliseconds = 500;

    /// <summary>How long after a look first finds the player's turn the objective may be said: longer than
    /// <see cref="TurnLine"/> can take to see a battle and then its icons, and than the 2.6 s after "Your turn" at which
    /// the logged chapter 1 boss fight's scripted line opened the dialogue window (by-ear session 2026-12-17, game build
    /// 548ddc95…; log excerpt on #2130).</summary>
    public const long AfterTurnMilliseconds = 3500;

    /// <summary>How long the dialogue window must have stayed closed: a scripted line follows the one before it within
    /// about 0.1 s (<see cref="Metaphor.Core.Messages.WindowLine.StillUp"/>).</summary>
    public const long QuietAfterLineMilliseconds = 1000;

    /// <summary>How soon after the objective a line in the dialogue window counts as cutting it: the logged cut came
    /// 0.6 s after it, and the objective takes longer than this to say, so one heard in full isn't said again.</summary>
    public const long CutWithinMilliseconds = 1200;

    /// <summary>How long out of battle ends a fight, so the next one says its objective.</summary>
    public const long NewFightAfterMilliseconds = 3000;

    private readonly BattleObjective objective;
    private readonly IBattleTurnIcons icons;
    private readonly IBattleScene scene;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private long looked = long.MinValue / 2;
    private long? playerTurnAt;
    private long? outOfBattleAt;
    private long windowAt = long.MinValue / 2;
    private long saidAt = long.MinValue / 2;
    private bool cutOnce;
    private string? said;

    /// <summary>Says <paramref name="objective"/> through <paramref name="announcer"/> while <paramref name="scene"/> is a
    /// battle whose <paramref name="icons"/> have shown a player's turn, timed by <paramref name="time"/>.</summary>
    public BattleObjectiveLine(
        BattleObjective objective, IBattleTurnIcons icons, IBattleScene scene, IAnnouncer announcer, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(objective);
        ArgumentNullException.ThrowIfNull(icons);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        this.objective = objective;
        this.icons = icons;
        this.scene = scene;
        this.announcer = announcer;
        this.time = time;
    }

    /// <summary>Takes the line to say after a turn line held behind an action (<see cref="ActionLines.HoldBehind"/>),
    /// returning true; false to say it now. Required, so the wiring can't leave it out.</summary>
    public required Func<Announcement, bool> HeldByActions { get; init; }

    /// <summary>Dev mode's log of each objective found, by label. None, when not set.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>Takes each read of the dialogue window: a line in it holds the objective back, and one that opens just
    /// after the objective brings it back once.</summary>
    public void WindowRead(long? currentMessage)
    {
        if (currentMessage is null or 0)
        {
            return;
        }
        lock (gate)
        {
            windowAt = time.GetUtcNow().ToUnixTimeMilliseconds();
            if (said is not null && !cutOnce && windowAt - saidAt < CutWithinMilliseconds)
            {
                cutOnce = true;
                said = null;
            }
        }
    }

    public int Pad(int pad, int buttons, bool made)
    {
        Look();
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Look();
        return keys;
    }

    private void Look()
    {
        string line;
        lock (gate)
        {
            var now = time.GetUtcNow().ToUnixTimeMilliseconds();
            if (now - looked < LookEveryMilliseconds)
            {
                return;
            }
            looked = now;
            if (!scene.InBattle())
            {
                outOfBattleAt ??= now;
                if (now - outOfBattleAt >= NewFightAfterMilliseconds)
                {
                    playerTurnAt = null;
                    said = null;
                    cutOnce = false;
                }
                return;
            }
            outOfBattleAt = null;
            if (playerTurnAt is null && icons.Read() is { Side: TurnIcons.PlayerSide } turn && turn.Full + turn.Half > 0)
            {
                playerTurnAt = now;
            }
            if (playerTurnAt is not { } at || now - at < AfterTurnMilliseconds ||
                now - windowAt < QuietAfterLineMilliseconds || objective.Label() is not { } label || label == said ||
                objective.Says(label) is not { } text)
            {
                return;
            }
            said = label;
            saidAt = now;
            line = text;
            Log?.Invoke(label);
        }
        var announcement = new Announcement(line, Interrupt: false)
        {
            Kind = SpeechKind.BattleEvent,
            Set = new SpeechSet("battle objective"),
            Lasting = true,
        };
        if (!HeldByActions(announcement))
        {
            announcer.Announce(announcement);
        }
    }
}
