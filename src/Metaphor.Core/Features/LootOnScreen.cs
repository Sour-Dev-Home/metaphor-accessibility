namespace Metaphor.Core.Features;

/// <summary>What the loot screen (the item-get window, a chest's contents) last said, for the repeat binding to say again
/// (#1305): the menus provide it through the <see cref="FeatureContext"/>, and the dialogue reads it on each input read.
/// Unlike <see cref="PopupOnScreen"/> it never hides the binding from the game: nothing says when the window closes.</summary>
public sealed class LootOnScreen(Func<string?> said)
{
    /// <summary>The loot description last said while it is still recent, or null.</summary>
    public string? Said => said();
}
