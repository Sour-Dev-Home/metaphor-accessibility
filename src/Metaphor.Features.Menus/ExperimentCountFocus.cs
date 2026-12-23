using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks Special Experiments' how many to make (#2124): as it opens "How many to make", the item, the count
/// and what that many use, then each press's count, with the most that can be made ("How many to make, Mask, 1, uses 2
/// Twine", then "2, up to 5, uses 4 Twine"). Each line cuts off the last, and the same count says nothing more. A recipe
/// the game's table doesn't hold is left out with its items. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the press comes from the step hook (<c>ExperimentCountStep</c>),
/// as the cooking count's does. That the step also sends a cursor input as it opens is <c>[NEEDS VERIFICATION]</c>: if
/// it doesn't, the first press says the name. The screen opens in later chapters and no session has logged it, so the
/// feature is tested.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.SpecialExperiments)]
public sealed class ExperimentCountFocus : IScreenObserver, IExperimentCountObserver
{
    /// <summary>The step, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("How many to make", SpecialExperiments.CountClass);

    private readonly IAnnouncer announcer;
    private readonly Lock gate = new();
    private bool named;
    private int? last;

    public ExperimentCountFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>An item's name by its ID, or null.</summary>
    public Func<int, string?>? ItemName { get; init; }

    /// <summary>The recipes, or null until they load.</summary>
    public Func<ExperimentTable?>? Table { get; init; }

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
    public void Stepped(int recipe, int count, int most) => Say(recipe, count, most);

    private void Say(int? number, int? count, int? most)
    {
        var real = count is >= 1 and <= SpecialExperiments.Highest && (most is null || count <= most) ? count : null;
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
        var recipe = number is { } index ? Table?.Invoke()?.Of(index) : null;
        var upTo = real is not null && most is { } highest and <= SpecialExperiments.Highest
            ? string.Create(CultureInfo.InvariantCulture, $"up to {highest}") : null;
        var line = SpeechJoin.Parts([
            heading ? Screen.Name : null,
            heading && recipe is not null ? ItemName?.Invoke(recipe.Item) : null,
            real?.ToString(CultureInfo.InvariantCulture),
            upTo,
            real is { } many && recipe is not null ? NeededItemWords.Uses(recipe.Needs, ItemName, many) : null,
        ]);
        announcer.Announce(new Announcement(line, Interrupt: true) { Kind = SpeechKind.Navigation });
    }
}
