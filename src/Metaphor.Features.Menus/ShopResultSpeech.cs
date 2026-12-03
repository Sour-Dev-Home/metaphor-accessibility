using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says a shop purchase's or sale's result (#197): "Total 360 money, 1140 money left". The money is taken as
/// the confirm box (<see cref="ShopFocus.Confirm"/>) opens and again at the next input of the shop's list, quantity box
/// or top menu; a change between the two is the result, and none (a cancel) says nothing. Queued, not interrupting, and
/// observed after <see cref="ShopFocus"/>, so it follows the row the list says (which interrupts). Its output is behind <see cref="MenusFeature.ShopValues"/>, which needs the shop menu
/// (<see cref="On"/>); safe to call from any game thread.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): money is the game data block's <c>int</c> at <c>+0x22c58</c>
/// (docs/findings/money-follower-rank-and-shop-static.md). That the money has changed by the next shop input after a confirm, and that such an input comes without a press,
/// is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.ShopValues)]
public sealed class ShopResultSpeech : ICursorObserver
{
    private static readonly string ConfirmClass = ShopFocus.Confirm.ScreenClass;

    private readonly IAnnouncer announcer;
    private readonly Func<int?> money;
    private readonly Lock gate = new();
    private int? before;

    /// <summary>Whether the shop menu is on; on by default.</summary>
    public Func<bool> On { get; init; } = () => true;

    public ShopResultSpeech(IAnnouncer announcer, Func<int?> money)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(money);
        this.announcer = announcer;
        this.money = money;
    }

    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.ScreenClass is not { } screenClass
            || !(screenClass == ConfirmClass || screenClass == ShopFocus.List.ScreenClass
                || screenClass == ShopFocus.Top.ScreenClass || screenClass == ShopRows.QuantityClass))
        {
            return;
        }
        string? line = null;
        lock (gate)
        {
            if (screenClass == ConfirmClass)
            {
                before ??= money();
                return;
            }
            if (before is { } start && money() is { } now)
            {
                line = ShopRows.Result(start, now);
            }
            before = null;
        }
        if (line is not null && On())
        {
            announcer.Announce(new Announcement(line, Interrupt: false));
        }
    }
}
