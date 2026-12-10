using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Item menu's archetype pick (#1917's census), the list an item opens after its character to choose
/// one of their archetypes: on entering, "Choose archetype", then each row's archetype name, the character's rank in it,
/// "current" on the one worn, and its position, each cutting off the last. Off (<paramref name="on"/>), the screen's
/// name and positions only. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the pick is <c>ItemMenuClassSelectChoice</c>; its rows are class IDs
/// and its owner holds the character, read by the cursor hook as the row's number and the shown value
/// (<see cref="ChoiceIdRows.ItemArchetypes"/>), from static reading only, <c>[NEEDS VERIFICATION]</c> live, as is which
/// items open it (docs/findings/item-menu-archetype-pick-rows-static.md). The words are the Equipment archetype list's
/// (<see cref="ArchetypeRowWords"/>).</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.ItemArchetypes)]
public sealed class ItemArchetypeFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
    : IScreenObserver
{
    private readonly ArchetypeRowWords words = new(serials, cleaner);

    /// <summary>The pick, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Choose archetype", ChoiceIdRows.ItemArchetypes.ScreenClass);

    /// <summary>A unit's archetype slots, or null when there is no reader. None, when not set.</summary>
    public IUnitArchetypes? Units { get; init; }

    /// <summary>Speaks the row on entering the pick or moving its focus.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change is ScreenChange.Left or ScreenChange.ValueChanged
            || change.Index < 0)
        {
            return;
        }
        var row = on() && change.RowId is { } classId
            ? change.Positioned(words.Of(Units, change.Shown, classId))
            : change.Positioned();
        var line = change.Change == ScreenChange.Entered ? $"{Screen.Name}, {row}" : row;
        announcer.Announce(new Announcement(line, Interrupt: true));
    }
}
