using Metaphor.Core.Input;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>The menu screens where the repeat's default pad button, X, is the game's own button (#1761), and whether a
/// press of the repeat binding is one the game acts on there: then the repeat says nothing, so it never talks over what
/// the press opens. Told by each screen's guide set, the game's table of the actions a screen takes, and the player's
/// own bindings, the game's (<see cref="BoundKeys"/>) and the repeat's: R, or a pad button the screen doesn't take,
/// still repeats.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018), the sets and their actions are in
/// docs/findings/guide-set-by-screen-class-static.md, and the default keys in
/// docs/raw-sources/action-default-keys-by-log-2026-12-01c.md. That a screen hears no button outside its set is
/// <c>[NEEDS VERIFICATION]</c>. Action 94, in most sets with no words, has no known binding and is left out.</remarks>
public static class RepeatButtonUses
{
    private static readonly GameAction Next = new(8, 0x33);
    private static readonly GameAction Previous = new(9, 0x31);
    private static readonly GameAction Details = new(11, 0x46);
    // Change Party, Strongest, Select and Jump to Map, by the screen.
    private static readonly GameAction Act = new(16, 0x48);
    private static readonly GameAction OpenTactics = new(17, 0x48);
    private static readonly GameAction PartyDisplay = new(40, 0x46);

    private static readonly GameAction[] SellList =
        [GameActions.Confirm, GameActions.Cancel, Next, Previous, Act, PartyDisplay];

    private static readonly Dictionary<string, GameAction[]> Taken = new(StringComparer.Ordinal)
    {
        [PartyFocus.Party.ScreenClass] =
            [GameActions.Confirm, GameActions.Cancel, Next, Previous, Details, OpenTactics],
        [PartyFocus.Status.ScreenClass] =
            [GameActions.Confirm, GameActions.Cancel, Next, Previous, Details, GameActions.RoyalVirtues],
        [EquipmentFocus.Characters.ScreenClass] =
            [GameActions.Confirm, GameActions.Cancel, Next, Previous, Details, Act],
        [EquipmentFocus.Slots.ScreenClass] = [GameActions.Confirm, GameActions.Cancel, Next, Previous, Details, Act],
        [QuestFocus.Detail.ScreenClass] =
            [GameActions.Confirm, GameActions.Cancel, Act, GameActions.TravellersVoices],
    };

    /// <summary>Whether <paramref name="press"/> is the game's on the screen <paramref name="screenClass"/>, by the
    /// bindings in <paramref name="game"/>: the same key, or a pad button they share. <paramref name="selling"/> says
    /// whether the shop's list is a Sell list. False on a screen not listed here.</summary>
    public static bool IsTaken(string screenClass, RepeatPress press, bool selling, BoundKeys game)
    {
        ArgumentNullException.ThrowIfNull(game);
        var actions = selling && string.Equals(screenClass, ShopRows.ScreenClass, StringComparison.Ordinal)
            ? SellList
            : Taken.GetValueOrDefault(screenClass) ?? [];
        return actions.Any(action => press.Keyboard
            ? game.Key(action) == press.Binding
            : (game.Pad(action) & press.Binding) != 0);
    }
}
