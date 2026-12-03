using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Controls ahead of the settings menu, such as the help and mark keys, that leave every read to it while one
/// of its key rows waits for a new key (#1166, <see cref="SettingsMenu.TakesEveryKey"/>): the reads pass by untouched,
/// and a key or button held then stays out of the controls until it is let go, so a key just bound isn't also a press.
/// </summary>
[FeatureSetting<SettingsMenuFeature>(SettingsMenuFeature.KeyRebinding)]
public sealed class RebindingPause(IInputControls inner, Func<bool> paused) : IWindowInputControls
{
    private readonly HashSet<int> keysKept = [];
    private int padKept;

    /// <summary>The controls it pauses.</summary>
    public IInputControls Inner => inner;

    public int Pad(int pad, int buttons, bool made)
    {
        if (paused())
        {
            padKept |= buttons;
            return buttons;
        }
        padKept &= buttons;
        var kept = buttons & padKept;
        return inner.Pad(pad, buttons & ~kept, made) | kept;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (paused())
        {
            keysKept.UnionWith(keys);
            return keys;
        }
        keysKept.IntersectWith(keys);
        if (keysKept.Count == 0)
        {
            return inner.Keys(keys);
        }
        return [.. inner.Keys([.. keys.Where(key => !keysKept.Contains(key))]), .. keys.Where(keysKept.Contains)];
    }

    public void WindowRead(long? currentMessage) => (inner as IWindowInputControls)?.WindowRead(currentMessage);
}
