using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>What an archetype's details show beside its skills, as far as the mod can read it (#1973): the character's
/// rank in it and its affinities, "Rank 2, weak to Fire". Each is left out when unknown.</summary>
/// <remarks>The rank is the character's unit's slot for the class (<see cref="ArchetypeRank.OfClass"/>), the unit being
/// the one whose character goes by the name (<see cref="MemberRanks"/>); the affinities are the archetype tables'
/// (docs/findings/archetype-affinities-and-study-prerequisites-tables.md). The five stats shown are not read: the view
/// fetches their names only (docs/findings/archetype-details-one-tab-and-change-confirm.md).</remarks>
public sealed class ArchetypeDetailsFacts(
    MessageSerials serials, IArchetypeTables tables, IUnitArchetypes? units, Func<int, string?> nameOf)
{
    private readonly MemberRanks? members = units is null ? null : new MemberRanks(units, nameOf);

    /// <summary>The line for the archetype whose name is <paramref name="classSerial"/> and the character named
    /// <paramref name="member"/> (null for the protagonist), or null when nothing is known.</summary>
    public string? Of(int classSerial, string? member)
    {
        if (!serials.InFile(classSerial, MessageSerials.ClassNames)
            || serials.SerialAt(MessageSerials.ClassNames, 0) is not { } first)
        {
            return null;
        }
        // A class ID is its name's position from 1 (docs/findings/class-id-is-class-name-position.md).
        var classId = classSerial - first + 1;
        var unit = member is null ? MemberRanks.ProtagonistUnit : members?.UnitOf(member);
        var rank = unit is { } known && units?.Read(known) is { } slots && ArchetypeRank.OfClass(slots, classId) is { } level
            ? string.Create(CultureInfo.InvariantCulture, $"rank {level}")
            : null;
        var affinities = tables.Affinities(classId) is { } entries ? AffinityWords.Describe(entries) : null;
        var said = string.Join(", ", new[] { rank, affinities }.OfType<string>());
        return said.Length == 0 ? null : char.ToUpperInvariant(said[0]) + said[1..];
    }
}
