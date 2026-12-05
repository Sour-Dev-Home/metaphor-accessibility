using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The label hashes a person and a door are named by (#687): a person's NpcID index through their kind's row,
/// or for kind 5 their follower row (#1404), the NpcID entry's <c>+0x10</c>, and a door's link row's <c>+0x34</c>
/// (docs/findings/field-people-and-door-labels-static.md, field-follower-layout-names-kind-5-static.md). Made-up
/// memory.</summary>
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
    // fldFollowerLayout: its unordered_map<int, rows*> at +0x20, the list's head at +0x8 and its size at +0x10; each
    // node's next at +0x0, key at +0x10 and rows at +0x18, a vector whose begin and end are at +0x0 and +0x8.
    private const long Followers = 0x80000;
    private const long Head = 0x81000;
    private const long OtherNode = 0x82000;
    private const long Node = 0x83000;
    private const long FollowRows = 0x84000;
    private const long FollowRowBegin = 0x85000;
    private const long FollowRowOne = 0x86000;
    private const long Quests = 0x90000;
    private const long QuestHead = 0x91000;
    private const long QuestNode = 0x92000;
    private const long QuestRows = 0x93000;
    private const long QuestRowBegin = 0x94000;
    private const long QuestRowZero = 0x95000;

    private readonly Dictionary<long, long> pointers = new()
    {
        [Followers + 0x20 + 0x8] = Head,
        [Followers + 0x20 + 0x10] = 2,
        [Head] = OtherNode,
        [OtherNode] = Node,
        [Node] = Head,
        [OtherNode + 0x18] = 0,
        [Node + 0x18] = FollowRows,
        [FollowRows] = FollowRowBegin,
        [FollowRows + 0x8] = FollowRowBegin + 2 * 8,
        [FollowRowBegin + 1 * 8] = FollowRowOne,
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
        [Unit + 0x3650] = 40,
        [Unit + 0x3654] = 1,
        [OtherNode + 0x10] = 39,
        [Node + 0x10] = 40,
        [FollowRowOne + 0xc] = 512,
    };

    private readonly Dictionary<long, byte[]> bytes = new()
    {
        [DoorRowThree + 0x34] = Convert.FromHexString(Hash),
        [DefaultRow + 0x34] = Convert.FromHexString("FFEEDDCCBBAA99887766554433221100"),
    };

    private int? Index(long? database = Database, long? followers = Followers, long? quests = Quests) =>
        FieldNameKeys.NpcIdIndex(Unit, database, followers, quests, ReadPointer, ReadInt32);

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

    [Fact]
    public void AKindFivePersonsIndexIsTheirFollowerRowsInt()
    {
        ints[Unit + 0x3630] = 5;

        Assert.Equal(512, Index());
        Assert.Equal(512, Index(database: null));
    }

    [Fact]
    public void AKindFivePersonWithNoGroupRowOrFollowerLayoutHasNoIndex()
    {
        ints[Unit + 0x3630] = 5;

        Assert.Null(Index(followers: null));
        ints[Unit + 0x3654] = 2;
        Assert.Null(Index());
        ints[Unit + 0x3654] = -1;
        Assert.Null(Index());
        ints[Unit + 0x3654] = 1;
        ints[Unit + 0x3650] = 41;
        Assert.Null(Index());
    }

    [Fact]
    public void AKindFiveWalkStopsAtTheListsSize()
    {
        ints[Unit + 0x3630] = 5;
        pointers[Followers + 0x20 + 0x10] = 1;

        Assert.Null(Index());
    }

    [Fact]
    public void AKindFiveWalkStopsOnABrokenList()
    {
        ints[Unit + 0x3630] = 5;
        pointers[OtherNode] = OtherNode;
        pointers[Followers + 0x20 + 0x10] = long.MaxValue;

        Assert.Null(Index());
    }

    // fldQuestNpcLayout (#687): the same map at +0x20, keyed by the unit's +0x363c, row by its +0x3640, the NpcID index
    // at the row's +0x10.
    private void QuestPerson()
    {
        ints[Unit + 0x3630] = 1;
        ints[Unit + 0x363c] = 7;
        ints[Unit + 0x3640] = 0;
        pointers[Quests + 0x20 + 0x8] = QuestHead;
        pointers[Quests + 0x20 + 0x10] = 1;
        pointers[QuestHead] = QuestNode;
        pointers[QuestNode] = QuestHead;
        ints[QuestNode + 0x10] = 7;
        pointers[QuestNode + 0x18] = QuestRows;
        pointers[QuestRows] = QuestRowBegin;
        pointers[QuestRows + 0x8] = QuestRowBegin + 8;
        pointers[QuestRowBegin] = QuestRowZero;
        ints[QuestRowZero + 0x10] = 1942;
        ints[QuestRowZero + 0xc] = 3;
    }

    [Fact]
    public void AKindOnePersonsIndexIsTheirQuestRowsInt()
    {
        QuestPerson();

        Assert.Equal(1942, Index());
        Assert.Equal(1942, Index(database: null, followers: null));
    }

    [Fact]
    public void AKindOnePersonWithNoQuestLayoutGroupOrRowHasNoIndex()
    {
        QuestPerson();

        Assert.Null(Index(quests: null));
        ints[Unit + 0x3640] = 1;
        Assert.Null(Index());
        ints[Unit + 0x3640] = 0;
        ints[Unit + 0x363c] = 8;
        Assert.Null(Index());
    }

    [Fact]
    public void AKindOnePersonIsNotReadThroughTheFollowerLayout()
    {
        QuestPerson();
        // The follower layout's group 40 has a row 1 (index 512); a kind-1 person with that key isn't looked up there.
        ints[Unit + 0x363c] = 40;
        ints[Unit + 0x3640] = 1;
        ints[FollowRowOne + 0x10] = 600;

        Assert.Null(Index(quests: null));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void KindsWithNoCharacterHaveNoIndex(int kind)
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

    // NpcID entry 1922, the Paripus Woman's on Sunlumeo Street (#1404): model and CharaID 41, the empty string's hash.
    private static byte[] NoLabelEntry(ushort character)
    {
        var entry = new byte[0x20];
        entry[0] = 41;
        BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(4), character);
        Convert.FromHexString("D41D8CD98F00B204E9800998ECF8427E").CopyTo(entry, 0x10);
        return entry;
    }

    [Fact]
    public void AnEntryWithNoLabelIsKeyedByItsCharactersLabel() =>
        Assert.Equal(Hash, FieldNameKeys.PersonKey(NoLabelEntry(41), character => character == 41 ? Hash : null));

    [Fact]
    public void AnEntrysOwnLabelWinsOverItsCharacters()
    {
        var entry = NoLabelEntry(41);
        Convert.FromHexString(Hash).CopyTo(entry, 0x10);

        Assert.Equal(Hash, FieldNameKeys.PersonKey(entry, _ => "OTHER"));
    }

    [Fact]
    public void AnEntryWithNeitherALabelNorACharacterHasNoKey()
    {
        Assert.Null(FieldNameKeys.PersonKey(NoLabelEntry(0xffff), _ => Hash));
        Assert.Null(FieldNameKeys.PersonKey(new byte[0x5], _ => Hash));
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
