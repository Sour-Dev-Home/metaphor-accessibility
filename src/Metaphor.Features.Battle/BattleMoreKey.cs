using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The battle's "tell me more" key (#1037, the maintainer's decision of 2026-12-19): F3
/// (<see cref="BattleBindings.DetailsKey"/>), the details key of the menus, dialogue and field, says what the enemy looks
/// like in a battle, as the look key does (<see cref="BattleEnemyHp.LookAt"/>), and is hidden from the game. It reaches
/// the game outside a battle. A battle menu's details come first: the menus' details key takes F3 while a menu is open,
/// before this key reads it. While the dialogue window holds a message, F3 is left to the dialogue's details key. On the
/// pad the look's chord, LB with Y, does the same; R3 is the game's Auto Battle and the command wheel's here
/// (<see cref="BattleBindings.KeyF3"/>). It carries the look key and chord (<see cref="BattleEnemyHp.Look"/>) too, so the
/// module adds one control for both.
/// <para>One key whose line falls back through what is in front of the player is Unseen Desire's describe key, which in
/// a battle describes who is in front of you: the Persona 5 Royal accessibility mod by Haru
/// (<c>AquaRose7/unseen-desire</c>, GPL-3.0, commit <c>a849efc9baa7fd12f665f66d782ebe139b64c199</c>,
/// <c>p5r.accessibility/Components/Describe/Describers.cs</c>, <c>DescribeKeys</c>;
/// docs/raw-sources/unseen-desire-look-keys-2026-12-19.md). The idea only; no code or text is copied.</para></summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleHits, BattleFeature.BattleEnemyLooks)]
public sealed class BattleMoreKey : IWindowInputControls
{
    private readonly IInputControls look;
    private readonly ScopedKey key;
    private volatile bool message;

    /// <summary>The look key and chord of <paramref name="enemies"/> (<see cref="BattleEnemyHp.Look"/>), then the key
    /// <paramref name="key"/>, read on each input, that says <paramref name="enemies"/>' look while
    /// <paramref name="inBattle"/> says a battle is on and no dialogue message is up.</summary>
    public BattleMoreKey(BattleEnemyHp enemies, Func<int> key, Func<bool> inBattle, Func<int>? second = null)
    {
        ArgumentNullException.ThrowIfNull(enemies);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(inBattle);
        look = enemies.Look;
        this.key = new ScopedKey(() => 0, key, () => !message && inBattle(), enemies.LookAt)
        {
            Second = second ?? (() => 0),
        };
    }

    /// <summary>Notes whether the dialogue window holds a message.</summary>
    public void WindowRead(long? currentMessage) => message = currentMessage is { } held && held != 0;

    /// <summary>Takes one read of the pad: the look's chord only, as F3 has no pad binding of its own.</summary>
    public int Pad(int pad, int buttons, bool made) => look.Pad(pad, buttons, made);

    /// <summary>Takes one read of the keys: the look key, then F3; a press in a battle says the look, and the key is
    /// hidden.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => key.Keys(look.Keys(keys));
}
