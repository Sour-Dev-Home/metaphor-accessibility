using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Equipment menu's archetype list (#1917's census): on entering, "Change archetype", then each row's
/// archetype name, the character's rank in it, "current" on the one worn, and its position, each cutting off the last.
/// Off (<paramref name="on"/>), the screen's name and positions only. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 the list is <c>EquipMenuClassChange</c>; its rows hold class IDs and its owner the
/// character, read by the cursor hook as the row's number and the shown value (<see cref="EquipArchetypeRows"/>), from
/// static reading only, <c>[NEEDS VERIFICATION]</c> live (docs/findings/equipment-archetype-list-rows-static.md). A
/// class ID's name is its <c>ClassName.msg</c> position counted from 1 (docs/findings/class-id-is-class-name-position.md),
/// and its rank the character's unit's slot for it, unit n being character n (<see cref="MemberRanks"/>). What else the
/// list's panel shows for the focused archetype (HP, MP, stats or skills against the worn one) is
/// <c>[NEEDS VERIFICATION]</c>, so it isn't said.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.EquipmentArchetypes)]
public sealed class EquipArchetypeFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
    : IScreenObserver
{
    /// <summary>The archetype list, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Change archetype", EquipArchetypeRows.ScreenClass);

    /// <summary>A unit's archetype slots, or null when there is no reader. None, when not set.</summary>
    public IUnitArchetypes? Units { get; init; }

    /// <summary>Speaks the row on entering the list or moving its focus.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change is ScreenChange.Left or ScreenChange.ValueChanged
            || change.Index < 0)
        {
            return;
        }
        var row = on() && change.RowId is { } classId
            ? change.Positioned(NameOf(classId), RankOf(change.Shown, classId), CurrentOf(change.Shown, classId))
            : change.Positioned();
        var line = change.Change == ScreenChange.Entered ? $"{Screen.Name}, {row}" : row;
        announcer.Announce(new Announcement(line, Interrupt: true));
    }

    private string? NameOf(int classId) =>
        classId > 0 && serials.SerialAt(MessageSerials.ClassNames, classId - 1) is { } serial
            ? ClassNames.Text(serials, serial, cleaner)
            : null;

    private string? RankOf(int? character, int classId) =>
        Slots(character) is { } unit && ArchetypeRank.OfClass(unit, classId) is { } rank
            ? string.Create(CultureInfo.InvariantCulture, $"rank {rank}")
            : null;

    private string? CurrentOf(int? character, int classId) =>
        Slots(character) is { } unit && ArchetypeRank.Current(unit) is { } worn && worn.Archetype == classId
            ? "current"
            : null;

    // The character's unit's slots: unit n is character n.
    private byte[]? Slots(int? character) =>
        character is { } unit && Units is { } units && unit >= 1 && unit <= units.LastUnit ? units.Read(unit) : null;
}
