using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>The words a list of one character's archetypes says for a row (#1917): the archetype's name, the
/// character's rank in it and "current" on the one worn, each left out when unknown. Shared by the Equipment menu's
/// archetype list and the Item menu's archetype pick, whose rows are class IDs and whose owner holds the character.
/// </summary>
/// <remarks>A class ID's name is its <c>ClassName.msg</c> position counted from 1
/// (docs/findings/class-id-is-class-name-position.md), and its rank the character's unit's slot for it, unit n being
/// character n (<see cref="MemberRanks"/>).</remarks>
internal sealed class ArchetypeRowWords(MessageSerials serials, TextCleaner cleaner)
{
    /// <summary>The row's words for <paramref name="classId"/> on <paramref name="character"/>'s list (null when
    /// unknown), from <paramref name="units"/> (null when there is no reader): name, rank, "current", each null when not
    /// known.</summary>
    public string?[] Of(IUnitArchetypes? units, int? character, int classId)
    {
        var slots = character is { } unit && units is not null && unit >= 1 && unit <= units.LastUnit
            ? units.Read(unit)
            : null;
        return [NameOf(classId), RankOf(slots, classId), CurrentOf(slots, classId)];
    }

    private string? NameOf(int classId) =>
        classId > 0 && serials.SerialAt(MessageSerials.ClassNames, classId - 1) is { } serial
            ? ClassNames.Text(serials, serial, cleaner)
            : null;

    private static string? RankOf(byte[]? slots, int classId) =>
        slots is not null && ArchetypeRank.OfClass(slots, classId) is { } rank
            ? string.Create(CultureInfo.InvariantCulture, $"rank {rank}")
            : null;

    private static string? CurrentOf(byte[]? slots, int classId) =>
        slots is not null && ArchetypeRank.Current(slots) is { } worn && worn.Archetype == classId ? "current" : null;
}
