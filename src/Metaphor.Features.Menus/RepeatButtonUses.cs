using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>The screens where the repeat's default pad button, X, is the game's own button (#1761), so the repeat leaves
/// them out: its line would talk over what the press opens. Told by each screen's guide set, the game's table of the
/// buttons a screen takes.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018), the sets and their X rows are in
/// docs/findings/guide-set-by-screen-class-static.md: Party (Tactics), Status (Royal Virtues), Equipment's members
/// (Change Party) and slots (Strongest), and the shop's list while selling (Select). The player may have bound another
/// button there or for the repeat; the screens are left out all the same.</remarks>
public static class RepeatButtonUses
{
    private static readonly HashSet<string> Taken = new(StringComparer.Ordinal)
    {
        PartyFocus.Party.ScreenClass,
        PartyFocus.Status.ScreenClass,
        EquipmentFocus.Characters.ScreenClass,
        EquipmentFocus.Slots.ScreenClass,
    };

    /// <summary>Whether X is the game's on the screen <paramref name="screenClass"/>; <paramref name="selling"/> says
    /// whether the shop's list is a Sell list.</summary>
    public static bool IsTaken(string screenClass, bool selling) =>
        Taken.Contains(screenClass)
        || (selling && string.Equals(screenClass, ShopRows.ScreenClass, StringComparison.Ordinal));
}
