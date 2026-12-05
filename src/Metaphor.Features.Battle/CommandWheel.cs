using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The command wheel read aloud (#252, the maintainer's decision of 2026-11-24). The wheel has buttons and no
/// cursor, so the mod says it whole from what is known of it: <c>keys.battle.commandWheelKey</c> (F6) pressed alone says
/// each command with its keyboard key, and LB (<c>enemyHoldButtons</c>) held with <c>commandWheelButton</c> (D-pad Up)
/// says each with its pad button. Each acts as a <see cref="ScopedKey"/> does: in a battle it is hidden from the game,
/// elsewhere it reaches it; the chord hides only its D-pad button, and the shoulder taps hold LB back
/// (<see cref="HeldShoulders"/>, #811), as the enemy HP chords' do. <c>commandWheelHoldButton</c> (R3) held alone in a
/// battle for <see cref="HoldTime"/> says the pad line too (#1094, the maintainer's decision of 2026-11-29): R3 is the
/// game's auto-battle toggle, so the shoulder taps hold it back from the read it goes down while
/// <see cref="HeldButtons"/> says so, and hand it to the game on release as a tap unless the hold spoke, as the status
/// read's L3 does (#925). The game so sees a tap's press at the release rather than as it goes down.</summary>
/// <remarks>The pad's buttons are the wheel's on-screen ones (docs/raw-sources/battle-inventory-2026-11-17.md, build
/// 548ddc95…): Archetype Y, Melee X, Guard B, Synthesis A, Retry L3 (the maintainer's note of 2026-11-24 on #925),
/// Auto Battle R3, Analyse LT, Assist RT, Tactics LB, and the D-pad's Formation and Target. Item's and Pass's are the
/// default bindings, Menu and RB (docs/raw-sources/button-defaults-by-ear-2026-11-30.md); a player who remaps a pad
/// button still hears the default. The keyboard's keys are read from the game's live binding map at each press (#1504,
/// <see cref="BoundKeys"/>), the commands matched to its input actions in
/// docs/raw-sources/action-default-keys-by-log-2026-12-01c.md: Skill is Archetype, Wield Arms Melee, Raise Defences
/// Guard, Yield Turn Pass. That Formation and Target are the arrows' actions is <c>[NEEDS VERIFICATION]</c> by ear.
/// The wheel is said as a fixed list, so a command the game greys out for a turn is still in it. That the game's
/// auto-battle takes the
/// delayed tap of the shoulders' tap length is <c>[NEEDS VERIFICATION]</c> by ear, as for L3's Retry on #925.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleHits, BattleFeature.BattleCommandWheel)]
public sealed class CommandWheel : IInputControls
{
    // The wheel's commands in the keyboard line's order, each with its game action (#1504). Formation and Target are
    // each two actions, said "Up and Down".
    private static readonly (string Name, GameAction[] Actions)[] KeyboardCommands =
    [
        ("Archetype", [GameActions.Archetype]), ("Melee", [GameActions.Melee]), ("Guard", [GameActions.Guard]),
        ("Synthesis", [GameActions.Synthesis]), ("Item", [GameActions.Item]), ("Pass", [GameActions.Pass]),
        ("Retry", [GameActions.Retry]), ("Analyse", [GameActions.Analyse]), ("Assist", [GameActions.Assist]),
        ("Status", [GameActions.Status]), ("Auto Battle", [GameActions.AutoBattle]), ("Tactics", [GameActions.Tactics]),
        ("Formation", [GameActions.FormationUp, GameActions.FormationDown]),
        ("Target", [GameActions.TargetLeft, GameActions.TargetRight]),
    ];

    /// <summary>What the keyboard key says: each command with the key it is bound to now (#1504).</summary>
    public static string KeyboardLine(BoundKeys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return string.Join(", ", KeyboardCommands.Select(command =>
            $"{command.Name} {string.Join(" and ", command.Actions.Select(keys.Name))}"));
    }

    /// <summary>Names each command's key now (#1504); the defaults' fixed names when unset.</summary>
    public BoundKeys KeyNames { get; init; } = BoundKeys.Defaults;

    /// <summary>What the pad chord says.</summary>
    public const string PadLine = "Archetype Y, Melee X, Guard B, Synthesis A, Item Menu, Pass RB, Retry L3, " +
        "Analyse LT, Assist RT, Auto Battle R3, Tactics LB, Formation D-pad up and down, Target D-pad left and right";

    /// <summary>How long R3 is held alone before it says the wheel rather than tap the game, by default: 400 ms, the
    /// maintainer's decision of 2026-11-29 on #1094.</summary>
    public const int HoldMilliseconds = 400;

    /// <summary>The hold time as a slider: 400 ms, 100 to 1,000 in steps of 50, as the status hold's (#941).</summary>
    public static SliderLimit HoldLimit { get; } = new("battle", "commandWheelHold", HoldMilliseconds, 100, 1000, 50)
    {
        Spoken = "Command wheel hold time",
        Description = "How long, in milliseconds, `R3` is held alone in a battle before it says the command wheel " +
            "(`battleCommandWheel`) instead of reaching the game as a tap (Auto Battle). Raise it if a quick press " +
            "says the wheel.",
        Order = 76,
    };

    /// <summary>The hold time now, read at each pad read (<see cref="HoldLimit"/>); the default when unset.</summary>
    public Func<int> HoldTime { get; init; } = () => HoldMilliseconds;

    /// <summary>Whether a menu is open, as the shoulder taps ask (<see cref="ShoulderTaps.MenuOpen"/>): R3 is the menus'
    /// details button there and reaches them at once, so a hold says nothing over the details.</summary>
    public Func<bool> MenuOpen { get; init; } = () => false;

    private readonly Func<BattleBindings> bindings;
    private readonly IBattleScene scene;
    private readonly ScopedKey key;
    private readonly ScopedKey chord;
    private readonly PadHold hold;
    private readonly Action speakPad;

    /// <summary>The key and chord on the bindings in force, read on each input read (#661).</summary>
    public CommandWheel(IBattleScene scene, IAnnouncer announcer, Func<BattleBindings> bindings)
        : this(scene, announcer, bindings, TimeProvider.System)
    {
    }

    /// <summary>The key and chord as above, the hold timed by <paramref name="time"/>.</summary>
    public CommandWheel(IBattleScene scene, IAnnouncer announcer, Func<BattleBindings> bindings, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(time);
        this.bindings = bindings;
        this.scene = scene;
        speakPad = () => announcer.Announce(new Announcement(PadLine, Interrupt: true));
        hold = new PadHold(scene, time, () => HoldTime());
        key = new ScopedKey(
            () => 0, () => bindings().CommandWheelKey, scene.InBattle,
            () => announcer.Announce(new Announcement(KeyboardLine(KeyNames), Interrupt: true)));
        chord = new ScopedKey(
            () => bindings() is var b && b.CommandWheelButton != 0 ? b.EnemyHoldButtons | b.CommandWheelButton : 0,
            () => 0,
            scene.InBattle,
            speakPad,
            hide: () => bindings().CommandWheelButton);
    }

    public int Pad(int pad, int buttons, bool made)
    {
        var bound = HoldButton();
        // Every read goes to the hold, so a release in a menu is still seen.
        if (bound != 0 && made && hold.Read(pad, buttons, bound) && !MenuOpen())
        {
            speakPad();
        }
        return chord.Pad(pad, buttons, made);
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => key.Keys(keys);

    /// <summary>The chord's hold for the shoulder taps (#811): in a battle, the hold buttons while the chord is bound, so
    /// LB is kept from the game (which opens Tactics on it) until it's let go; 0 outside one.</summary>
    public int HeldShoulders()
    {
        var b = bindings();
        return b.CommandWheelButton != 0 && scene.InBattle() ? b.EnemyHoldButtons : 0;
    }

    /// <summary>The hold button the shoulder taps hold back now (#1094, <see cref="ShoulderTaps"/>): in a battle, R3
    /// (<c>commandWheelHoldButton</c>), until a hold has spoken, which drops its tap; 0 otherwise.</summary>
    public int HeldButtons()
    {
        var bound = HoldButton();
        return bound != 0 && !hold.Spoke && scene.InBattle() ? bound : 0;
    }

    // The hold button, or 0 when unbound or one the taps can't hold back, since the game would act on it as it goes down.
    private int HoldButton()
    {
        var bound = bindings().CommandWheelHoldButton;
        return bound != 0 && (bound & ~ShoulderTaps.Holdable) == 0 ? bound : 0;
    }
}
