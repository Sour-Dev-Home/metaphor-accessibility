using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says the shop's quantity step after each up or down press (#197): "3, total 360 money", interrupting the
/// last (<see cref="ShopRows.Quantity"/>). Its output is behind <see cref="MenusFeature.ShopValues"/>, which needs
/// the shop menu (<see cref="On"/>); safe to call from any game thread.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.ShopValues)]
public sealed class ShopQuantitySpeech : IShopQuantityObserver
{
    private readonly IAnnouncer announcer;

    /// <summary>Whether the shop menu is on; on by default.</summary>
    public Func<bool> On { get; init; } = () => true;

    public ShopQuantitySpeech(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    public void Stepped(int count, int unitPrice)
    {
        if (On() && ShopRows.Quantity(count, unitPrice) is { } line)
        {
            announcer.Announce(new Announcement(line, Interrupt: true));
        }
    }
}
