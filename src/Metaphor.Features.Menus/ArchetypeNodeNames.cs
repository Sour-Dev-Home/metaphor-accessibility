using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>An Archetype Tree node's own words, by its class ID or its ClassName serial: its name, line and rank (#220)
/// and its description (#933). A class ID is the ClassName position counted from 1
/// (docs/findings/class-id-is-class-name-position.md). Keeps nothing of what the tree focuses.</summary>
internal sealed class ArchetypeNodeNames(MessageSerials serials, TextCleaner cleaner)
{
    // An archetype's description, numbered from 1 by its ClassName position.
    private const string HelpPrefix = "Academy_Text_HELP_CLASS";

    // The archetype lines' first serial, ATCategoryName_01 (docs/findings/equipment-character-archetype-serials-static.md):
    // line n is the serial before it plus n, checked against its label.
    private const int LinesBeforeFirst = 9440;

    /// <summary>Class id <paramref name="id"/>'s ClassName serial, or null when the tree has no such class.</summary>
    public int? SerialOf(int id) => id is >= 1 and <= ArchetypeTreeLayout.MaxNodes
        ? serials.SerialAt(MessageSerials.ClassNames, id - 1)
        : null;

    /// <summary>The class ID of ClassName serial <paramref name="classSerial"/>, or null for another file's.</summary>
    public int? ClassIdOf(int classSerial) =>
        serials.InFile(classSerial, MessageSerials.ClassNames) && serials.SerialAt(MessageSerials.ClassNames, 0) is { } first
            ? classSerial - first + 1
            : null;

    /// <summary>"&lt;archetype&gt;, &lt;line&gt;, rank &lt;n&gt;", or null for a serial that isn't a used archetype's.
    /// </summary>
    public string? Line(int classSerial) =>
        Of(classSerial) is { } node
            ? string.Join(", ", new[] { node.Name, node.LineName, $"rank {node.Rank}" }.OfType<string>())
            : null;

    /// <summary>Class id <paramref name="id"/>'s name, line and rank in its line, from its ClassName label; null when it
    /// isn't a used archetype.</summary>
    public ArchetypeNodeName? Name(int id) => SerialOf(id) is { } serial ? Of(serial) : null;

    /// <summary>The archetype's description: the help message at its ClassName position, which the tree looks up by that
    /// position (docs/findings/archetype-description-serials-static.md); null when the file isn't kept, the label isn't
    /// that position's or the slot is unused.</summary>
    public string? Description(int classSerial)
    {
        if (serials.SerialAt(MessageSerials.ClassNames, 0) is not { } first
            || serials.SerialAt(MessageSerials.ArchetypeHelp, classSerial - first) is not { } help
            || serials.FindBySerial(help)?.Label != FormattableString.Invariant($"{HelpPrefix}{classSerial - first + 1:00}"))
        {
            return null;
        }
        return serials.TextOf(help, cleaner) is { } text && !text.StartsWith('@') ? text : null;
    }

    private ArchetypeNodeName? Of(int classSerial) =>
        ClassNames.Place(serials, classSerial) is { } place && ClassNames.Text(serials, classSerial, cleaner) is { } name
            ? new ArchetypeNodeName(name, place.Line, LineText(place.Line), place.Rank)
            : null;

    // Line n's name, ATCategoryName_n, checked against its label.
    private string? LineText(int line)
    {
        var lineSerial = LinesBeforeFirst + line;
        return ClassNames.Line(serials, lineSerial) == line ? serials.TextOf(lineSerial, cleaner) : null;
    }
}
