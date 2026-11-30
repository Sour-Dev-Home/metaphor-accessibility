using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>The first-time tip for the world map (#1099, <see cref="TipStore"/>): said after its first destination is
/// read (<see cref="TravelMapDestination"/>, so the first open), naming what the player can do there. The controls are
/// the game's own, not the mod's bindings: moving the cursor says each destination (#545), and L3, the game's mask bit
/// <c>0x0002</c> (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95), re-centres the cursor, heard by
/// the maintainer on 2026-11-21 (a comment in <c>BattleStatus</c>; no saved source, <c>[NEEDS VERIFICATION]</c> for
/// other builds). Other world-map controls were not read, so none is named.</summary>
public static class WorldMapTip
{
    /// <summary>The tip's id in the list of tips heard.</summary>
    public const string Id = "world-map";

    /// <summary>The game's mask bit for the left stick press, which re-centres the map's cursor.</summary>
    public const int RecentreButton = 0x0002;

    /// <summary>The tip.</summary>
    public static string Text { get; } =
        $"World map: move the cursor to hear each destination, and press {BindingNames.SpokenButtons(RecentreButton)} " +
        "to re-centre it.";
}
