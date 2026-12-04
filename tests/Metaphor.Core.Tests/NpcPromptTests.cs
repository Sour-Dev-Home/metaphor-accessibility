namespace Metaphor.Core.Tests;

/// <summary>A person's prompt type (#949): kind 0 reads its row's <c>+0x254</c> in the field database's table at
/// <c>+0x10950</c>, kind 6 its row's <c>+0x34</c> in the table at <c>+0x10bb8</c>, every other kind is the talk prompt,
/// as <c>fldNpc::vf3</c> picks it (docs/findings/field-npc-prompt-type-static.md). Made-up memory.</summary>
[Trait("Category", "Unit")]
public sealed class NpcPromptTests
{
    private const long Unit = 0x1000;
    private const long Database = 0x20000;
    private const long Rows = 0x40000;
    private const long RowThree = 0x50000;
    private const long DefaultRow = 0x58000;

    private readonly Dictionary<long, long> pointers = new()
    {
        [Database + 0x10950 + 0x8] = Rows,
        [Database + 0x10bb8 + 0x8] = Rows,
        [Rows + 3 * 8] = RowThree,
        [Database + 0x10950 + 0x58] = DefaultRow,
    };

    private readonly Dictionary<long, int> ints = new()
    {
        [Unit + 0x3630] = 0,
        [Unit + 0x3638] = 3,
        [Unit + 0x3658] = 3,
        [RowThree + 0x254] = 2,
        [RowThree + 0x34] = 5,
        [DefaultRow + 0x254] = 4,
    };

    private int? Read(long? database = Database) =>
        NpcPrompt.Read(Unit, database, address => pointers.TryGetValue(address, out var p) ? p : null,
            address => ints.TryGetValue(address, out var i) ? i : null);

    [Fact]
    public void AKindZeroPersonReadsTheirNpcRowsType() => Assert.Equal(2, Read());

    [Fact]
    public void AKindSixPersonReadsTheirHourRowsType()
    {
        ints[Unit + 0x3630] = 6;

        Assert.Equal(5, Read());
    }

    [Fact]
    public void RowMinusOneReadsTheTablesDefaultRow()
    {
        ints[Unit + 0x3638] = -1;

        Assert.Equal(4, Read());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(7)]
    public void EveryOtherKindIsTheTalkPrompt(int kind)
    {
        ints[Unit + 0x3630] = kind;

        Assert.Equal(NpcPrompt.Talk, Read(database: null));
    }

    [Fact]
    public void ATypeOfMinusOneIsTheTalkPrompt()
    {
        ints[RowThree + 0x254] = -1;

        Assert.Equal(NpcPrompt.Talk, Read());
    }

    [Fact]
    public void AnUnreadRowIsNull()
    {
        pointers.Remove(Rows + 3 * 8);

        Assert.Null(Read());
        Assert.Null(Read(database: null));
    }

    [Fact]
    public void AnOutOfRangeRowIsNotFollowed()
    {
        ints[Unit + 0x3638] = 0x10000;

        Assert.Null(Read());
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void OnlyANonTalkNonListenTypeIsACheck(int? type, bool check) =>
        Assert.Equal(check, NpcPrompt.IsCheck(type));

    [Theory]
    [InlineData(null, false)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(4, true)]
    public void OnlyTypeFourIsAListen(int? type, bool listen) => Assert.Equal(listen, NpcPrompt.IsListen(type));
}
