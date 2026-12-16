using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>An Archetype Tree node's own words, by its class ID or its ClassName serial: its name, place (#220) and
/// line as said (#1995), and its description (#933). A class ID is the ClassName position counted from 1
/// (docs/findings/class-id-is-class-name-position.md). Keeps nothing of what the tree focuses.</summary>
internal sealed class ArchetypeNodeNames(MessageSerials serials, TextCleaner cleaner)
{
    // An archetype's description, numbered from 1 by its ClassName position.
    private const string HelpPrefix = "Academy_Text_HELP_CLASS";

    // What the tree fetches for the name of an archetype it keeps secret (docs/findings/archetype-tree-unknown-static.md).
    private const string SystemFile = "message/system/System_Message.msg";
    private const string SecretLabel = "System_secret_ClassName";
    private const int SecretSerial = 1907;
    private static readonly string SecretHash = MessageLibrary.LabelHash(SecretLabel);

    // The heading over what unlocks such an archetype.
    private static readonly string UnlockHash = MessageLibrary.LabelHash("System_Academy_22");

    /// <summary>The message a requirement row shows for an archetype the tree doesn't name, "???", in a file
    /// <see cref="MessageSerials"/> doesn't keep (docs/findings/archetype-tree-unknown-static.md).</summary>
    public const int UnnamedNeed = 9276;

    /// <summary>Whether <paramref name="serial"/> is the message the tree shows in place of a secret archetype's name,
    /// by its label, or by its serial when the file isn't kept.</summary>
    public bool IsSecret(int serial) =>
        serials.FindBySerial(serial) is { } message ? message.Label == SecretLabel : serial == SecretSerial;

    /// <summary>The game's own word for an archetype the tree doesn't name, in the game's language (#2011); "Unknown"
    /// when the file isn't kept.</summary>
    public string Unknown =>
        (serials.FindByLabelHash(SystemFile, SecretHash) is { } serial ? serials.TextOf(serial, cleaner) : null) ?? "Unknown";

    /// <summary>The panel's own heading, then the follower and the rank that unlock the archetype (#2016): "Unlock
    /// Condition, &lt;follower&gt; rank &lt;n&gt;". A follower the panel names with no word, such as "???", is
    /// <see cref="Unknown"/>.</summary>
    public string UnlockLine(ArchetypeUnlock unlock)
    {
        var heading = serials.FindByLabelHash(SystemFile, UnlockHash) is { } serial ? serials.TextOf(serial, cleaner) : null;
        var follower = unlock.Follower.Any(char.IsLetterOrDigit) ? unlock.Follower : Unknown;
        return string.Create(CultureInfo.InvariantCulture, $"{heading ?? "Unlock Condition"}, {follower} rank {unlock.Rank}");
    }

    /// <summary>Class id <paramref name="id"/>'s ClassName serial, or null when the tree has no such class.</summary>
    public int? SerialOf(int id) => id is >= 1 and <= ArchetypeTreeLayout.MaxNodes
        ? serials.SerialAt(MessageSerials.ClassNames, id - 1)
        : null;

    /// <summary>The class ID of ClassName serial <paramref name="classSerial"/>, or null for another file's.</summary>
    public int? ClassIdOf(int classSerial) =>
        serials.InFile(classSerial, MessageSerials.ClassNames) && serials.SerialAt(MessageSerials.ClassNames, 0) is { } first
            ? classSerial - first + 1
            : null;

    /// <summary>"&lt;archetype&gt;, rank &lt;n&gt;", the rank the character whose unit's archetype slots
    /// (<paramref name="slots"/>, as <see cref="IUnitArchetypes"/> reads them) hold has earned in it, or "not studied"
    /// when no slot does; the name alone when the slots or the rank can't be read. Null for a serial that isn't a used
    /// archetype's.</summary>
    public string? Line(int classSerial, byte[]? slots) =>
        Of(classSerial) is { } node
            ? string.Join(", ", new[] { node.Name, Standing(ClassIdOf(classSerial), slots) }.OfType<string>())
            : null;

    private static string? Standing(int? classId, byte[]? slots)
    {
        if (classId is not { } id || slots is null || slots.Length < ArchetypeRank.Length)
        {
            return null;
        }
        return LearnClassCall.Known(slots.AsSpan(LearnClassCall.SlotsOffset - ArchetypeRank.Offset), id) == false
            ? "not studied"
            : ArchetypeRank.OfClass(slots, id) is { } rank
                ? string.Create(CultureInfo.InvariantCulture, $"rank {rank}")
                : null;
    }

    /// <summary>Class id <paramref name="id"/>'s name and place, line and rank in it, from its ClassName label; null when it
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
            ? new ArchetypeNodeName(name, place.Line, place.Rank)
            : null;
}
