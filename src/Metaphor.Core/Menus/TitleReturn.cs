namespace Metaphor.Core.Menus;

/// <summary>The game leaving a save for the title screen.</summary>
public static class TitleReturn
{
    /// <summary>The layout whose animation the game plays on confirming Return to Title (#1988): in the 2026-12-15
    /// session, on game build 548ddc95 (Steam 18330018), its animation 4590 started at 1350803 ms, 465 ms before the
    /// first false level-up line and some 1 s after the Yes, and no title menu had opened. The question itself is the
    /// shared <c>YesNoChoiceSample</c>, so opening or answering it proves nothing. A retry after a game over and a quit
    /// to the title from elsewhere are <c>[NEEDS VERIFICATION]</c>: that session's log shows neither.</summary>
    public const string Layout = "ReturnTitleLayout@ui@app";
}
