namespace Metaphor.Core.Tests;

/// <summary>A chest's opened state (#1306): its row, the row's bit in the field database's treasure table, and that bit
/// in the treasure bank, read from made-up memory laid out as <c>FldTboxGetUseState</c> reads the game.</summary>
[Trait("Category", "Unit")]
public sealed class TreasureBoxTests
{
    private const long Unit = 0x1000;
    private const long Database = 0x20000;
    private const long Rows = 0x40000;
    private const long RowFour = 0x50000;
    private const long Banks = 0x60000;
    private const long Bank = 0x70000;
    private const long Bytes = 0x80000;
    private const int Bit = 1029;

    private readonly Dictionary<long, long> pointers = new()
    {
        [Database + TreasureBox.TableOffset + GatherPoint.TableRows] = Rows,
        [Rows + 4 * 8] = RowFour,
        [Banks + TreasureBox.BankOffset] = Bank,
        [Bank + GatherPoint.BankBytes] = Bytes,
    };

    private readonly Dictionary<long, int> ints = new()
    {
        [Unit + TreasureBox.RowOffset] = 4,
        [RowFour + GatherPoint.RowBit] = Bit,
    };

    private readonly Dictionary<long, byte> bytes = [];

    private TreasureState Read(long? banks = Banks) =>
        TreasureBox.Read(Unit, Database, banks, address => pointers.TryGetValue(address, out var p) ? p : null,
            address => ints.TryGetValue(address, out var i) ? i : null,
            address => bytes.TryGetValue(address, out var b) ? b : null);

    [Fact]
    public void AClosedChestReadsItsRowsBitAsClear()
    {
        bytes[Bytes + (Bit >> 3)] = unchecked((byte)~(1 << (Bit & 7)));

        Assert.Equal(new TreasureState(4, Bit, false), Read());
    }

    [Fact]
    public void AnOpenedChestReadsItsRowsBitAsSet()
    {
        bytes[Bytes + (Bit >> 3)] = (byte)(1 << (Bit & 7));

        Assert.Equal(new TreasureState(4, Bit, true), Read());
    }

    [Fact]
    public void TheTreasureBankIsNotThePickupsBank()
    {
        pointers.Remove(Banks + TreasureBox.BankOffset);
        pointers[Banks + GatherPoint.BankOffset] = Bank;
        bytes[Bytes + (Bit >> 3)] = 0xff;

        Assert.Equal(new TreasureState(4, Bit, null), Read());
    }

    [Fact]
    public void RowMinusOneIsNeverOpened()
    {
        ints[Unit + TreasureBox.RowOffset] = -1;

        Assert.Equal(new TreasureState(-1, null, false), Read());
    }

    [Fact]
    public void AnUnreadableBankLeavesTheOpenedStateUnknown() =>
        Assert.Equal(new TreasureState(4, Bit, null), Read(banks: null));

    [Fact]
    public void AnUnreadableRowLeavesTheOpenedStateUnknown()
    {
        ints.Remove(Unit + TreasureBox.RowOffset);

        Assert.Equal(new TreasureState(null, null, null), Read());
    }
}
