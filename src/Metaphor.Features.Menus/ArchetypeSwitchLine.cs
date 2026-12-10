using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says the archetype an open details view switches to: after the view's opening, each time it fetches its tab
/// names and then another archetype's name than the one shown, that name. The opening's own archetype is
/// <see cref="NewSkillFocus"/>'s to say, and a tab switch that fetches the same archetype again says nothing. Safe to
/// call from several threads.</summary>
/// <remarks>For battle's archetype change, <c>BTL_ClassChange</c>, which on build 548ddc95 is the camp's details view
/// with an archetype of its own at <c>+0x1858</c> (docs/findings/battle-class-change-and-order-move-static.md): a view
/// opens with <c>System_Class_Detail</c>, then the tab names and the archetype's name (flags 9), and a camp tab switch
/// fetches the tab names and the same archetype again (docs/findings/archetype-details-open-and-tab-switch-logged.md).
/// That battle's switch to another archetype fetches the same way is <c>[NEEDS VERIFICATION]</c> by ear, as are its
/// rank and the HP and MP it would change, which no known fetch carries.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.ArchetypeSwitch)]
public sealed class ArchetypeSwitchLine : ISerialResolveObserver, ICursorObserver
{
    private const string OpenLabel = "System_Class_Detail";

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Lock gate = new();
    private bool open;
    private bool awaiting;
    private int? shown;

    public ArchetypeSwitchLine(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
    }

    /// <summary>Follows the view's opening, its tab names and the archetype fetched after them.</summary>
    public void Observe(SerialResolved resolve)
    {
        var label = serials.FindBySerial(resolve.Serial)?.Label;
        int? switched = null;
        lock (gate)
        {
            if (label == OpenLabel)
            {
                open = true;
                awaiting = false;
                shown = null;
            }
            else if (label == SkillGetScreens.FirstTabLabel)
            {
                awaiting = open;
            }
            else if (awaiting && resolve.Flags == SkillFocus.NameFlags
                     && serials.InFile(resolve.Serial, MessageSerials.ClassNames))
            {
                awaiting = false;
                if (shown is not null && shown != resolve.Serial)
                {
                    switched = resolve.Serial;
                }
                shown = resolve.Serial;
            }
        }
        if (switched is { } serial && serials.TextOf(serial, cleaner) is { Length: > 0 } name)
        {
            announcer.Announce(new Announcement(name, Interrupt: true));
        }
    }

    /// <summary>A cursor on any screen but the details view's closes it.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.ScreenClass is not null && CursorScreens.IdOf(input.ScreenClass) != CursorScreenId.SkillGet)
        {
            lock (gate)
            {
                open = false;
                awaiting = false;
                shown = null;
            }
        }
    }
}
