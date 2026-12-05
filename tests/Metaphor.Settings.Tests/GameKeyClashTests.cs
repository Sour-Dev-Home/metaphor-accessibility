using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>#1575: no mod keyboard default is a game default. The F key was the details and description key and the
/// game's fast-forward and Change Name (by ear 2026-12-04). The game's defaults are those recorded in
/// docs/raw-sources/action-default-keys-by-log-2026-12-01c.md (game build 548ddc95, Steam 18330018), as virtual-key
/// codes; the ones every action holds, with no regard to where it works.</summary>
[Trait("Category", "Unit")]
public sealed class GameKeyClashTests
{
    // W S D A, Space, C, Tab, 3, 1, F, L J I K, H, B, the arrows, X, left Ctrl, 0, M, Q, left Shift, R, V, 2, 9, N, 7,
    // T, G, 4, E, 5.
    private static readonly HashSet<int> GameDefaults =
    [
        0x57, 0x53, 0x44, 0x41, 0x20, 0x43, 0x09, 0x33, 0x31, 0x46, 0x4C, 0x4A, 0x49, 0x4B, 0x48, 0x42, 0x26, 0x28,
        0x25, 0x27, 0x58, 0xA2, 0x30, 0x4D, 0x51, 0xA0, 0x52, 0x56, 0x32, 0x39, 0x4E, 0x37, 0x54, 0x47, 0x34, 0x45,
        0x35,
    ];

    // Overlaps that predate this test, each a separate follow-up: the key is the setting path.
    private static readonly HashSet<string> KnownOverlaps =
    [
        "dialogue.readerKey", "dialogue.repeatKey", "field.nearbyKey", "field.nextKey", "field.previousKey",
        "field.placeKey", "field.guideKey", "field.walkKey", "field.cursorKey", "field.bookmarkKey",
        "battle.statusKey", "battle.hpMpKey", "battle.enemyNextKey", "battle.enemyPreviousKey", "battle.enemyHpKey",
        "battle.enemyLookKey", "battle.commandWheelKey",
    ];

    private static IEnumerable<KeyEntry> Entries => [.. MenuKeys.All, .. DialogueKeys.All, .. FieldKeys.All, .. BattleKeys.All];

    [Fact]
    public void NoModKeyDefaultIsAGameDefault()
    {
        var clashes = Entries
            .Where(entry => !entry.Key.Hidden && entry.Key.Fixed is null)
            .SelectMany(entry => entry.Key.Bindings.Where(binding => !binding.Buttons))
            .DistinctBy(binding => (binding.Group, binding.Name))
            .Where(binding => GameDefaults.Contains(binding.Default))
            .Select(binding => $"{binding.Group}.{binding.Name}=0x{binding.Default:X2}")
            .Where(clash => !KnownOverlaps.Contains(clash[..clash.IndexOf('=')]))
            .ToList();

        Assert.True(clashes.Count == 0, string.Join(", ", clashes));
    }
}
