using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Ends what a won battle left watching once another save can replace the game's numbers (#1970): as the load
/// screen's slot list or the title menu opens, each <paramref name="watches"/> forgets its win, so the difference
/// between two saves is never said as a gain. The battle is over by then, so nothing real is lost; the next battle
/// starts its watches afresh.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): in the 2026-12-15 by-ear session (main 9476d690; log outside the
/// repo) each of three loads entered the slot list (<see cref="SlotScreens.LoadClass"/>) 2 to 18 s before the story
/// flags changed, and the last, 161 s after the results' point screen, said three false rises. That a new game, and a load
/// from the title menu, pass <see cref="CursorScreens.TitleClass"/> first, and that a reload that shows neither,
/// such as a retry after a game over, says nothing false, are <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleLevelUps, BattleFeature.BattleRankUps, BattleFeature.BattleRewards)]
internal sealed class LoadForgetsTheWin(IReadOnlyList<Action> watches) : IScreenObserver, ILayoutAnimationObserver
{
    /// <summary>The layout whose animation the game plays on confirming Return to Title (#1988): in the 2026-12-15
    /// session its animation 4590 started at 1350803 ms, 465 ms before the first false level-up line and some 1 s
    /// after the Yes, and no title menu had opened. The question itself is the shared <c>YesNoChoiceSample</c>, so
    /// opening or answering it proves nothing. A retry after a game over and a quit to the title from elsewhere are
    /// <c>[NEEDS VERIFICATION]</c>: that session's log shows neither.</summary>
    public const string ReturnTitleLayout = "ReturnTitleLayout@ui@app";

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [ReturnTitleLayout];

    /// <summary>Return to Title was confirmed: the game is leaving this save.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == ReturnTitleLayout)
        {
            Forget();
        }
    }

    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Change != ScreenChange.Entered ||
            CursorScreens.IdOf(change.ScreenClass) is not (CursorScreenId.LoadSlots or CursorScreenId.Title))
        {
            return;
        }
        Forget();
    }

    private void Forget()
    {
        foreach (var forget in watches)
        {
            forget();
        }
    }
}
