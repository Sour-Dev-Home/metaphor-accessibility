namespace Metaphor.Core.Features;

/// <summary>What the loot screen (the item-get window, a chest's contents) last said, for the repeat binding to say again
/// (#1305): the menus provide it through the <see cref="FeatureContext"/>, and the dialogue reads it on each input read.
/// Unlike <see cref="PopupOnScreen"/> it never hides the binding from the game. Nothing the mod reads says the window
/// closed, so the dialogue ends it with <see cref="Forget"/> at the first free-roam read (#1760).</summary>
public sealed class LootOnScreen(Func<string?> said, Action? forget = null)
{
    /// <summary>The loot description last said while it is still recent, or null.</summary>
    public string? Said => said();

    /// <summary>Drops the kept description: its window has closed.</summary>
    public void Forget() => forget?.Invoke();
}
