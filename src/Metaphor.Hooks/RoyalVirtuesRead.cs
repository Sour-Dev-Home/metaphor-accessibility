using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>The Royal Virtues screen and the virtues it shows (#1917), on game build 548ddc95… (Steam build 18330018)
/// (docs/findings/royal-virtues-screen-is-field-scene-4-static.md): the screen is up while the field's scene
/// <c>[[[fldScene_Root]+0x10]+0x10]</c> is of class <see cref="Scene"/>; a virtue's points are the <c>short</c> at
/// <see cref="RoyalVirtueRanks.PointsOffset"/> + id × 2 in the game data block, and its four thresholds the
/// <c>short</c>s from <see cref="RoyalVirtueRanks.ThresholdOffset"/> of its <c>PCParamTable.bin</c> entry. Nothing is
/// hooked, called or written; every read goes through <see cref="ModuleMemoryReader"/>. The scene's class is read
/// from its type information once per vtable (<see cref="ClassNames"/>), so a read each input frame costs a few
/// pointer reads.</summary>
internal sealed class RoyalVirtuesMemory(GameDataRead data, DataTableRead table, FieldGlobal sceneRoot) : IRoyalVirtues
{
    /// <summary>The field scene the screen is up in.</summary>
    public const string Scene = "fldScene_HumanParam@fld@app";

    private const int SceneHolder = 0x10;
    private const int CurrentScene = 0x10;

    private readonly ClassNames classes = new();

    public bool ScreenOpen() =>
        sceneRoot.Object() is { } root &&
        ModuleMemoryReader.ReadPointer(root + SceneHolder) is { } holder && holder != 0 &&
        ModuleMemoryReader.ReadPointer(holder + CurrentScene) is { } scene && scene != 0 &&
        string.Equals(classes.Of(scene), Scene, StringComparison.Ordinal);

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
