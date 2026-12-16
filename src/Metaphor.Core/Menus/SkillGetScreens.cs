using Metaphor.Core.Messages;

namespace Metaphor.Core.Menus;

/// <summary>Names the Archetype details skill list (#219), which reaches the menu cursor hook with no screen class: its
/// owner, <c>ResultClassDetail</c> after a battle, hands its three tab managers out through its own getter, not the
/// shared one the screen-class hook patches (docs/findings/result-class-detail-owner-static.md). The view fetches its
/// tab names (<c>MainMenu_Skill_06</c> first) and its rows' skill names before its first cursor, and a new tab's rows
/// before that tab's first; going back to a tab fetches nothing. So after the tab names, the next unclassed input of the
/// shared cursor class names its manager; then a manager already named, or a new one right after skill names were
/// fetched, is named too, until an input of any other screen. A view with one tab, as in chapter 1, fetches no tab names
/// (#1973): while <see cref="OneTab"/> is on, an unclassed input right after both <see cref="OpenLabel"/> and a skill
/// name is named as well. Every input is handed on to each of <c>inner</c>, in
/// order, named or not. Safe to call from several threads.</summary>
/// <remarks>The camp's details screens share the getter and, as far as is known, the fetches, so they are named too;
/// that they fetch the same labels is <c>[NEEDS VERIFICATION]</c>. Classes and labels on game build 548ddc95… (Steam
/// build 18330018), from the session of 2026-12-01 (docs/raw-sources/new-skill-view-message-log-2026-12-01.md).
/// The one-tab opening is from the session of 2026-12-15
/// (docs/findings/archetype-details-one-tab-and-change-confirm.md).</remarks>
public sealed class SkillGetScreens : ICursorObserver, ISerialResolveObserver
{
    /// <summary>The skill list's name. The mod's own: the list owner's class isn't read.</summary>
    public const string ScreenClass = "details:skills";

    /// <summary>The label of the first tab's name, which the view fetches as it opens.</summary>
    public const string FirstTabLabel = "MainMenu_Skill_06";

    /// <summary>The label every details view fetches as it opens, and a tab switch doesn't
    /// (docs/findings/archetype-details-open-and-tab-switch-logged.md).</summary>
    public const string OpenLabel = "System_Class_Detail";

    /// <summary><c>app::ui::ope::CursorManager</c>'s vtable as a module offset on build 548ddc95
    /// (docs/findings/difficulty-select-shared-cursor.md).</summary>
    public const long SharedCursorClass = 0x22045e8;

    // The flags a skill name is fetched with on this list, as on the camp list (#1104).
    private const int NameFlags = 9;

    private readonly MessageSerials serials;
    private readonly ICursorObserver[] inner;
    private readonly Lock gate = new();
    private readonly HashSet<long> named = [];
    private bool armed;
    private bool fresh;
    private bool opening;
    private long? current;

    public SkillGetScreens(MessageSerials serials, params ICursorObserver[] inner)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(inner);
        this.serials = serials;
        this.inner = inner;
    }

    /// <summary>Whether the list is named at all, read at each input: off, its inputs stay unnamed and the screens skip
    /// them, as before #219. On by default.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>Whether a view that fetches no tab names is named too (#1973), read at each input. Off by default.
    /// </summary>
    public Func<bool> OneTab { get; init; } = () => false;

    /// <summary>Takes each message the game fetched by serial: the first tab's name arms the next unclassed input, a
    /// skill name lets a new tab's manager be named, and the opening's label with a skill name a one-tab view's.
    /// </summary>
    public void Observe(SerialResolved resolve)
    {
        var label = serials.FindBySerial(resolve.Serial)?.Label;
        var tabs = label == FirstTabLabel;
        var opens = label == OpenLabel;
        var skill = resolve.Flags == NameFlags && serials.InFile(resolve.Serial, MessageSerials.SkillNames);
        if (!tabs && !skill && !opens)
        {
            return;
        }
        lock (gate)
        {
            armed |= tabs;
            fresh |= skill;
            opening |= opens;
        }
    }

    /// <summary>Whether a screen of <paramref name="screenClass"/> is still shown, by <paramref name="cursors"/>: for the
    /// skill list, whose class the cursor events never see, whether the manager named last was called recently.
    /// </summary>
    public bool CalledRecently(CursorEvents cursors, string screenClass)
    {
        ArgumentNullException.ThrowIfNull(cursors);
        if (screenClass != ScreenClass)
        {
            return cursors.CalledRecently(screenClass);
        }
        long? manager;
        lock (gate)
        {
            manager = current;
        }
        return manager is { } shown && cursors.ManagerCalledRecently(shown);
    }

    /// <summary>Hands <paramref name="input"/> on to each inner observer, named <see cref="ScreenClass"/> when it is the
    /// skill list's.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        lock (gate)
        {
            if (input.ScreenClass is null && input.ClassRva == SharedCursorClass && On()
                && (armed || named.Contains(input.Manager) || (fresh && (named.Count > 0 || (opening && OneTab())))))
            {
                named.Add(input.Manager);
                current = input.Manager;
                armed = false;
                input = input with { ScreenClass = ScreenClass };
            }
            else
            {
                named.Clear();
                current = null;
                armed &= input.ScreenClass is null;
            }
            fresh = false;
            opening = false;
        }
        foreach (var observer in inner)
        {
            observer.Observe(input);
        }
    }
}
