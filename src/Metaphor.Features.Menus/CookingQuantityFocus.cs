using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the cooking quantity step (#2124): as it opens "How many to cook", the dish, the count and what that
/// many use, then each press's count, with the most that can be made ("How many to cook, Stew, 1, uses 2 Flour", then
/// "2, up to 5, uses 4 Flour"). Each line cuts off the last, and the same count says nothing more. A dish the game's
/// table doesn't hold is left out with its ingredients. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the press comes from the step hook (<c>CookingCountStep</c>), as
/// the shop's does. That the step also sends a cursor input as it opens is <c>[NEEDS VERIFICATION]</c>: if it doesn't,
/// the first press says the name. No session has logged it, so the feature is tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.CookingQuantity)]
public sealed class CookingQuantityFocus : IScreenObserver, ICookingQuantityObserver
{
    /// <summary>The step, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("How many to cook", CookingQuantity.ScreenClass);

    private readonly IAnnouncer announcer;
    private readonly Lock gate = new();
    private bool named;
    private int? last;

    public CookingQuantityFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>An item's name by its ID, or null.</summary>
    public Func<int, string?>? ItemName { get; init; }

    /// <summary>The dishes, or null until they load.</summary>
    public Func<DishTable?>? Dishes { get; init; }

    /// <summary>Speaks the step as it opens, or its count changing; any other screen ends it.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change is ScreenChange.Left or ScreenChange.Entered)
        {
            lock (gate)
            {
                named = false;
                last = null;
            }
        }
        if (change.Screen == Screen && change.Change != ScreenChange.Left)
        {
            Say(change.RowItemId, change.Shown, most: null);
        }
    }

    /// <inheritdoc/>
    public void Stepped(int dish, int count, int most) => Say(dish, count, most);

    private void Say(int? dishId, int? count, int? most)
    {
        var real = count is >= 1 and <= CookingQuantity.Highest && (most is null || count <= most) ? count : null;
        bool heading;
        lock (gate)
        {
            heading = !named;
            // A count the step can't have is a misread: the name alone as it opens, else nothing.
            if (!heading && (real is null || real == last))
            {
                return;
            }
            named = true;
            last = real;
        }
        var dish = dishId is { } id ? Dishes?.Invoke()?.Of(id) : null;
        var upTo = real is not null && most is { } highest and <= CookingQuantity.Highest
            ? string.Create(CultureInfo.InvariantCulture, $"up to {highest}") : null;
        var line = SpeechJoin.Parts([
            heading ? Screen.Name : null,
            heading && dish is not null ? ItemName?.Invoke(dish.Item) : null,
            real?.ToString(CultureInfo.InvariantCulture),
            upTo,
            real is { } many && dish is not null ? NeededItemWords.Uses(dish.Uses, ItemName, many) : null,
        ]);
        announcer.Announce(new Announcement(line, Interrupt: true) { Kind = SpeechKind.Navigation });
    }
}
