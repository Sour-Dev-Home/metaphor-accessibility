using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The battle feature's keys, each 0 when unbound: the status key and buttons (#631) and the enemy HP keys
/// (#767): the next, previous and all-enemies keys, and on the pad <see cref="EnemyHoldButtons"/> held with the next,
/// previous and all-enemies buttons; the HP and MP key (#692); the enemy look key (#699); and the command wheel's key,
/// chord button and hold button (#252, #1094); and the "tell me more" key, F3, which says the enemy's look as the look
/// key does (#1037). The settings file can
/// rebind each under <c>keys.battle</c> (#661, <see cref="From"/>).</summary>
public sealed record BattleBindings(
    int StatusButtons,
    int StatusKey,
    int EnemyHpKey,
    int EnemyNextKey,
    int EnemyPreviousKey,
    int EnemyHoldButtons,
    int EnemyHpButton,
    int EnemyNextButton,
    int EnemyPreviousButton,
    int HpMpKey,
    int EnemyLookKey = BattleBindings.KeyI,
    int CommandWheelKey = BattleBindings.KeyC,
    int CommandWheelButton = BattleBindings.DpadLeft,
    int CommandWheelHoldButton = BattleBindings.RightThumb,
    int HpMpButtons = BattleBindings.TriggersRight,
    int EnemyLookButton = BattleBindings.ButtonY,
    int DetailsKey = BattleBindings.KeyF3)
{
    /// <summary>The F3 key, code <c>0x72</c> (VK_F3): the "tell me more" key (#1037, the maintainer's decision of
    /// 2026-12-19), as in the menus, dialogue and the field. The game's default keyboard map gives no action F3
    /// (docs/raw-sources/action-default-keys-by-log-2026-12-01c.md, game build 548ddc95…, Steam build 18330018; action 94
    /// is missing from it, so that it isn't F3 is [NEEDS VERIFICATION]), and no other mod battle key is F3. The pad has
    /// no R3 for it here: a tap of R3 is the game's Auto Battle and a hold the command wheel's (#1094), so the pad's is
    /// the look's chord, LB with Y (<see cref="ButtonY"/>).</summary>
    public const int KeyF3 = 0x72;

    /// <summary>The HP and MP key's pad chord (#1787): LT and RT held, then D-pad Right (<c>0x0100</c>, <c>0x0200</c>,
    /// <c>0x0020</c>, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95). The battle's LB layer has
    /// only Y free and L3 and R3 are single-button mod bindings here, so it takes the mod's trigger layer, held back from
    /// the game while it forms (the menus' shoulder hold); no other mod chord is LT and RT with D-pad Right, and the
    /// D-pad button is hidden while it's held.</summary>
    public const int TriggersRight = 0x0100 | 0x0200 | DpadRight;

    /// <summary>Y in the game's pad mask, <c>0x1000</c> (same source): with <see cref="EnemyHoldButtons"/> (LB), the
    /// enemy look key's chord (#1787), the one face button left free under the battle's LB, beside the enemy chords.
    /// LB is held back in a battle (<see cref="BattleEnemyHp.HeldShoulders"/>) and Y is hidden while the chord is held.
    /// </summary>
    public const int ButtonY = 0x1000;

    /// <summary>R3 in the game's pad mask: XInput's right thumb, <c>0x0004</c> on build 548ddc95…
    /// (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md). Held alone, the command wheel's button, the
    /// maintainer's decision of 2026-11-29 on #1094; a tap still reaches the game, whose auto-battle toggle it is.
    /// </summary>
    public const int RightThumb = 0x0004;

    /// <summary>The I key, code <c>0x49</c>: the enemy look key (#699), free of the game's battle keys read aloud on
    /// 2026-11-22 (below) and of the mod's.</summary>
    public const int KeyI = 0x49;

    /// <summary>The F6 key, code <c>0x75</c> (VK_F6): the command wheel key (#252). It was C until #1575: C is the game's
    /// Cancel/Back (action 5, docs/raw-sources/action-default-keys-by-log-2026-12-01c.md) and the mod hid it in a battle.
    /// F6 is in no game default and no mod default, and types nothing in name entry.</summary>
    public const int KeyC = 0x75;

    /// <summary>D-pad Up in the game's pad mask, <c>0x0010</c> on build 548ddc95…
    /// (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md): held with <see cref="EnemyHoldButtons"/> (LB), the
    /// enemy before's chord since #2075 (the maintainer's decision of 2026-12-16: Up is "previous" in the field, on the
    /// travel map and on the Archetype Tree). It was the command wheel's chord (#252), which is on D-pad Left now;
    /// before #1007 it was the enemy before's.</summary>
    public const int DpadUp = 0x0010;

    /// <summary>L3 in the game's pad mask: XInput's left thumb, <c>0x0002</c> on build 548ddc95…
    /// (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md).</summary>
    public const int LeftThumb = 0x0002;

    /// <summary>The B key, code <c>0x42</c>: the status key since #1007, free of the game's battle keys read aloud on
    /// 2026-11-22 (docs/raw-sources/battle-key-bindings-2026-11-22.md) and of the mod's. It was H, the game's Raise
    /// Defences (Guard), which the status key hid from the game in a battle.</summary>
    public const int KeyB = 0x42;

    /// <summary>The M key, code <c>0x4D</c>: the HP and MP key (#692), free of the game's battle keys read aloud on
    /// 2026-11-22 (below) and of the mod's.</summary>
    public const int KeyM = 0x4D;

    /// <summary>The status key is B and L3: L3 the maintainer's choice of 2026-11-21, B since H, the game's Guard, moved
    /// off it (the maintainer's decision of 2026-11-24 on #1007). The enemy HP keys are K, J and L,
    /// and LB held with D-pad Down, Up and Left, the maintainer's decision of 2026-11-23 on #767, mirroring the field
    /// list's: the game's battle keys, read aloud on 2026-11-22, are Q, H, F, E, Tab, N, T and 1 to 5, so F (its
    /// keyboard melee) and R3 (its auto-battle toggle) stay with the game. The codes: K <c>0x4B</c>, J <c>0x4A</c>,
    /// L <c>0x4C</c>; LB <c>0x0400</c>, D-pad Down <c>0x0040</c>, Up <c>0x0010</c>, Left <c>0x0080</c> on game build
    /// 548ddc95… (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md). LB going down in a battle opens Tactics (by
    /// ear, session of 2026-11-23, build 0c122d3 Debug, Steam 18330018, #811), so the chords hold it back until it's let
    /// go (<see cref="BattleEnemyHp.HeldShoulders"/>). D-pad Up with LB is the enemy before since #2075 (it was
    /// the command wheel's since #252, and the enemy before was LB with D-pad Left) and LB with D-pad Left is the
    /// command wheel's; every enemy's HP is LB with D-pad Right (<c>0x0020</c>, same source), the maintainer's decision
    /// of 2026-11-24 on #1007.</summary>
    public static BattleBindings Default { get; } =
        new(LeftThumb, KeyB, 0x4C, 0x4B, 0x4A, 0x0400, DpadRight, DpadDown, DpadUp, KeyM);

    /// <summary>D-pad Down, Left and Right in the game's pad mask, <c>0x0040</c>, <c>0x0080</c> and <c>0x0020</c> on
    /// build 548ddc95… (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md): with LB, the next enemy, the command
    /// wheel (since #2075; the enemy before was here) and every enemy's HP.</summary>
    public const int DpadDown = 0x0040;

    /// <inheritdoc cref="DpadDown"/>
    public const int DpadLeft = 0x0080;

    /// <inheritdoc cref="DpadDown"/>
    public const int DpadRight = 0x0020;

    /// <summary>The bindings the settings file's <c>keys.battle</c> object names, each missing or unusable one the
    /// default.</summary>
    public static BattleBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new BattleBindings(
            settings.Binding("battle", "statusButtons", Default.StatusButtons),
            settings.Binding("battle", "statusKey", Default.StatusKey),
            settings.Binding("battle", "enemyHpKey", Default.EnemyHpKey),
            settings.Binding("battle", "enemyNextKey", Default.EnemyNextKey),
            settings.Binding("battle", "enemyPreviousKey", Default.EnemyPreviousKey),
            settings.Binding("battle", "enemyHoldButtons", Default.EnemyHoldButtons),
            settings.Binding("battle", "enemyHpButton", Default.EnemyHpButton),
            settings.Binding("battle", "enemyNextButton", Default.EnemyNextButton),
            settings.Binding("battle", "enemyPreviousButton", Default.EnemyPreviousButton),
            settings.Binding("battle", "hpMpKey", Default.HpMpKey),
            settings.Binding("battle", "enemyLookKey", Default.EnemyLookKey),
            settings.Binding("battle", "commandWheelKey", Default.CommandWheelKey),
            settings.Binding("battle", "commandWheelButton", Default.CommandWheelButton),
            settings.Binding("battle", "commandWheelHoldButton", Default.CommandWheelHoldButton),
            settings.Binding("battle", "hpMpButtons", Default.HpMpButtons),
            settings.Binding("battle", "enemyLookButton", Default.EnemyLookButton),
            settings.Binding("battle", "detailsKey", Default.DetailsKey))
        {
            CommandWheelSecondKey = settings.Binding("battle", "commandWheelSecondKey", Default.CommandWheelSecondKey),
            DetailsSecondKey = settings.Binding("battle", "detailsSecondKey", Default.DetailsSecondKey),
        };
    }

    /// <summary>The command wheel key's second binding (#2407, <see cref="SecondKey"/>): 9, free in a battle.</summary>
    public int CommandWheelSecondKey { get; init; } = SecondKey.Nine;

    /// <summary>The details key's second binding (#2407): period.</summary>
    public int DetailsSecondKey { get; init; } = SecondKey.Period;
}
