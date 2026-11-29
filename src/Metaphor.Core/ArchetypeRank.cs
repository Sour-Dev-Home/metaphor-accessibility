using System.Buffers.Binary;

namespace Metaphor.Core;

/// <summary>A party member's current archetype rank (#935), from its unit's bytes from <see cref="Offset"/>: the current
/// archetype, a <c>u16</c> at unit <c>+0x94</c>, then the archetype slots from <c>+0x98</c>
/// (<see cref="LearnClassCall"/>). The rank is byte <c>+0x8</c> of the used slot holding the current archetype. Static
/// leads only, build 548ddc95… (Steam 18330018): <c>0x389ef0</c> searches those slots for the archetype, and
/// <c>GetClassLevel</c> (<c>0x9078f0</c>) returns byte <c>+0x8</c> of a record found through <c>.text1</c>
/// (docs/findings/menu-values-party-unit-static.md, sections 1 and 6). That the record is the unit's slot, so this
/// byte is the rank the screen shows, is <c>[NEEDS VERIFICATION]</c> by ear.</summary>
public static class ArchetypeRank
{
    /// <summary>The current archetype's offset in the unit; the bytes read start here.</summary>
    public const int Offset = 0x94;

    /// <summary>The rank's offset in a slot.</summary>
    public const int RankOffset = 0x8;

    /// <summary>The bytes read: from <see cref="Offset"/> to the last slot's end.</summary>
    public const int Length = LearnClassCall.SlotsOffset - Offset + LearnClassCall.SlotsLength;

    /// <summary>The current archetype's rank in <paramref name="unit"/>, read from <see cref="Offset"/>; null for a short
    /// read, an archetype in no used slot, or rank 0.</summary>
    public static int? Of(ReadOnlySpan<byte> unit)
    {
        if (unit.Length < Length)
        {
            return null;
        }
        var current = BinaryPrimitives.ReadUInt16LittleEndian(unit);
        var slots = unit[(LearnClassCall.SlotsOffset - Offset)..];
        for (var at = 0; at < LearnClassCall.SlotsLength; at += LearnClassCall.SlotSize)
        {
            if ((slots[at] & 1) != 0
                && BinaryPrimitives.ReadInt32LittleEndian(slots[(at + LearnClassCall.SlotClassOffset)..]) == current)
            {
                return slots[at + RankOffset] is > 0 and var rank ? rank : null;
            }
        }
        return null;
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
