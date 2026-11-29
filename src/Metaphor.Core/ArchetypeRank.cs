using System.Buffers.Binary;

namespace Metaphor.Core;

/// <summary>A party member's current archetype rank (#935), from its unit's bytes from <see cref="Offset"/>: the current
/// slot's index, a <c>u16</c> at unit <c>+0x94</c>, then the archetype slots from <c>+0x98</c>
/// (<see cref="LearnClassCall"/>). The rank is byte <c>+0x8</c> of that slot, when used. Build 548ddc95… (Steam
/// 18330018): static reads say <c>+0x94</c> is an index, and a 2026-11-29 Debug capture matched slot
/// <c>[+0x94]</c>'s byte to the screen for six members (docs/findings/archetype-rank-slot-and-max-static.md). Saying it
/// right is <c>[NEEDS VERIFICATION]</c> by ear.</summary>
public static class ArchetypeRank
{
    /// <summary>The current archetype's offset in the unit; the bytes read start here.</summary>
    public const int Offset = 0x94;

    /// <summary>The rank's offset in a slot.</summary>
    public const int RankOffset = 0x8;

    /// <summary>The bytes read: from <see cref="Offset"/> to the last slot's end.</summary>
    public const int Length = LearnClassCall.SlotsOffset - Offset + LearnClassCall.SlotsLength;

    /// <summary>The current archetype's rank in <paramref name="unit"/>, read from <see cref="Offset"/>; null for a short
    /// read, an index past the last slot or at an unused one, or rank 0.</summary>
    public static int? Of(ReadOnlySpan<byte> unit)
    {
        if (unit.Length < Length)
        {
            return null;
        }
        var current = BinaryPrimitives.ReadUInt16LittleEndian(unit);
        if (current >= LearnClassCall.SlotCount)
        {
            return null;
        }
        var slot = unit.Slice(LearnClassCall.SlotsOffset - Offset + current * LearnClassCall.SlotSize, LearnClassCall.SlotSize);
        return (slot[0] & 1) != 0 && slot[RankOffset] is > 0 and var rank ? rank : null;
    }
}

/// <summary>Reads a party unit's bytes from <see cref="ArchetypeRank.Offset"/> (#935).</summary>
public interface IUnitArchetypes
{
    /// <summary>The highest unit number read; units run from 1.</summary>
    int LastUnit { get; }

    /// <summary>Unit <paramref name="unit"/>'s <see cref="ArchetypeRank.Length"/> bytes from
    /// <see cref="ArchetypeRank.Offset"/>, or null when unreadable.</summary>
    byte[]? Read(int unit);
}
