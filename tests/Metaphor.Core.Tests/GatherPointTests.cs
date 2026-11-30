namespace Metaphor.Core.Tests;

/// <summary>A pickup's taken state (#949, #950): its row and link, the row's bit in the field database's gather table,
/// and that bit in the gather bank, read from made-up memory laid out as the 2026-11-29 session read the game.</summary>
[Trait("Category", "Unit")]
public sealed class GatherPointTests
{
    private const long Unit = 0x1000;
    private const long Database = 0x20000;
    private const long Rows = 0x40000;
    private const long RowOne = 0x50000;
    private const long DefaultRow = 0x58000;
    private const long Banks = 0x60000;
    private const long Bank = 0x70000;
    private const long Bytes = 0x80000;

    private readonly Dictionary<long, long> pointers = new()
    {
        [Database + GatherPoint.TableOffset + GatherPoint.TableRows] = Rows,
        [Rows + 1 * 8] = RowOne,
        [Database + GatherPoint.TableOffset + GatherPoint.TableDefault] = DefaultRow,
        [Banks + GatherPoint.BankOffset] = Bank,
        [Bank + GatherPoint.BankBytes] = Bytes,
    };

    private readonly Dictionary<long, int> ints = new()
    {
        [Unit + GatherPoint.RowOffset] = 1,
        [Unit + GatherPoint.LinkOffset] = -1,
        [RowOne + GatherPoint.RowBit] = 295,
        [DefaultRow + GatherPoint.RowBit] = 9,
    };

    private readonly Dictionary<long, byte> bytes = [];

    private GatherState Read(long? banks = Banks) =>
        GatherPoint.Read(Unit, Database, banks, address => pointers.TryGetValue(address, out var p) ? p : null,
            address => ints.TryGetValue(address, out var i) ? i : null,
            address => bytes.TryGetValue(address, out var b) ? b : null);

    [Fact]
    public void AnUntakenPickupReadsItsRowsBitAsClear()
    {
        bytes[Bytes + (295 >> 3)] = 0b0111_1111;

        Assert.Equal(new GatherState(1, -1, 295, false), Read());
    }

    [Fact]
    public void ATakenPickupReadsItsRowsBitAsSet()
    {
        bytes[Bytes + (295 >> 3)] = 0b1000_0000;

        Assert.Equal(new GatherState(1, -1, 295, true), Read());
    }

    [Fact]
    public void RowMinusOneReadsTheTablesDefaultRow()
    {
        ints[Unit + GatherPoint.RowOffset] = -1;
        bytes[Bytes + 1] = 0b10;

        Assert.Equal(new GatherState(-1, -1, 9, true), Read());
    }

    [Fact]
    public void ALinkedPickupHasNoBit()
    {
        ints[Unit + GatherPoint.LinkOffset] = 4;

        Assert.Equal(new GatherState(1, 4, null, null), Read());
    }

    [Fact]
    public void AnUnreadableBankLeavesTheTakenStateUnknown() =>
        Assert.Equal(new GatherState(1, -1, 295, null), Read(banks: null));

    [Fact]
    public void ANegativeBitLeavesTheTakenStateUnknown()
    {
        ints[RowOne + GatherPoint.RowBit] = -1;

        Assert.Equal(new GatherState(1, -1, -1, null), Read());
    }
}
