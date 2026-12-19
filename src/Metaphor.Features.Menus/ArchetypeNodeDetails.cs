using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>Composes the Archetype Tree's details line for <see cref="ArchetypeTreeFocus.Details"/> (#933, #2016): the
/// description or unlock condition, the study state, the archetypes the focused one needs with their ranks, its MAG
/// cost and its affinities. It reads nothing itself; the focus hands it the state it took under its lock.</summary>
internal sealed class ArchetypeNodeDetails(MessageSerials serials, TextCleaner cleaner, ArchetypeNodeNames names)
{
    /// <summary>The line for the focused node, or null when nothing is known for it. <paramref name="describe"/> and
    /// <paramref name="shownTables"/> are read as the line is composed, as the focus's settings are.</summary>
    internal string? Line(
        int focused, int? state, int[] needed, (int Id, int Mag)? shown, ArchetypeUnlock? condition,
        IArchetypeTreeShown? tree, Func<bool>? describe, Func<IArchetypeTables?> shownTables)
    {
        bool IsUnnamed(int id) => tree?.IsUnnamed(id) == true;
        // An Unknown node's fetch doesn't say which it is: the one under the cursor now, if the tree doesn't name that.
        var classId = !names.IsSecret(focused) ? names.ClassIdOf(focused)
            : tree?.Focused is { } under && IsUnnamed(under) ? under : null;
        var secret = names.IsSecret(focused) || (classId is { } which && IsUnnamed(which));
        var description = !secret && describe?.Invoke() == true ? names.Description(focused) : null;
        var tables = shownTables();
        var studied = state is { } known && serials.FindBySerial(known)?.Label == ArchetypeTreeFocus.StudiedLabel;
        // Every archetype the record needs, from the table, when it names them all; else the ones the tree fetched.
        var listed = !studied && classId is { } own && tables is not null
            ? tables.Prerequisites(own).Select(need => IsUnnamed(need.ClassId) ? names.Unknown : Needed(need)).ToArray()
            : [];
        // The panel shows a studied archetype no condition, so what it was last filled with is another one's.
        var unlocks = !studied && condition is not null ? names.UnlockLine(condition) : null;
        string?[] parts = [description, unlocks, state is { } study ? serials.TextOf(study, cleaner) : null,
            .. listed.Length > 0 && listed.All(name => name is not null)
                ? listed
                : studied ? [] : needed.Select(serial => Needed(tables, classId, serial)),
            studied || classId is not { } costly || tables is null ? null : Cost(tables, costly, shown),
            !secret && classId is { } id && tables?.Affinities(id) is { } affinities ? AffinityWords.Describe(affinities) : null];
        var said = SpeechJoin.Parts(parts);
        return said.Length > 0 ? said : null;
    }

    // A needed archetype's name, with the rank studying the focused one needs of it when the tables give it (#933).
    private string? Needed(IArchetypeTables? tables, int? classId, int neededSerial)
    {
        if (neededSerial == ArchetypeNodeNames.UnnamedNeed)
        {
            return names.Unknown;
        }
        var name = ClassNames.Text(serials, neededSerial, cleaner);
        return name is not null && classId is { } id && names.ClassIdOf(neededSerial) is { } needed
            && tables?.NeededRank(id, needed) is { } rank
                ? string.Create(CultureInfo.InvariantCulture, $"{name} rank {rank}")
                : name;
    }

    // A needed archetype from the study table as "<name> rank <n>", or null when it has no name (#933).
    private string? Needed(ArchetypePrerequisite need) =>
        names.SerialOf(need.ClassId) is { } serial && ClassNames.Text(serials, serial, cleaner) is { } name
            ? string.Create(CultureInfo.InvariantCulture, $"{name} rank {need.Rank}")
            : null;

    // The MAG studying class classId costs: the game's own figure, discounts included, when it gave one for this
    // archetype; else the table's, said as before discounts, since a follower's ability can lower it (#933).
    private static string? Cost(IArchetypeTables tables, int classId, (int Id, int Mag)? shown)
    {
        if (shown is { } game && game.Id == classId)
        {
            return game.Mag > 0 ? string.Create(CultureInfo.InvariantCulture, $"{game.Mag} MAG") : null;
        }
        return tables.StudyCost(classId) is { } cost
            ? string.Create(CultureInfo.InvariantCulture, $"{cost} MAG before discounts")
            : null;
    }
}
