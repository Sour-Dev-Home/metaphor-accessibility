using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says a battle's own objective (#2024), "Objective: " and the game's words, once the player's first turn has
/// started, and again when it changes. It waits <see cref="AfterTurnMilliseconds"/> from that turn so <see cref="TurnLine"/>
/// speaks first, and is queued, lasting and in a set of its own, so it never cuts a line and only a newer objective takes
/// its place. An objective the game gives mid-turn, as the one boss battle logged did 1.9 s after "Your turn", is said
/// at the next look. A battle without one, by <see cref="BattleObjective.Label"/>, says nothing. Takes each input read only as a clock; every read reaches the
/// game unchanged. Safe to call from any of the game's threads.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleObjective)]
public sealed class BattleObjectiveLine : IInputControls
{
    /// <summary>The least time between two looks.</summary>
    public const long LookEveryMilliseconds = 500;

    /// <summary>How long after a look first finds the player's turn the objective may be said: longer than
    /// <see cref="TurnLine"/> can take to see a battle and then its icons.</summary>
    public const long AfterTurnMilliseconds =
        TurnLine.AskSceneEveryMilliseconds + (2 * TurnLine.ReadEveryMilliseconds);

    private readonly BattleObjective objective;
    private readonly IBattleTurnIcons icons;
    private readonly IBattleScene scene;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private long looked = long.MinValue / 2;
    private long? playerTurnAt;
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
                playerTurnAt = null;
                said = null;
                return;
            }
            if (playerTurnAt is null && icons.Read() is { Side: TurnIcons.PlayerSide } turn && turn.Full + turn.Half > 0)
            {
                playerTurnAt = now;
            }
            if (playerTurnAt is not { } at || now - at < AfterTurnMilliseconds ||
                objective.Label() is not { } label || label == said || objective.Says(label) is not { } text)
            {
                return;
            }
            said = label;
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
