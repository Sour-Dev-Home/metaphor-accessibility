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

    /// <summary>The top rank, a mastered archetype: three readable functions stop at 20 (build 548ddc95…,
    /// docs/findings/archetype-rank-slot-and-max-static.md).</summary>
    public const int Max = 20;

    /// <summary>The bytes read: from <see cref="Offset"/> to the last slot's end.</summary>
    public const int Length = LearnClassCall.SlotsOffset - Offset + LearnClassCall.SlotsLength;

    /// <summary>The current archetype's rank in <paramref name="unit"/>, read from <see cref="Offset"/>; null for a short
    /// read, an index past the last slot or at an unused one, or rank 0.</summary>
    public static int? Of(ReadOnlySpan<byte> unit) => Current(unit)?.Rank;

    /// <summary>The current slot's archetype (its <c>int</c> at slot <c>+0x4</c>) and rank in <paramref name="unit"/>
    /// (#1093), null when <see cref="Of"/> is. Which name the archetype number goes by is <c>[NEEDS VERIFICATION]</c>.</summary>
    public static ArchetypeSlot? Current(ReadOnlySpan<byte> unit)
    {
        var slot = UsedSlot(unit, out _);
        return slot.Length > 0 && slot[RankOffset] is > 0 and var rank
            ? new ArchetypeSlot(BinaryPrimitives.ReadInt32LittleEndian(slot[LearnClassCall.SlotClassOffset..]), rank)
            : null;
    }

    /// <summary>The rank of archetype <paramref name="classId"/> in <paramref name="unit"/>, read from
    /// <see cref="Offset"/>: byte <see cref="RankOffset"/> of the first used slot whose class ID (slot <c>+0x4</c>) is
    /// it; null for a short read, no such slot or rank 0. That the Equipment archetype list's class IDs are the slots'
    /// numbering is the finding's lead (docs/findings/equipment-archetype-list-rows-static.md).</summary>
    public static int? OfClass(ReadOnlySpan<byte> unit, int classId)
    {
        if (unit.Length < Length)
        {
            return null;
        }
        for (var index = 0; index < LearnClassCall.SlotCount; index++)
        {
            var slot = unit.Slice(LearnClassCall.SlotsOffset - Offset + index * LearnClassCall.SlotSize,
                LearnClassCall.SlotSize);
            if ((slot[0] & 1) != 0
                && BinaryPrimitives.ReadInt32LittleEndian(slot[LearnClassCall.SlotClassOffset..]) == classId)
            {
                return slot[RankOffset] is > 0 and var rank ? rank : null;
            }
        }
        return null;
    }

    /// <summary>The EXP's offset in a slot: <c>0x38ad20</c> returns the <c>int</c> there (build 548ddc95…,
    /// docs/findings/archetype-rank-slot-and-max-static.md), and a won battle raised it in each member's current slot by
    /// the screen's archetype EXP (docs/raw-sources/battle-exp-capture-by-ear-2026-12-01.md, #1092).</summary>
    public const int ExpOffset = 0xc;

    /// <summary>The current slot's index and EXP in <paramref name="unit"/>, read from <see cref="Offset"/>; null for a
    /// short read, an index past the last slot or an unused one.</summary>
    public static (int Slot, int Exp)? CurrentExp(ReadOnlySpan<byte> unit)
    {
        var slot = UsedSlot(unit, out var current);
        return slot.Length > 0 ? (current, BinaryPrimitives.ReadInt32LittleEndian(slot[ExpOffset..])) : null;
    }

    /// <summary>The current slot's bytes and <paramref name="current"/> index; empty for a short read, an index past
    /// the last slot or an unused slot.</summary>
    private static ReadOnlySpan<byte> UsedSlot(ReadOnlySpan<byte> unit, out int current)
    {
        current = unit.Length < Length ? -1 : BinaryPrimitives.ReadUInt16LittleEndian(unit);
        if (current is < 0 || current >= LearnClassCall.SlotCount)
        {
            return [];
        }
        var slot = unit.Slice(LearnClassCall.SlotsOffset - Offset + current * LearnClassCall.SlotSize, LearnClassCall.SlotSize);
        return (slot[0] & 1) != 0 ? slot : [];
    }
}

/// <summary>A unit's current archetype number and its rank (<see cref="ArchetypeRank.Current"/>).</summary>
public readonly record struct ArchetypeSlot(int Archetype, int Rank);

/// <summary>Reads a party unit's bytes from <see cref="ArchetypeRank.Offset"/> (#935).</summary>
public interface IUnitArchetypes
{
    /// <summary>The highest unit number read; units run from 1.</summary>
    int LastUnit { get; }

    /// <summary>Unit <paramref name="unit"/>'s <see cref="ArchetypeRank.Length"/> bytes from
    /// <see cref="ArchetypeRank.Offset"/>, or null when unreadable.</summary>
    byte[]? Read(int unit);
}
