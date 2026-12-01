using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says "New archetype for Strohl: Warrior", queued, when a member gains an archetype (#625; the wording is
/// the maintainer's "New archetype: &lt;name&gt;", 2026-11-22, with the member added). The class ID is the class's
/// position in <see cref="MessageSerials.ClassNames"/> counted from 1; a class without a spoken name, or a member
/// without one, is left out of the line. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the ID-to-name mapping is from the 2026-12-01 Debug session, where
/// all seven party members' current class IDs plus 1081 were the seven class serials the party menu fetched
/// (docs/findings/class-id-is-class-name-position.md). That the learn function fires for the story's awakenings, and
/// what the game says itself then, is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.NewArchetype)]
public sealed class NewArchetypeNotice(
    MessageSerials serials, TextCleaner cleaner, IAnnouncer announcer, Func<int, string?> nameOf)
    : IArchetypeLearnObserver
{
    /// <summary>Whether it is on (<see cref="MenusFeature.NewArchetype"/>); on when unset.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <inheritdoc/>
    public void Learned(int member, int classId)
    {
        if (!On())
        {
            return;
        }
        var line = nameOf(member) is { } who ? "New archetype for " + who : "New archetype";
        if (serials.SerialAt(MessageSerials.ClassNames, classId - 1) is { } serial
            && ClassNames.Text(serials, serial, cleaner) is { } name)
        {
            line += ": " + name;
        }
        announcer.Announce(new Announcement(line, Interrupt: false));
    }
}
