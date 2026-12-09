using System.Globalization;
using Metaphor.Core;
using Metaphor.Features.Menus;

namespace Metaphor.Hooks;

/// <summary>The save and load lists' row builder (#622), <c>0x4c2590</c> on game build 548ddc95… (Steam build 18330018):
/// <c>ListInfo* (fclSaveLoadMenu* menu, ListInfo* out, u32 slot, u8 flag)</c>, which fills one <c>0x1e8</c>-byte row
/// record from the slot's save header, place names included, and returns <c>out</c>. Observed after it returns, it reads
/// the finished record and hands it to <see cref="SaveSlotRows"/>, which keeps each file's place. The function, its
/// arguments and the record's layout are our reading of the exe in
/// docs/findings/save-slot-row-level-and-place-static.md; it is a whole <c>.ecode</c> function with its own prologue,
/// not a stub into <c>.text1</c>. Every argument is observed pointer-sized (rule 9); only <c>out</c> is read.
/// The record's layout is not yet checked in memory <c>[NEEDS VERIFICATION]</c>. It feeds the save lists' rows, so it
/// ships in every build as it runs in dev mode (the maintainer's direction on #1788); its log line stays dev-mode only
/// (the message log is null without it).</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class SaveSlotRowHook : IGameHook, IObserves4WithResult
{
    private const int LevelOffset = 0x20;

    private readonly ISaveSlotRows rows;
    private readonly MessageLog? log;

    public SaveSlotRowHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        rows = services.SaveSlotRows;
        log = services.Log;
    }

    public string SignatureName => "SaveSlotRowBuild";

    public void Observe(nint first, nint second, nint third, nint fourth, nint result)
    {
        var row = new byte[SaveSlotRows.RowSize];
        if (!ModuleMemoryReader.ReadBytes(second, row))
        {
            return;
        }
        rows.Built(row);
        if (log is not null)
        {
            var file = BitConverter.ToInt32(row, 0);
            log.MenuNote(string.Create(CultureInfo.InvariantCulture,
                $"slot row slot={(uint)third} file={file} level={row[LevelOffset]} empty={row[0x1E1]} "
                + $"place={TravelMapPanelHook.Said(rows.Place(file))} (#622)"));
        }
    }
}
