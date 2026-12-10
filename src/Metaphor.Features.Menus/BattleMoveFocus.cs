using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks battle's Move screen, <c>BTL_OrderMove</c>: on entering "Move" and the focus's position, then each
/// move's position, each cutting off the last. Its rows aren't named: what each row is wasn't found statically, so the
/// position alone is said rather than a guessed name. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) <c>BTL_OrderMove</c> keeps the shared cursor getter, so its cursor
/// reaches the mod under its own class; its layout's row code is empty in the analysed exe, and which screen opens it
/// is not traced (docs/findings/battle-class-change-and-order-move-static.md). That it is the party's order screen, and
/// what its rows show, are <c>[NEEDS VERIFICATION]</c> by eye; dev mode's cursor log names each row's index and count.
/// "Move" is the mod's word, from the class name; a game label found later replaces it.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.BattleMoveScreen)]
public sealed class BattleMoveFocus : IScreenObserver
{
    /// <summary>Battle's Move screen, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Move", "BTL_OrderMove@ope@ui@app", OutsideMenus: true);

    private readonly IAnnouncer announcer;

    public BattleMoveFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>Speaks the focus when the screen is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var position = ListFocus.Position(change);
        announcer.Announce(new Announcement(
            change.Change == ScreenChange.Entered ? ListFocus.Headed(Screen.Name, position) : position, Interrupt: true)
        {
            Kind = SpeechKind.Navigation,
        });
    }
}
