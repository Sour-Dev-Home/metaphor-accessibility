using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>What Key Configuration's focus says (#563, #589, #564): a grid cell's action with its column and row, or
/// with <paramref name="keyBindings"/> on its binding and position, the sub-tab's and device tab's names when they
/// change, and "OK, button" on its OK button. Owns the grid's count, cell and focus at the last event. Safe to call
/// from several threads.</summary>
internal sealed class KeyConfigSpeech(
    SettingsText text, IReadOnlyList<KeyConfigTab> tabs, Func<bool> keyBindings, Func<int, string?> keyName)
{
    private readonly Lock gate = new();

    // Key Configuration's count at its last change, so a sub-tab is said when it changes (#589).
    private int? keyConfigCount;
    private KeyConfigCell? keyConfigCell;
    private (int Index, int? Count, bool OffList)? lastKeyFocus;

    /// <summary>What a Key Configuration event says, or null for nothing.</summary>
    public string? Said(ScreenEvent change) =>
        keyBindings() ? Bindings(change)
        : change.Change == ScreenChange.ValueChanged || OnlyTheCellsTabMoved(change) ? null
        : Focus(change);

    // Key Configuration's focus (#589): "OK, button" on its OK button, else the cell's action when its sub-tab is known
    // and the cell's position; the sub-tab's name first on opening and when the grid's count changes, as it does with
    // the sub-tab. The sub-tab is told by the count (KeyConfigTab), so only on the grid, not Field or Dungeon.
    private string Focus(ScreenEvent change)
    {
        bool tabChanged;
        lock (gate)
        {
            tabChanged = change.Change == ScreenChange.Entered || change.Count != keyConfigCount;
            keyConfigCount = change.Count;
        }
        if (change.OffList)
        {
            return SettingsFocus.OkButton;
        }
        var tab = change.Grid is null ? null : KeyConfigTab.Of(tabs, change.Count);
        var cell = SettingsText.Join(text.Of(tab?.ActionLabel(change.Index)), Cell(change));
        return tabChanged ? SettingsText.Join(text.Of(tab?.NameLabel), cell) : cell;
    }

    // With KeyBindings off, a focus move with the same index, count and button as the last Key Configuration event: only
    // the cell's device tab or sub-tab changed (MenuScreens, #589), which this speech didn't hear before; kept silent.
    private bool OnlyTheCellsTabMoved(ScreenEvent change)
    {
        lock (gate)
        {
            var same = change.Change == ScreenChange.FocusMoved && lastKeyFocus == (change.Index, change.Count, change.OffList);
            lastKeyFocus = (change.Index, change.Count, change.OffList);
            return same;
        }
    }

    // Key Configuration with its bindings (#589, #564), after #96's decisions: a cell as "<action>, <binding>, n of
    // total"; the device tab's name first on opening and when it changes, then the sub-tab's as Focus says it; and on a
    // rebind (a value change) only the new binding. Each part is left out when it isn't known.
    private string? Bindings(ScreenEvent change)
    {
        var cell = change.KeyCell;
        bool tabChanged;
        bool deviceChanged;
        lock (gate)
        {
            var entered = change.Change == ScreenChange.Entered;
            tabChanged = entered || change.Count != keyConfigCount
                || (cell is not null && keyConfigCell is { } before && cell.SubTab != before.SubTab);
            deviceChanged = entered || (cell is not null && keyConfigCell is { } last && cell.Device != last.Device);
            keyConfigCount = change.Count;
            keyConfigCell = cell ?? keyConfigCell;
        }
        var binding = cell is null ? null : KeyBindingNames.Of(cell.Device, cell.Binding, keyName);
        if (change.Change == ScreenChange.ValueChanged)
        {
            return change.OffList ? null : binding;
        }
        var device = deviceChanged && cell is not null ? text.Of(KeyConfigTab.DeviceLabel(cell.Device)) : null;
        if (change.OffList)
        {
            return SettingsText.Join(device, SettingsFocus.OkButton);
        }
        var tab = change.Grid is null ? null : KeyConfigTab.Of(tabs, cell, change.Count);
        var said = change.Positioned(text.Of(tab?.ActionLabel(change.Index)), binding);
        return SettingsText.Join(device, SettingsText.Join(tabChanged ? text.Of(tab?.NameLabel) : null, said));
    }

    // A Key Configuration cell by its column and its row from the top of the list, with the rows' total when the
    // grid's count is known and it is on the first page (how a later page's cells number against the count isn't
    // known). The words are ours, English only, approved by the maintainer on 2026-11-21 until the game's own column
    // headings are pinned; each cell is one action, two to a row
    // (docs/raw-sources/key-config-actions-session-2026-11-21.md). Without the grid's fields, its position as any
    // page's row.
    private static string Cell(ScreenEvent change)
    {
        if (change.Grid is not { } grid)
        {
            return change.Position();
        }
        var row = $"row {grid.Row + 1}";
        if (change.SayPositions && grid.Page == 0 && change.Total is { } cells)
        {
            row += $" of {(cells + grid.Columns - 1) / grid.Columns}";
        }
        return $"column {grid.Column + 1}, {row}";
    }
}
