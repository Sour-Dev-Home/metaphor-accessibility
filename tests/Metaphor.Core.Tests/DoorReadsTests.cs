namespace Metaphor.Core.Tests;

/// <summary>A door's motion, lock state and prompt (#2056), read from made-up memory laid out as <c>fldGmcDoor::vf3</c>
/// and <c>FldDoorGetLockState</c> read the game; anything unread or not there is never shut, open or locked.</summary>
[Trait("Category", "Unit")]
public sealed class DoorReadsTests
{
    private const long Door = 0x10000;
    private const long Model = 0x20000;
    private const long Player = 0x30000;
    private const long Row = 0x40000;
    private const long Database = 0x50000;
    private const long Banks = 0x60000;
    private const long Maps = 0x70000;
    private const long MapHolder = 0x71000;
    private const long MapEntries = 0x72000;
    private const long OtherMap = 0x73000;
    private const long ThisMap = 0x74000;
    private const long OtherMapId = 0x75000;
    private const long ThisMapId = 0x76000;
    private const long Doors = 0x80000;
    private const long DoorHolder = 0x81000;
    private const long DoorEntries = 0x82000;
    private const long States = 0x90000;
    private const int Key = 0x1234;
    private const int Place = 5;

    private readonly Dictionary<long, long> pointers = new()
    {
        [Door + DoorReads.Model] = Model,
        [Model + DoorReads.Player] = Player,
        [Door + DoorReads.LayoutRow] = Row,
        // The tag on top, the key in bits 36 to 51, and other bits set around it.
        [Row] = unchecked((long)(((ulong)DoorReads.DoorTag << 58) | (1UL << 52) | ((ulong)Key << 36) | 0xfffffffff)),
        [Banks + DoorReads.SavedMaps] = Maps,
        [Maps + DoorReads.ListHolder] = MapHolder,
        [MapHolder + DoorReads.ListBegin] = MapEntries,
        [MapHolder + DoorReads.ListEnd] = MapEntries + (2 * DoorReads.EntryLength),
        [MapEntries + DoorReads.EntryPointer] = OtherMap,
        [MapEntries + DoorReads.EntryLength + DoorReads.EntryPointer] = ThisMap,
        [OtherMap + DoorReads.SavedMapId] = OtherMapId,
        [ThisMap + DoorReads.SavedMapId] = ThisMapId,
        [ThisMap + DoorReads.SavedDoors] = Doors,
        [Doors + DoorReads.ListHolder] = DoorHolder,
        [DoorHolder + DoorReads.ListBegin] = DoorEntries,
        [DoorHolder + DoorReads.ListEnd] = DoorEntries + ((Place + 1) * DoorReads.EntryLength),
        [Doors + DoorReads.LockBits] = States,
    };

    private readonly Dictionary<long, int> ints = new()
    {
        [Player + DoorReads.PlayerMotion] = 0,
        // Bit 1 of the u16 is in use, and the byte after it says bit 1.
        [Player + DoorReads.PlayerUsed] = 0x10002,
        [Database + DoorReads.DatabaseMap] = 168,
        [OtherMapId] = 1,
        [ThisMapId] = 168,
    };

    private readonly Dictionary<long, byte> bytes = new()
    {
        [Door + DoorReads.Ready] = 1,
        [Door + DoorReads.ModelLoaded] = 1,
        [Door + DoorReads.PromptOn] = 0,
        // Place 5's two bits are the second pair of byte 1.
        [States + 1] = 0b1111_0111,
    };

    public DoorReadsTests()
    {
        for (var i = 0; i <= Place; i++)
        {
            var saved = 0x100000 + (i * 0x100L);
            pointers[DoorEntries + (i * DoorReads.EntryLength) + DoorReads.EntryPointer] = saved;
            ints[saved] = i == Place ? Key : i;
        }
    }

    private long? Pointer(long address) => pointers.TryGetValue(address, out var value) ? value : null;

    private int? Int(long address) => ints.TryGetValue(address, out var value) ? value : null;

