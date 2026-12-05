using Metaphor.Core.Settings;

namespace Metaphor.Core.Input;

/// <summary>The button a <c>&lt;PAD_ICON n&gt;</c> draws now (#1229). The number names a default pad button, and the game
/// draws the current button of the action whose default it is (by ear 2026-12-01d: Lock On rebound from LB to RB draws
/// RB; docs/findings/pad-icon-number-is-a-default-button.md). One number covers several actions, so the rule is: among
/// the input actions whose default is that button, those now bound elsewhere are the rebound ones; exactly one
/// distinct current button among them is the answer, none means the default, and several are ambiguous, so the
/// default again. Game build 548ddc95… (Steam build 18330018).</summary>
public static class PadIconButtons
{
    // Each input action's default pad mask (actions with a stick, chord or no default left out), from the live map
    // before any remap: docs/raw-sources/action-default-pad-masks-by-log-2026-12-01c.md.
    private static readonly (int Mask, int[] Actions)[] DefaultsByButton =
    [
        (0x0001, [57, 85]),
        (0x0002, [18, 42, 91]),
        (0x0004, [27, 33, 76, 86]),
        (0x0008, [6, 23, 24, 26, 28, 52, 68, 71, 82]),
        (0x0010, [19, 38, 54, 63, 89]),
        (0x0020, [22, 51, 53, 87]),
        (0x0040, [20, 39, 64, 72, 90]),
        (0x0080, [21, 55, 58, 88]),
        (0x0100, [35, 62, 66, 74, 83]),
        (0x0200, [44, 65, 69, 75, 92]),
        (0x0400, [9, 37, 48, 60, 84]),
        (0x0800, [8, 34, 36, 41, 73, 81]),
        (0x1000, [10, 11, 25, 40, 43, 49, 59, 61, 77]),
        (0x2000, [5, 47, 50, 80]),
        (0x4000, [4, 67, 70, 79]),
        (0x8000, [16, 17, 45, 56, 78]),
    ];

    /// <summary>The single button <paramref name="action"/> defaults to on the pad, from the same log; 0 when it has a
    /// stick, a chord or no default there (#1188).</summary>
    public static int DefaultMask(int action) =>
        DefaultsByButton.FirstOrDefault(row => row.Actions.Contains(action)).Mask;

    /// <summary>The pad mask a button icon draws now: the one rebound button of the actions defaulting to
    /// <paramref name="defaultMask"/> in <paramref name="live"/>, else <paramref name="defaultMask"/> itself (also when
    /// <paramref name="live"/> is null, the mask is no default button, or the rebound one isn't a single sayable
    /// button).</summary>
    public static int Current(int defaultMask, IReadOnlyDictionary<int, ActionBinding>? live)
    {
        if (live is null)
        {
            return defaultMask;
        }
        var actions = DefaultsByButton.FirstOrDefault(row => row.Mask == defaultMask).Actions ?? [];
        var rebound = actions.Where(live.ContainsKey).Select(action => live[action].Pad)
            .Where(pad => pad != defaultMask).Distinct().ToList();
        return rebound.Count == 1 && rebound[0] > 0 && (rebound[0] & (rebound[0] - 1)) == 0 && BindingNames.SpokenButtons(rebound[0]) is not null
            ? rebound[0]
            : defaultMask;
    }
}
