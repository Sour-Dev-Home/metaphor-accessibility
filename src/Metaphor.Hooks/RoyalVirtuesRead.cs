using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>The Royal Virtues screen and the virtues it shows (#1917), on game build 548ddc95… (Steam build 18330018)
/// (docs/findings/royal-virtues-screen-is-field-scene-4-static.md): the screen is up while the field's scene
/// <c>[[[fldScene_Root]+0x10]+0x10]</c> is of class <see cref="Scene"/>; a virtue's points are the <c>short</c> at
/// <see cref="RoyalVirtueRanks.PointsOffset"/> + id × 2 in the game data block, and its four thresholds the
/// <c>short</c>s from <see cref="RoyalVirtueRanks.ThresholdOffset"/> of its <c>PCParamTable.bin</c> entry. Nothing is
/// hooked, called or written; every read goes through <see cref="ModuleMemoryReader"/>, the scene's through
/// <see cref="FieldSceneClass"/>.</summary>
internal sealed class RoyalVirtuesMemory(GameDataRead data, DataTableRead table, FieldSceneClass scene) : IRoyalVirtues
{
    /// <summary>The field scene the screen is up in.</summary>
    public const string Scene = "fldScene_HumanParam@fld@app";

    public bool ScreenOpen() => scene.Is(Scene);

    public int? Points(int virtue) => data.VirtuePoints(virtue);

    public int? Threshold(int virtue, int stage)
    {
        if (virtue is < 0 or >= RoyalVirtueRanks.Count || stage is < 0 or >= RoyalVirtueRanks.Steps)
        {
            return null;
        }
        var entry = new byte[RoyalVirtueRanks.EntrySize];
        if (!table.ReadEntry(virtue, entry.Length, entry))
        {
            return null;
        }
        var at = RoyalVirtueRanks.ThresholdOffset + stage * 2;
        return (short)(entry[at] | entry[at + 1] << 8);
    }
}
