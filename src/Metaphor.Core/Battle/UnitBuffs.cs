using System.Globalization;
using System.Text.Json.Serialization;

namespace Metaphor.Core.Battle;

/// <summary>A battle unit's four buff stages and their turns left (#1734), as its record holds them on build 548ddc95…
/// (docs/findings/battle-unit-buffs-and-debuffs-static.md): a signed stage byte at <c>+0x40 + k</c>, -3 to 3, and its
/// turns at <c>+0x44 + k</c>, which the game's setter caps at 3. Kind <c>k</c> is 0 attack, 1 defence, 2 evasion and
/// 3 hit: the damage and hit-rate code reads the attacker's 0 and 3 and the target's 1 and 2.</summary>
public sealed class UnitBuffs
{
    /// <summary>The stage bytes' offset in the unit record.</summary>
    public const int StagesOffset = 0x40;

    /// <summary>The turn bytes' offset in the unit record; turn byte <c>k</c> goes with stage <c>k</c>.</summary>
    public const int TurnsOffset = 0x44;

    /// <summary>The bytes read from <see cref="StagesOffset"/>: the four stages, then the four turn counts.</summary>
    public const int Size = 8;

    /// <summary>The number of kinds: attack, defence, evasion, hit.</summary>
    public const int Kinds = 4;

    private const int MaxStage = 3;
    private const int MaxTurns = 3;
    private const int Evasion = 2;
    private const int Hit = 3;

    private static readonly string[] Words = ["Attack", "Defence", "Evasion", "Hit"];

    // Also how a recording reads buffs back (#1872): a recording made before they were written whole has none, and a
    // replay stops on it rather than say none.
    [JsonConstructor]
    private UnitBuffs(IReadOnlyList<int> stages, IReadOnlyList<int> turnsLeft)
    {
        if (stages?.Count != Kinds || turnsLeft?.Count != Kinds)
        {
            throw new ArgumentException($"a unit's buffs need {Kinds} stages and {Kinds} turn counts");
        }
        Stages = [.. stages];
        TurnsLeft = [.. turnsLeft];
    }

    /// <summary>The stages, attack, defence, evasion and hit, each -3 to 3.</summary>
    public IReadOnlyList<int> Stages { get; }

    /// <summary>The turns left on each stage, in the same order.</summary>
    public IReadOnlyList<int> TurnsLeft { get; }

    /// <summary>The stages and turns in <paramref name="bytes"/>, read from <see cref="StagesOffset"/>; null when
    /// fewer than <see cref="Size"/> were read or a stage is outside -3 to 3, so a misread says none.</summary>
    public static UnitBuffs? From(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Size)
        {
            return null;
        }
        var stages = new int[Kinds];
        var turns = new int[Kinds];
        for (var kind = 0; kind < Kinds; kind++)
        {
            stages[kind] = (sbyte)bytes[kind];
            turns[kind] = bytes[Kinds + kind];
            if (Math.Abs(stages[kind]) > MaxStage)
            {
                return null;
            }
        }
        return new UnitBuffs(stages, turns);
    }

    /// <summary>Stage <paramref name="kind"/>, -3 to 3.</summary>
    public int Stage(int kind) => Stages[kind];

    /// <summary>Turns left on stage <paramref name="kind"/>.</summary>
    public int Turns(int kind) => TurnsLeft[kind];

    /// <summary>Each stage that isn't 0, attack first: "Attack up, 2 turns", "Defence down 2 levels, 1 turn". Hit and
    /// evasion with the same stage and turns are one, "Hit and evasion up", as the game's battle snapshot
    /// (<c>0x2b9f50</c>) sets both from one value. A turn count of 0 or over 3 is left out.</summary>
    public IReadOnlyList<string> Says()
    {
        var said = new List<string>();
        for (var kind = 0; kind < Evasion; kind++)
        {
            Add(said, Words[kind], kind);
        }
        if (Stages[Evasion] == Stages[Hit] && TurnsLeft[Evasion] == TurnsLeft[Hit])
        {
            Add(said, "Hit and evasion", Hit);
        }
        else
        {
            Add(said, Words[Hit], Hit);
            Add(said, Words[Evasion], Evasion);
        }
        return said;
    }

    private void Add(List<string> said, string word, int kind)
    {
        var stage = Stages[kind];
        if (stage == 0)
        {
            return;
        }
        var line = $"{word} {(stage > 0 ? "up" : "down")}";
        if (Math.Abs(stage) > 1)
        {
            line += string.Create(CultureInfo.InvariantCulture, $" {Math.Abs(stage)} levels");
        }
        var left = TurnsLeft[kind];
        if (left is > 0 and <= MaxTurns)
        {
            line += string.Create(CultureInfo.InvariantCulture, $", {left} turn{(left == 1 ? "" : "s")}");
        }
        said.Add(line);
    }
}
