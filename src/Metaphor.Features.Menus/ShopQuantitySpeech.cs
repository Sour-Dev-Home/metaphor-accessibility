using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says the shop's quantity step (#197): "3, total 360 money" when the box opens, from its owner's count and unit
/// price on the screen's first cursor input (<see cref="ShopRows.QuantityClass"/>), then after each up or down press
/// (<see cref="ShopRows.Quantity"/>), interrupting the last. A line is said only when the count or the unit price
/// differs from the last said, so a press held at the minimum or the step hook firing again says nothing more. Every box
/// reuses one owner object (log 2026-12-01e), so each open resets that filter: the shop list or confirm box taking
/// focus (the signal the code already sees between boxes), or a gap over 1 s with no quantity record (the step hook
/// fires on open without presses), or another manager. Its output is behind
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
    private DateTimeOffset? lastRecord;

    private const string ConfirmClass = "ItemShopConfirmChoice@ope@ui@app";
    private static readonly TimeSpan OpenGap = TimeSpan.FromSeconds(1);

    /// <summary>The clock for the gap between quantity records.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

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
        if (input.ScreenClass is ShopRows.ScreenClass or ConfirmClass)
        {
            Reset();
        }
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

    private void Reset()
    {
        lock (gate)
        {
            last = null;
        }
    }

    private void Say(int count, int unitPrice)
    {
        if (ShopRows.Quantity(count, unitPrice) is not { } line)
        {
            return;
        }
        lock (gate)
        {
            var now = Clock.GetUtcNow();
            var gapped = lastRecord is { } previous && now - previous > OpenGap;
            lastRecord = now;
            if (gapped)
            {
                last = null;
            }
            if (last == (count, unitPrice))
            {
                return;
            }
            last = (count, unitPrice);
        }
        announcer.Announce(new Announcement(line, Interrupt: true) { Kind = SpeechKind.Navigation });
    }
}
