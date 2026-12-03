namespace Metaphor.Core.Tests;

/// <summary>The label hashes a person and a door are named by (#687): a person's NpcID index through their kind's row,
/// the NpcID entry's <c>+0x10</c>, and a door's link row's <c>+0x34</c>
/// (docs/findings/field-people-and-door-labels-static.md). Made-up memory.</summary>
[Trait("Category", "Unit")]
public sealed class FieldNameKeysTests
{
    private const long Unit = 0x1000;
    private const long Database = 0x20000;
    private const long Rows = 0x40000;
    private const long RowThree = 0x50000;
    private const long DefaultRow = 0x58000;
    // Each table its own rows, so reading the wrong table finds nothing.
    private const long HourRows = 0x60000;
    private const long HourRowThree = 0x68000;
    private const long DoorRows = 0x70000;
    private const long DoorRowThree = 0x78000;
    private const string Hash = "00112233445566778899AABBCCDDEEFF";

    private readonly Dictionary<long, long> pointers = new()
    {
        [Database + 0x10950 + 0x8] = Rows,
        [Database + 0x10bb8 + 0x8] = HourRows,
        [Database + 0x109b8 + 0x8] = DoorRows,
        [Rows + 3 * 8] = RowThree,
        [HourRows + 3 * 8] = HourRowThree,
        [DoorRows + 3 * 8] = DoorRowThree,
        [Database + 0x10950 + 0x58] = DefaultRow,
        [Database + 0x109b8 + 0x58] = DefaultRow,
    };

    private readonly Dictionary<long, int> ints = new()
    {
        [Unit + 0x3630] = 0,
        [Unit + 0x3638] = 3,
        [Unit + 0x3658] = 3,
        [Unit + 0x365c] = 12,
        [RowThree + 0x1e0] = 44,
        [HourRowThree + 0x8] = 101,
        [DefaultRow + 0x1e0] = 7,
        [Unit + 0x28c4] = 3,
    };

    private readonly Dictionary<long, byte[]> bytes = new()
    {
        [DoorRowThree + 0x34] = Convert.FromHexString(Hash),
        [DefaultRow + 0x34] = Convert.FromHexString("FFEEDDCCBBAA99887766554433221100"),
    };

    private int? Index(long? database = Database) =>
        FieldNameKeys.NpcIdIndex(Unit, database, ReadPointer, ReadInt32);

    private string? Door(long? database = Database) =>
        FieldNameKeys.DoorLabel(Unit, database, ReadPointer, ReadInt32, (address, into) =>
        {
            if (!bytes.TryGetValue(address, out var found))
            {
                return false;
            }
            found.CopyTo(into, 0);
            return true;
        });

    private long? ReadPointer(long address) => pointers.TryGetValue(address, out var p) ? p : null;

    private int? ReadInt32(long address) => ints.TryGetValue(address, out var i) ? i : null;

    [Fact]
    public void AKindZeroPersonsIndexIsTheirLayoutRowsInt() => Assert.Equal(44, Index());

    [Fact]
    public void AKindSixPersonsIndexIsTheirRowsInt()
    {
        ints[Unit + 0x3630] = 6;

        Assert.Equal(101, Index());
    }

    [Fact]
    public void AKindSevenPersonsIndexIsInTheUnit()
    {
        ints[Unit + 0x3630] = 7;

        Assert.Equal(12, Index());
        Assert.Equal(12, Index(database: null));
    }

    [Fact]
    public void RowMinusOneReadsTheTablesDefaultRow()
    {
        ints[Unit + 0x3638] = -1;

        Assert.Equal(7, Index());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(2)]
    public void KindsFoundThroughACallOrNoneHaveNoIndex(int kind)
    {
        ints[Unit + 0x3630] = kind;

        Assert.Null(Index());
    }

    [Fact]
    public void AnUnreadOrOutOfRangeIndexIsNull()
    {
        Assert.Null(Index(database: null));
        ints[RowThree + 0x1e0] = 0x99e;
        Assert.Null(Index());
        ints[RowThree + 0x1e0] = -1;
        Assert.Null(Index());
        ints[Unit + 0x3638] = 0x10000;
        Assert.Null(Index());
    }

    [Fact]
    public void AnNpcEntrysLabelIsItsSecondHalf()
    {
        var entry = new byte[0x20];
        Convert.FromHexString(Hash).CopyTo(entry, 0x10);

        Assert.Equal(Hash, FieldNameKeys.NpcLabel(entry));
    }

    [Fact]
    public void AnEntryWithTheEmptyStringsHashOrZerosOrTooShortHasNoLabel()
    {
        var empty = new byte[0x20];
        Convert.FromHexString("D41D8CD98F00B204E9800998ECF8427E").CopyTo(empty, 0x10);

        Assert.Null(FieldNameKeys.NpcLabel(empty));
        Assert.Null(FieldNameKeys.NpcLabel(new byte[0x20]));
        Assert.Null(FieldNameKeys.NpcLabel(new byte[0x1f]));
    }

    [Fact]
    public void ADoorsLabelIsItsLinkRowsHash() => Assert.Equal(Hash, Door());

    [Fact]
    public void ADoorWithNoLinkHasNoLabelNotTheDefaultRows()
    {
        ints[Unit + 0x28c4] = -1;

        Assert.Null(Door());
    }

    [Fact]
    public void AnUnreadDoorHasNoLabel()
    {
        Assert.Null(Door(database: null));
        bytes.Clear();
        Assert.Null(Door());
    }
}
