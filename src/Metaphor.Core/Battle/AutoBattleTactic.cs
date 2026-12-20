namespace Metaphor.Core.Battle;

/// <summary>The party's Auto Battle tactic (#257), on build 548ddc95… (Steam build 18330018), read statically
/// (docs/findings/battle-auto-battle-tactic-is-a-unit-word-static.md): the tactic chosen on the Tactics list is written
/// as a 16-bit number to <see cref="Offset"/> of every unit record 1 to 19, a member who joins takes unit
/// <see cref="LeaderUnit"/>'s, and the list's own current-tactic label names tactic n by serial
/// <see cref="FirstSerial"/> plus n (<c>System_Battle_Tactics_01</c> to <c>_06</c>).</summary>
public static class AutoBattleTactic
{
    /// <summary>The tactic's offset in a unit record, a 16-bit number.</summary>
    public const int Offset = 0x163c;

    /// <summary>The unit whose tactic a joining member copies, so the party's.</summary>
    public const int LeaderUnit = 1;

    /// <summary>How many tactics the list offers.</summary>
    public const int Count = 6;

    /// <summary>Tactic 0's name serial, <c>System_Battle_Tactics_01</c>.</summary>
    public const int FirstSerial = 1536;

    /// <summary>The tactic in a word read at <see cref="Offset"/>: its low 16 bits, or null past the six.</summary>
    public static int? Of(int word) => (word & 0xffff) is var tactic and < Count ? tactic : null;

    /// <summary>The name serial of <paramref name="tactic"/>.</summary>
    public static int SerialOf(int tactic) => FirstSerial + tactic;
}
