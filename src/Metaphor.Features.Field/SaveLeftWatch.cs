using Metaphor.Core.Features;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Tells guidance that carries on by itself when the player leaves the save (#2073), since it must not go on in
/// another one.
/// <list type="bullet">
/// <item><b>Title:</b> Return to Title's animation (<see cref="TitleReturn.Layout"/>), or the title menu itself.</item>
/// <item><b>Load:</b> the load screen can be left again, so the sign is its question (<see cref="LoadQuestion"/>)
/// followed by the map going unread, or changing, before free roam is back, with no other screen between
/// (<see cref="Beacon.LoadAsked"/>). On game build 548ddc95 (Steam 18330018), in two sessions' recordings of 2026-12-15
/// and one of 2026-12-09, all five loads from the field asked it; the map then read null for 145 to 867 ms in four,
/// 1.4 to 2.6 s after the question, and in the fifth only the new map was seen.</item>
/// </list>
/// A load of a save on the same map, with that null unread by a poll, is missed: nothing found yet tells it from
/// declining, and guidance then carries on to the loaded story's objective. A load that asks nothing, such as a retry after a game over, is [NEEDS VERIFICATION].</summary>
[FeatureSetting<FieldFeature>(FieldFeature.GuidanceResume)]
internal sealed class SaveLeftWatch(FieldControls controls)
    : IScreenObserver, ILayoutAnimationObserver, ISelectRequestObserver
{
    /// <summary>The label of the question whether to load the save picked.</summary>
    public const string LoadQuestion = "System_Load_03";

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [TitleReturn.Layout];

    /// <summary>Hears the context's windows, screens and layouts from now on.</summary>
    public static void AddTo(FeatureContext context, FieldControls controls)
    {
        var watch = new SaveLeftWatch(controls);
        context.Events.ObserveSelects(watch);
        context.Screens.Observe(watch);
        context.Layouts.Observe(watch);
    }

    /// <summary>A question opened: the load's, or another, which comes only once that one is gone.</summary>
    public void Observe(SelectRequested window)
    {
        ArgumentNullException.ThrowIfNull(window);
        controls.LoadAsked(window.PromptLabel == LoadQuestion);
    }

    /// <summary>Any screen but the question's own yes/no says the load was declined; the title menu ends guidance.
    /// </summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change == ScreenChange.Left || change.ScreenClass == CursorScreens.YesNoDialogClass)
        {
            return;
        }
        if (CursorScreens.IdOf(change.ScreenClass) == CursorScreenId.Title)
        {
            controls.SaveLeft();
            return;
        }
        controls.LoadAsked(false);
    }

    /// <summary>Return to Title was confirmed.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == TitleReturn.Layout)
        {
            controls.SaveLeft();
        }
    }
}
