using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Akademeia's Special Experiments screens (#2124), each naming itself as it opens, each move
/// cutting off the last: the top menu ("Special Experiments, Masks, 1 of 2"); a recipe list, with the item, "can't be
/// made now" when it can't, and the items used ("Masks to make, Mask, uses 2 Twine, 1 Paste, 1 of 12"); and its confirm
/// ("Make this mask?, 1 of 2"). A part that isn't known is left out, and a value that doesn't fit the game's table leaves
/// the position alone. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the rows are read where <see cref="SpecialExperiments"/> says, and
/// the item and its cost are the game's table's (<see cref="ExperimentTable"/>). The screens open in later chapters and
/// no session has logged them, so all of it, and which confirm row is yes, is <c>[NEEDS VERIFICATION]</c>: the feature
/// is tested. How many to make (<c>AcademiaPurchaseNumSelectChoicePersona</c>) isn't said.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.SpecialExperiments)]
public sealed class SpecialExperimentsFocus : IScreenObserver
{
    /// <summary>What a recipe that can't be made says after its item.</summary>
    public const string CannotMake = "can't be made now";

    /// <summary>What an empty list says after its name.</summary>
    public const string Empty = "nothing to make";

    /// <summary>The top menu.</summary>
    public static Screen Top { get; } = new("Special Experiments", SpecialExperiments.TopClass);

    /// <summary>The mask recipes.</summary>
    public static Screen Masks { get; } = new("Masks to make", SpecialExperiments.MaskClass);

    /// <summary>The vessel recipes.</summary>
    public static Screen Vessels { get; } = new("Vessels to make", SpecialExperiments.VesselClass);

    /// <summary>The mask list's confirm.</summary>
    public static Screen MaskConfirm { get; } = new("Make this mask?", SpecialExperiments.MaskConfirmClass);

    /// <summary>The vessel list's confirm.</summary>
    public static Screen VesselConfirm { get; } = new("Make this vessel?", SpecialExperiments.VesselConfirmClass);

    /// <summary>The five.</summary>
    public static IReadOnlyList<Screen> Screens { get; } = [Top, Masks, Vessels, MaskConfirm, VesselConfirm];

    private readonly IAnnouncer announcer;

    public SpecialExperimentsFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>An item's name by its ID, or null.</summary>
    public Func<int, string?>? ItemName { get; init; }

    /// <summary>The recipes, or null until they load.</summary>
    public Func<ExperimentTable?>? Table { get; init; }

    /// <summary>Speaks the focus when one of the screens is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen is not { } screen || !Screens.Contains(screen) || change.Change == ScreenChange.Left
            || change.Index < 0)
        {
            return;
        }
        var list = screen == Masks || screen == Vessels;
        if (list && change.Count == 0)
        {
            announcer.Announce(new Announcement($"{screen.Name}, {Empty}", Interrupt: true));
            return;
        }
        var row = screen == Top ? change.Positioned(Entry(change.RowId))
            : list ? Recipe(change)
            : change.Positioned();
        var heading = change.Change == ScreenChange.Entered ? $"{screen.Name}, " : "";
        announcer.Announce(new Announcement(heading + row, Interrupt: true));
    }

    private static string? Entry(int? entry) => entry switch
    {
        SpecialExperiments.MaskEntry => "Masks",
        SpecialExperiments.VesselEntry => "Vessels",
        _ => null,
    };

    private string Recipe(ScreenEvent change)
    {
        // With no recipe to check it against, the row may be a misread: the position alone.
        if (change.RowId is not { } number || Table?.Invoke()?.Of(number) is not { } recipe)
        {
            return change.Position();
        }
        // The flag is one byte; anything but 0 or 1 in it says nothing.
        var cannot = (change.RowItemId & 0xff) == 0 ? CannotMake : null;
        return change.Positioned(ItemName?.Invoke(recipe.Item), cannot, NeededItemWords.Uses(recipe.Needs, ItemName));
    }
}
