using Metaphor.Core.Menus;
using Metaphor.Hooks;

namespace Metaphor.Core.Tests.Menus;

// The hook layer's own limit on the cursor hook's reads at Core's fixed owner offsets (#1397):
// RowReadLimits.Fields and Outside in src/Metaphor.Hooks/RowReadLimits.cs, compiled into this project.
[Trait("Category", "Unit")]
public sealed class OwnerReadLimitsTests
{
    // Every read the cursor hook makes at an owner offset Core names, as the hook makes it: its name, offset and length.
    public static TheoryData<string, long, int> RealReads()
    {
        var data = new TheoryData<string, long, int>();
        foreach (var rule in CursorScreens.Rules)
        {
            if (rule.ModeOffset is { } mode)
            {
                data.Add($"{rule.Id} mode", mode, sizeof(int));
            }
            if (rule.ShownOffset is { } shown)
            {
                data.Add($"{rule.Id} shown", shown, sizeof(int));
            }
            foreach (var span in rule.OwnerStates ?? [])
            {
                data.Add($"{rule.Id} owner state", span.Offset, Math.Min(span.Length, OwnerStates.MaxLength));
            }
        }
        data.Add("shop quantity count", ShopRows.QuantityCountOffset, sizeof(int));
        data.Add("shop quantity price", ShopRows.QuantityPriceOffset, sizeof(int));
        data.Add("calendar month", CalendarMonth.Offset, sizeof(int));
        data.Add("settings copy", SettingsPages.WorkingCopyOffset, SettingsPages.WorkingCopyLength);
        data.Add("level up", LevelUpPoints.Offset, LevelUpPoints.Length);
        data.Add("key config mode", SettingsPages.KeyConfigModeOffset, sizeof(int));
        data.Add("key config device", KeyConfigTable.DeviceOffset, sizeof(int));
        data.Add("key config sub-tab", KeyConfigTable.SubTabOffset, sizeof(int));
        data.Add("key config row count", KeyConfigTable.RowCountOffset, sizeof(int));
        data.Add("key config state", SettingsPages.KeyConfigStateOffset, SettingsPages.KeyConfigStateLength);
        data.Add("key config tabs", KeyConfigTable.CellCountOffset, KeyConfigTable.TabsLength);
        for (var row = 0; row < KeyConfigTable.MostRows; row++)
        {
            data.Add($"key config row {row} cells", KeyConfigTable.RowStart(row)!.Value + KeyConfigTable.RowCellCountOffset,
                sizeof(int));
            for (var column = 0; column < KeyConfigTable.CellsToARow; column++)
            {
                var cell = KeyConfigTable.CellOffset(row, column, KeyConfigTable.MostRows, KeyConfigTable.CellsToARow)!.Value;
                data.Add($"key config cell {row},{column}", cell, KeyConfigTable.CellStride);
                foreach (var device in new[] { KeyConfigTable.Keyboard, KeyConfigTable.Mouse, KeyConfigTable.Controller })
                {
                    data.Add($"key config binding {row},{column},{device}",
                        cell + KeyConfigTable.BindingOffset(device)!.Value, sizeof(int));
                }
            }
        }
        data.Add("battle items header", CaptureLines.BattleItemArrayOffset,
            CaptureLines.BattleItemRowsOffset - CaptureLines.BattleItemArrayOffset);
        data.Add("battle items rows", CaptureLines.BattleItemRowsOffset,
            CaptureLines.BattleItemCapacity * CaptureLines.BattleItemRowSize);
        // The capture probes' Key Configuration wait (CaptureProbes.KeyConfigWait), beside the mode, device and sub-tab
        // above: its prompt, the cell being rebound and the staged binding (#1397).
        data.Add("key config prompt", KeyConfigTable.PromptOffset, sizeof(int));
        data.Add("key config binding cell", KeyConfigTable.BindingCellOffset, sizeof(int));
        data.Add("key config staged", KeyConfigTable.StagedOffset, 3 * sizeof(int));
        return data;
    }

    [Theory]
    [MemberData(nameof(RealReads))]
    public void EveryRealOwnerReadIsInsideTheLimit(string read, long offset, int length) =>
        Assert.True(RowReadLimits.Outside(RowReadLimits.Fields, offset, length) is null, read);

    // A planted violation per read: the same read as if a later Core edit moved its offset past the owner, or before it.
    [Theory]
    [MemberData(nameof(RealReads))]
    public void EachOwnerReadMovedOutsideTheOwnerIsRefused(string read, long offset, int length)
    {
        Assert.True(RowReadLimits.Outside(RowReadLimits.Fields, offset + RowReadLimits.Fields.OwnerBytes, length) is not null,
            read);
        Assert.True(RowReadLimits.Outside(RowReadLimits.Fields, -offset - length, length) is not null, read);
        Assert.True(RowReadLimits.Outside(RowReadLimits.Fields, RowReadLimits.Fields.OwnerBytes - length + 1, length)
            is not null, read);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    [InlineData(0x1001)]
    [InlineData(int.MaxValue)]
    public void AReadOfNoBytesOrMoreThanTheLimitIsRefused(int length) =>
        Assert.NotNull(RowReadLimits.Outside(RowReadLimits.Fields, 0, length));

    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    [InlineData(-1)]
    public void AnExtremeOffsetIsRefused(long offset) =>
        Assert.NotNull(RowReadLimits.Outside(RowReadLimits.Fields, offset, sizeof(int)));

    [Fact]
    public void TheLastIntInsideTheOwnerIsAllowed() =>
        Assert.Null(RowReadLimits.Outside(RowReadLimits.Fields, RowReadLimits.Fields.OwnerBytes - sizeof(int), sizeof(int)));
}
