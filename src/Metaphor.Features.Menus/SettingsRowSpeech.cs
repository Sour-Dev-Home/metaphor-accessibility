using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus;

/// <summary>What a settings page's rows and values say (#96, #734, #770): a row as "name, value, n of total", the value
/// as the page's choice name or the number, and the setting IDs learned at run time for rows with none pinned.
/// Owns the focused row's last value, the learned IDs and the page's values at the last event. Safe to call from
/// several threads.</summary>
internal sealed class SettingsRowSpeech(
    IMessageLookup messages,
    TextCleaner cleaner,
    IReadOnlyList<SettingsPageRows> rows,
    Func<bool> testedRowIds,
    Func<bool> learnRowIds)
{
    /// <summary>The game's display mode at an index of its list, for the rows whose value is one
    /// (<see cref="SettingsPageRows.DisplayModeIds"/>, #2464); null when unread.</summary>
    public Func<int, DisplayMode?> DisplayMode { get; init; } = _ => null;

    private readonly Lock gate = new();

    // The focused row's value as last said, so a change says only a new value (#96).
    private int? lastValue;

    // The page's values at the last event, and the IDs learned for rows with none pinned, by (page, count, row) (#770).
    private SettingValues? previousValues;
    private readonly Dictionary<(int Page, int Total, int Index), int> learned = [];

    // Whether the Brightness screen has said the level from previousValues since they were last noted (#1087).
    private bool brightnessSaid;

    // A changed value waits here until it has been still (#735).
    private string? pendingValue;

    /// <summary>Notes the page's values at this event, for the next change to compare against.</summary>
    public void Remember(SettingValues values)
    {
        lock (gate)
        {
            previousValues = values;
            brightnessSaid = false;
        }
    }

    /// <summary>"name, value, n of total" (#96), each part left out when it isn't known; notes the row's value.</summary>
    public string Row(int page, ScreenEvent change)
    {
        var pageRows = PageRows(page, change.Total);
        lock (gate)
        {
            lastValue = Value(pageRows, change);
        }
        return change.Positioned(RowText(pageRows, change.Index), ValueText(pageRows, change.Index, lastValue));
    }

    /// <summary>Holds the focused row's new value to be said once it has been still (#735), and returns whether there is
    /// one: false when the value is unknown or hasn't changed from the one last said. Learns the row's setting ID where
    /// it can.</summary>
    public bool Hold(int page, ScreenEvent change)
    {
        SettingValues? before;
        lock (gate)
        {
            before = previousValues;
        }
        var pageRows = PageRows(page, change.Total);
        Learn(pageRows, change, before);
        var value = Value(pageRows, change);
        lock (gate)
        {
            if (value is null || value == lastValue)
            {
                return false;
            }
            lastValue = value;
            // Under the lock, so a newer value or a drop can't be overtaken; a display mode is one bounded read.
            pendingValue = ValueText(pageRows, change.Index, value);
            return true;
        }
    }

    /// <summary>Drops the held value: any event but a value change cancels it.</summary>
    public void DropHeld()
    {
        lock (gate)
        {
            pendingValue = null;
        }
    }

    /// <summary>Takes the held value, leaving none, or null when none is held.</summary>
    public string? TakeHeld()
    {
        lock (gate)
        {
            var value = pendingValue;
            pendingValue = null;
            return value;
        }
    }

    // The page's rows at this count, or null when they aren't known.
    private SettingsPageRows? PageRows(int page, int? total) =>
        total is { } count ? rows.FirstOrDefault(known => known.Page == page && known.Total == count) : null;

    // The value as said (#734): a display mode's width by height on a row whose value indexes the game's mode list
    // (#2464), else the row's choice name where the page names the row's choices, else the number; null when there is
    // no value. A name is the game's message text, or the table's fixed text, and the number when neither is
    // found (docs/findings/settings-value-names.md).
    private string? ValueText(SettingsPageRows? pageRows, int index, int? value)
    {
        if (value is not { } number)
        {
            return null;
        }
        if (pageRows is not null && RowId(pageRows, index) is { } id && pageRows.DisplayModeIds.Contains(id)
            && DisplayMode(number) is { } mode)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{mode.Width} by {mode.Height}");
        }
        if (pageRows?.Choice(index, number) is { } choice)
        {
            if (choice.Label is { } label && messages.Find(label) is { } message
                && cleaner.Clean(message.Text) is { Length: > 0 } text)
            {
                return text;
            }
            if (choice.Text is { Length: > 0 } fixedText)
            {
                return fixedText;
            }
        }
        return number.ToString(CultureInfo.InvariantCulture);
    }

    // The focused row's value as a number, or null when its setting ID or the page's values aren't known.
    private int? Value(SettingsPageRows? pageRows, ScreenEvent change) =>
        RowId(pageRows, change.Index) is { } id ? change.Values?.Value(id) : null;

    // The row's setting ID: the table's where pinned, else the one learned this session (#770).
    private int? RowId(SettingsPageRows? pageRows, int index)
    {
        if (pageRows is null)
        {
            return null;
        }
        if (pageRows.ValueId(index, testedRowIds()) is { } pinned)
        {
            return pinned;
        }
        if (!learnRowIds() || !pageRows.LearnsRowIds)
        {
            return null;
        }
        lock (gate)
        {
            return learned.TryGetValue((pageRows.Page, pageRows.Total, index), out var id) ? id : null;
        }
    }

    // A row with no pinned ID learns it from the one setting, not pinned to another row, whose value moved with this
    // change, the way the IDs were pinned (docs/raw-sources/settings-values-sessions-2026-11-21.md). Two or none
    // moving teach nothing, so the row stays silent.
    private void Learn(SettingsPageRows? pageRows, ScreenEvent change, SettingValues? before)
    {
        if (pageRows is null || before is null || change.Values is null || !learnRowIds() || !pageRows.LearnsRowIds
            || RowId(pageRows, change.Index) is not null)
        {
            return;
        }
        var tested = testedRowIds();
        var moved = before.ChangedIds(change.Values).Where(id => !pageRows.Pins(id, tested)).ToList();
        if (moved.Count == 1)
        {
            lock (gate)
            {
                learned[(pageRows.Page, pageRows.Total, change.Index)] = moved[0];
            }
        }
    }

    /// <summary>The Brightness screen (#1087): Graphics row 0's name, then the screen's own level
    /// (<paramref name="shown"/>, <see cref="ShownValues.BrightnessLevelOffset"/>), or when unread the level that page
    /// held at the last event, "Screen Brightness, 13", each left out when it isn't known; null when neither is.</summary>
    public string? Brightness(int? shown)
    {
        SettingValues? values;
        lock (gate)
        {
            // Said once per page visit: back on the screen with no page event between, the page's level may be old.
            values = brightnessSaid ? null : previousValues;
            brightnessSaid = true;
        }
        var graphics = Graphics();
        var level = shown ?? (graphics?.ValueId(0) is { } id ? values?.Value(id) : null);
        string?[] said = [RowText(graphics, 0), ValueText(graphics, 0, level)];
        return said.Any(part => part is not null) ? string.Join(", ", said.OfType<string>()) : null;
    }

    /// <summary>Holds the Brightness screen's new <paramref name="level"/> to be said alone once it has been still
    /// (#735), as a page row's new value is.</summary>
    public void HoldBrightness(int level)
    {
        var text = ValueText(Graphics(), 0, level);
        lock (gate)
        {
            pendingValue = text;
        }
    }

    private SettingsPageRows? Graphics() => rows.FirstOrDefault(page => page.Page == SettingsPages.GraphicsPage.Row);

    // The row's name, cleaned, or null when the page's rows aren't known, the row's label isn't (or is tested and its
    // speech is off), or its message is missing or empty.
    private string? RowText(SettingsPageRows? pageRows, int index) =>
        pageRows?.NameLabel(index, testedRowIds()) is { } label && messages.Find(label) is { } message
            && cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;
}