    private DoorState Read(long? banks = Banks) => DoorReads.Read(
        Door, DoorReads.DoorsOfMap(Database, banks, Pointer, Int), Pointer, Int,
        address => bytes.TryGetValue(address, out var value) ? value : null);

    [Fact]
    public void ADoorAtRestFoundLockedIsShutAndMarkedLocked()
    {
        var state = Read();

        Assert.Equal(new DoorState(0, 1, false), state);
        Assert.True(state.Shut);
        Assert.True(state.MarkedLocked);
        Assert.False(state.Opened);
        Assert.Equal("motion=0 lock=1 prompt=0", state.Log);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ADoorPlayingAnotherMotionIsOpenedAndNeverLocked(int motion)
    {
        ints[Player + DoorReads.PlayerMotion] = motion;

        var state = Read();

        Assert.True(state.Opened);
        Assert.False(state.Shut);
        Assert.False(state.MarkedLocked);
    }

    [Fact]
    public void AnUnlockedDoorIsShutButNotLocked()
    {
        bytes[States + 1] = 0b0000_1000;

        Assert.Equal(new DoorState(0, 2, false), Read());
        Assert.False(Read().MarkedLocked);
    }

    // The P5R mod's lesson, which holds here by the game's own read: no motion isn't "as laid out".
    [Fact]
    public void ADoorWhoseModelIsNotThereOrPlaysNothingIsNeitherShutNorOpen()
    {
        bytes[Door + DoorReads.ModelLoaded] = 0;
        Unknown(-1);
        bytes[Door + DoorReads.ModelLoaded] = 1;
        bytes[Door + DoorReads.Ready] = 0;
        Unknown(-1);
        bytes[Door + DoorReads.Ready] = 1;
        ints[Player + DoorReads.PlayerUsed] = 0x10001;
        Unknown(-1);
        ints[Player + DoorReads.PlayerUsed] = 0x10002;
        pointers[Model + DoorReads.Player] = 0;
        Unknown(-1);
        pointers[Door + DoorReads.Model] = 0;
        Unknown(-1);
        pointers.Remove(Door + DoorReads.Model);
        Unknown(null);
    }

    private void Unknown(int? motion)
    {
        var state = Read();
        Assert.Equal(motion, state.Motion);
        Assert.False(state.Shut);
        Assert.False(state.Opened);
        Assert.False(state.MarkedLocked);
    }

    [Fact]
    public void ANumberThatIsNoMotionIsNeitherShutNorOpen()
    {
        ints[Player + DoorReads.PlayerMotion] = 0x3f800000;

        Assert.False(Read().Shut);
        Assert.False(Read().Opened);
    }

    [Fact]
    public void ADoorOrMapTheGameKeepsNoStateForHasNone()
    {
        ints[0x100000 + (Place * 0x100L)] = 77;
        Assert.Equal(0, Read().Lock);

        ints[ThisMapId] = 2;
        Assert.Equal(0, Read().Lock);
    }

    [Fact]
    public void AnUnreadLockStateIsUnknownAndTheDoorStillShut()
    {
        Assert.Equal(new DoorState(0, null, false), Read(banks: null));
        Assert.Equal("motion=0 lock=? prompt=0", Read(banks: null).Log);

        pointers[DoorHolder + DoorReads.ListEnd] = DoorEntries + 7;
        Assert.Null(Read().Lock);
    }

    // A bad holder whose end - begin wraps round to a small negative number is unread, not an empty list.
    [Fact]
    public void AListWhoseLengthWrapsRoundIsUnread()
    {
        pointers[DoorHolder + DoorReads.ListBegin] = long.MinValue;
        pointers[DoorHolder + DoorReads.ListEnd] = long.MaxValue - DoorReads.EntryLength + 1;

        Assert.Null(Read().Lock);
    }

    [Fact]
    public void ALayoutRowWithoutTheDoorTagGivesNoLockState()
    {
        pointers[Row] = (long)Key << 36;

        Assert.Null(Read().Lock);
    }
}
