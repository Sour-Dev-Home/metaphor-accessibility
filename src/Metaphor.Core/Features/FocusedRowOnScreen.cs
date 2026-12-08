namespace Metaphor.Core.Features;

/// <summary>What a menu's focused row last said, for the repeat binding to say again (#1305): the menus provide it
/// through the <see cref="FeatureContext"/>, and the dialogue reads it on each input read. It never hides the binding from
/// the game, so a screen where the game acts on the same button still gets it.</summary>
public sealed class FocusedRowOnScreen(Func<string?> said)
{
    /// <summary>The focused row's last words, or null while none is on screen or the screen is waiting for a key.</summary>
    public string? Said => said();
}
