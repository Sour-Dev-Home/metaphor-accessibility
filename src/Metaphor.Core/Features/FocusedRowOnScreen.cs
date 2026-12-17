using Metaphor.Core.Input;

namespace Metaphor.Core.Features;

/// <summary>What a menu's focused row last said, for the repeat binding to say again (#1305): the menus provide it
/// through the <see cref="FeatureContext"/>, and the dialogue reads it on each input read. It never hides the binding from
/// the game, so a screen where the game acts on the same button still gets it. It is said only while its screen is open
/// (#1760): the dialogue ends it with <see cref="Forget"/> when the player roams freely.</summary>
public sealed class FocusedRowOnScreen(
    Func<string?> said, Action? forget = null, Func<RepeatPress, bool>? taken = null)
{
    /// <summary>The focused row's last words, or null while none is on screen or the screen is waiting for a key.</summary>
    public string? Said => said();

    /// <summary>Whether the press is the game's own action on the screen shown (#1761): the repeat says nothing then, so
    /// it never talks over what the press does.</summary>
    public bool IsTaken(RepeatPress press) => taken?.Invoke(press) == true;

    /// <summary>Drops the kept row: its screen has closed.</summary>
    public void Forget() => forget?.Invoke();
}
