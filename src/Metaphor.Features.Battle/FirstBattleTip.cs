using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The first-time tip for battle (#1099, <see cref="TipStore"/>): the first time the game reads as in a battle
/// it says how to hear the command wheel, by its key and by holding R3 (<see cref="CommandWheel"/>, #1094). Each key and
/// button is read from its binding (<see cref="BattleKeys.All"/>), so a rebinding changes the tip, and the hold time is
/// the setting <c>battle.commandWheelHold</c>. Takes each input read only as a clock, asking the scene at most once every
/// <see cref="AskEveryMilliseconds"/> and not at all once the tip is heard, as <see cref="BattleEnds"/> does; every read
/// reaches the game unchanged. Safe to call from any of the game's threads.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleCommandWheel)]
public sealed class FirstBattleTip : IInputControls
{
    /// <summary>The tip's id in the list of tips heard.</summary>
    public const string TipId = "battle-wheel";

    /// <summary>The least time between two questions to the scene.</summary>
    public const long AskEveryMilliseconds = 1000;

    private readonly IBattleScene scene;
    private readonly TipStore tips;
    private readonly Func<ModSettings> settings;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private long lastAsked = long.MinValue / 2;

    /// <param name="scene">Whether a battle is on.</param>
    /// <param name="tips">The tips' store, which remembers it was said.</param>
    /// <param name="settings">The settings in force, for the bindings and the hold time.</param>
    /// <param name="announcer">Where the tip is queued.</param>
    /// <param name="time">The clock.</param>
    public FirstBattleTip(
        IBattleScene scene, TipStore tips, Func<ModSettings> settings, IAnnouncer announcer, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(tips);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        this.scene = scene;
        this.tips = tips;
        this.settings = settings;
        this.announcer = announcer;
        this.time = time;
    }

    /// <summary>The tip under <paramref name="settings"/>, or null when neither the key nor the hold is bound.</summary>
    public static string? Text(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var wheel = BattleKeys.All
            .Select(entry => entry.Key)
            .First(key => key.Key?.Name == "commandWheelKey")
            .Keys(settings);
        var hold = BattleKeys.All
            .Select(entry => entry.Key)
            .First(key => key.Button?.Name == "commandWheelHoldButton");
        var button = BindingNames.SpokenButtons(hold.Button!.From(settings));
        var milliseconds = CommandWheel.HoldLimit.From(settings).ToString(CultureInfo.InvariantCulture);
        return (wheel, button) switch
        {
            (null, null) => null,
            ({ } w, null) => $"In battle, {w} says the command wheel.",
            (null, { } b) => $"In battle, hold {b} for {milliseconds} milliseconds to hear the command wheel.",
            ({ } w, { } b) =>
                $"In battle, {w} says the command wheel, and so does holding {b} for {milliseconds} milliseconds.",
        };
    }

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

    private void Tick()
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        lock (gate)
        {
            if (now - lastAsked < AskEveryMilliseconds || settings().HasHeardTip(TipId))
            {
                return;
            }
            lastAsked = now;
        }
        if (scene.InBattle())
        {
            tips.Say(TipId, Text(settings()), announcer, fits: scene.InBattle);
        }
    }
}
