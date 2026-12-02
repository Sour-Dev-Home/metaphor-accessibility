using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says the shop's quantity step (#197): "3, total 360 money" when the box opens, from its owner's count and unit
/// price on the screen's first cursor input (<see cref="ShopRows.QuantityClass"/>), then after each up or down press
/// (<see cref="ShopRows.Quantity"/>), interrupting the last. A line is said only when the count or the unit price
/// differs from the last said, so a press held at the minimum or the step hook firing again says nothing more; a box
/// opened afresh (another manager) says its starting line even at the same values. Its output is behind
/// <see cref="MenusFeature.ShopValues"/>, which needs the shop menu (<see cref="On"/>); safe to call from any game thread.
/// </summary>
/// <remarks>That the screen's cursor input arrives on opening, so the starting line is said, is
/// <c>[NEEDS VERIFICATION]</c> by ear (no session log holds one for this class).</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.ShopValues)]
public sealed class ShopQuantitySpeech : IShopQuantityObserver, ICursorObserver
{
    private readonly IAnnouncer announcer;
    private readonly Lock gate = new();
    private (int Count, int UnitPrice)? last;
    private long? manager;

    /// <summary>Whether the shop menu is on; on by default.</summary>
    public Func<bool> On { get; init; } = () => true;

    public ShopQuantitySpeech(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    public void Stepped(int count, int unitPrice)
    {
        if (On())
        {
            Say(count, unitPrice);
        }
    }

    /// <summary>Says the starting count and total when the box opens: the first input of a manager not seen before.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.ScreenClass != ShopRows.QuantityClass || input.Quantity is not { } quantity || !On())
        {
            return;
        }
        lock (gate)
        {
            if (manager != input.Manager)
            {
                manager = input.Manager;
                last = null;
            }
        }
        Say(quantity.Count, quantity.UnitPrice);
    }

    private void Say(int count, int unitPrice)
    {
        if (ShopRows.Quantity(count, unitPrice) is not { } line)
        {
            return;
        }
        lock (gate)
        {
            if (last == (count, unitPrice))
            {
                return;
            }
            last = (count, unitPrice);
        }
        announcer.Announce(new Announcement(line, Interrupt: true));
    }
}
