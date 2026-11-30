using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Polls the first-time tips (#1109, <see cref="TipStore.Tick"/>) on each read of the keys, the input read the
/// game makes every frame, and hands every input on untouched. No thread or loop of its own. It takes no key; it is
/// marked with the setting of the one tip it serves so far, the menus' keys (rule 18).</summary>
[FeatureSetting<MenusFeature>(MenusFeature.MenuKeysOnOpen)]
public sealed class TipTicks(TipStore tips) : IInputControls
{
    public int Pad(int pad, int buttons, bool made) => buttons;

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        tips.Tick();
        return keys;
    }
}
