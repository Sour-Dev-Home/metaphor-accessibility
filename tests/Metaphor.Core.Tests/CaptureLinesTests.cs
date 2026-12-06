using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The capture build's log lines (#693, #949, #950, #702, #930, #809, #253, #199): numbers only, one line per
/// probe, so a session's log can be searched by the probe's name. Made-up values.</summary>
[Trait("Category", "Unit")]
public sealed class CaptureLinesTests
{
    [Fact]
    public void AZoneLineHasItsOriginForwardAxisRadiusAngleAndAiState()
    {
        var zone = new byte[CaptureLines.ZoneLength];
        Floats(zone, 0x00, 1, 2, 3);
        Floats(zone, 0x10, 0, 0, 1);
        Floats(zone, 0x20, 0, 1, 0);
        Floats(zone, 0x30, 450, 0.5f);

        var line = CaptureLines.Zone(0x1234, 3.456, "aiState=8 aiNext=? aiPending=? hp=42", zone);

        Assert.Equal(
            "zone enemy=0x1234 dist=3.46 origin=1.00,2.00,3.00 forward=0.00,0.00,1.00 axis=0.00,1.00,0.00 " +
            "radius=450.00 angle=0.5000 aiState=8 aiNext=? aiPending=? hp=42",
            line);
    }

    [Fact]
    public void AShortZoneReadSaysTheZoneIsUnknown() =>
        Assert.Equal("zone enemy=0x10 dist=1.00 zone=? ai", CaptureLines.Zone(0x10, 1, "ai", new byte[4]));

    [Fact]
    public void APickupLineHasItsRowLinkBitAndTakenState() =>
        Assert.Equal(
            "pickup unit=0xabc at=120,-40 row=7 link=-1 bit=300 taken=1",
            CaptureLines.Pickup(0xabc, 120.4f, -40.2f, 7, -1, 300, true));

    [Fact]
    public void APickupLineMarksWhatItCouldNotRead() =>
        Assert.Equal(
            "pickup unit=0x1 at=0,0 row=? link=5 bit=? taken=?",
            CaptureLines.Pickup(1, 0, 0, null, 5, null, null));

    [Theory]
    [InlineData(0b0000_1000, 3, true)]
    [InlineData(0b0000_1000, 11, true)]
    [InlineData(0b0000_1000, 2, false)]
    [InlineData(0b1000_0000, 7, true)]
    public void ATakenBitIsBitNModEightOfItsByte(int value, int bit, bool expected) =>
        Assert.Equal(expected, CaptureLines.BitSet((byte)value, bit));

    [Fact]
    public void AChestSeenFirstLogsItsWholeBlock()
    {
        var block = new byte[] { 0x00, 0x01, 0xff };

        Assert.Equal("chest unit=0x50 layout=12 block=0001ff", CaptureLines.Chest(0x50, 12, [], block));
    }

    [Fact]
    public void AChestSeenAgainLogsOnlyTheBytesThatChanged()
    {
        var before = new byte[] { 0x00, 0x01, 0xff, 0x10 };
        var after = new byte[] { 0x00, 0x02, 0xff, 0x00 };

        Assert.Equal(
            "chest unit=0x50 layout=? changed=+0x2881:01>02,+0x2883:10>00",
            CaptureLines.Chest(0x50, null, before, after));
    }

    [Fact]
    public void ALockLineHasTheLockWordsFreeRoamAndMap()
    {
        Assert.Equal(
            "locks lock34CC=8 action34C8=0 freeRoam=0 map=371",
            CaptureLines.Locks("lock34CC=8 action34C8=0", freeRoam: false, map: 371));
        Assert.Equal("locks lock34CC=? freeRoam=1 map=?", CaptureLines.Locks(null, freeRoam: true, map: null));
    }

    [Fact]
    public void APressLineNamesTheWatchedButtonsThatWentDown()
    {
        // Start 0x0008, RT 0x0200, RS 0x0004 (BindingNames); A 0x4000 isn't watched.
        Assert.Equal("press pad0 Start,RT", CaptureLines.Presses(0, 0x0004, 0x0004 | 0x0008 | 0x0200 | 0x4000));
        Assert.Equal("press pad1 RS", CaptureLines.Presses(1, 0, 0x0004));
    }

    [Fact]
    public void APadBitsLineNamesTheMaskTheBitsDownAndUpAndWhatStaysHeld()
    {
        Assert.Equal("pad-bits pad0 mask=0x0440 down=0x0040(DpadDown) up=0x0000(none) held=0x0400(LB)",
            CaptureLines.PadBits(0, 0x0400, 0x0440));
        Assert.Equal("pad-bits pad1 mask=0x0400 down=0x0000(none) up=0x1000(Y) held=0x0400(LB)",
            CaptureLines.PadBits(1, 0x1400, 0x0400));
        Assert.Equal("pad-bits pad0 mask=0xc000 down=0xc000(A+X) up=0x0000(none) held=0x0000(none)",
            CaptureLines.PadBits(0, 0, 0xC000));
    }

    [Fact]
    public void NoPadBitsLineWhenTheMaskDidNotChange()
    {
        Assert.Null(CaptureLines.PadBits(0, 0x1400, 0x1400));
        Assert.Null(CaptureLines.PadBits(0, 0, 0));
    }

    [Fact]
    public void NoPressLineWhenNoWatchedButtonWentDown()
    {
        Assert.Null(CaptureLines.Presses(0, 0x0008, 0x0008));
        Assert.Null(CaptureLines.Presses(0, 0, 0x4000));
    }

    [Fact]
    public void ANameEntryEventLineHasTheKeyboardAndItsBits()
    {
        Assert.Equal("name-entry-events keyboard=0x9a0 bits=0x00000028",
            CaptureLines.NameEntryEvents(0x9a0, 0x28));
        Assert.Equal("name-entry-events keyboard=0x9a0 bits=?", CaptureLines.NameEntryEvents(0x9a0, null));
    }

    [Fact]
    public void ANameEntryWindowKeyLineNamesTheMessageAndAControlCode()
    {
        Assert.Equal("name-entry-wm msg=char code=0d", CaptureLines.NameEntryWindowKey(0x102, 0x0D));
        Assert.Equal("name-entry-wm msg=keydown code=0d", CaptureLines.NameEntryWindowKey(0x100, 0x0D));
        Assert.Equal("name-entry-wm msg=char code=08", CaptureLines.NameEntryWindowKey(0x102, 0x08));
        Assert.Equal("name-entry-wm msg=ime-composition", CaptureLines.NameEntryWindowKey(0x10F, 0x41));
    }

    [Fact]
    public void ANameEntryWindowKeyLineNeverCarriesALetterOrAnotherMessage()
    {
        Assert.Null(CaptureLines.NameEntryWindowKey(0x102, 0x41));
        Assert.Null(CaptureLines.NameEntryWindowKey(0x100, 0x41));
        Assert.Null(CaptureLines.NameEntryWindowKey(0x200, 0x0D));
    }

    [Fact]
    public void ANameEntryStateLineHasTheScreensState()
    {
        Assert.Equal("name-entry-state state=3", CaptureLines.NameEntryState(3));
        Assert.Equal("name-entry-state state=?", CaptureLines.NameEntryState(null));
    }

    [Fact]
    public void EnterIsHeldOnlyWhenItsCodeIsInTheKeyList()
    {
        Assert.Equal("enter=held", CaptureLines.Enter([0x41, 0x0D]));
        Assert.Equal("enter=-", CaptureLines.Enter([0x41]));
    }

    [Fact]
    public void APaneOwnerLineHasTheElementAndItsClass()
    {
        Assert.Equal("pane-owner elem=0x6bcd51d0 class=TextElement@ui@app",
            CaptureLines.PaneOwner(0x6bcd51d0, "TextElement@ui@app"));
        Assert.Equal("pane-owner elem=0x1 class=?", CaptureLines.PaneOwner(1, null));
    }

    [Fact]
    public void AFollowerRankLineListsEachFollowersRank()
    {
        var ranks = new byte[CaptureLines.FollowerRanksLength];
        BinaryPrimitives.WriteInt32LittleEndian(ranks.AsSpan(0), 1);
        BinaryPrimitives.WriteInt32LittleEndian(ranks.AsSpan(22 * 4), 8);

        Assert.Equal("follower-ranks 1,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,8", CaptureLines.Ranks(ranks));
    }

    [Fact]
    public void APurseLineGivesTheMoneyAndMag() =>
        Assert.Equal("purse money=1240 mag=30", CaptureLines.Purse(1240, 30));

    [Fact]
    public void APurseLineMarksAnUnreadValue() =>
        Assert.Equal("purse money=? mag=?", CaptureLines.Purse(null, null));

    // #1091: the lip-sync controller's bytes +0x50 (playing), +0x51 and the u32 at +0x54, and the voice-table value.
    [Fact]
    public void AVoiceLineGivesTheControllerBytesAndTheVoiceTableValue() =>
        Assert.Equal(
            "voice playing=1 flag51=1 value54=5234 table=3",
            CaptureLines.Voice([1, 1, 0, 0, 0x72, 0x14, 0, 0], 3));

    [Fact]
    public void AVoiceLineMarksAnUnreadController() =>
        Assert.Equal("voice playing=? flag51=? value54=? table=-1", CaptureLines.Voice([], -1));

    // #564: the controller's prompt (0x2e1e) while waiting on cell 4, with the staged pad, mouse and key bindings.
    [Fact]
    public void AKeyConfigLineGivesTheRebindState() =>
        Assert.Equal(
            "keyconfig choice=0x40656ce0 mode=2 prompt=0x2e1e cell=4 device=2 subtab=0 staged=010000000000000010270000",
            CaptureLines.KeyConfigWait(0x40656ce0, 2, 0x2e1e, 4, 2, 0, [1, 0, 0, 0, 0, 0, 0, 0, 0x10, 0x27, 0, 0]));

    [Fact]
    public void AKeyConfigLineMarksWhatWasNotRead() =>
        Assert.Equal(
            "keyconfig choice=0x10 mode=? prompt=? cell=? device=? subtab=? staged=?",
            CaptureLines.KeyConfigWait(0x10, null, null, null, null, null, []));

    // #937: the StaticArray at choice +0x23e8: its count at +0x23f0 and rows inline from +0x23f8, each id:quantity candidate.
    [Fact]
    public void ABattleItemLineHasEachRowsTwoIntsAndTheFocusedRow()
    {
        var rows = new byte[2 * CaptureLines.BattleItemRowSize];
        BinaryPrimitives.WriteInt32LittleEndian(rows.AsSpan(0), 0x4001);
        BinaryPrimitives.WriteInt32LittleEndian(rows.AsSpan(4), 3);
        BinaryPrimitives.WriteInt32LittleEndian(rows.AsSpan(8), 0x4002);
        BinaryPrimitives.WriteInt32LittleEndian(rows.AsSpan(12), -1);

        Assert.Equal(
            "battle-items choice=0xab focus=1 array=0x1000 count=2 rows=0x4001:3,0x4002:-1 focused=0x4002:-1",
            CaptureLines.BattleItems(0xab, 1, 0x1000, 2, rows));
    }

    [Fact]
    public void ABattleItemLineWithUnreadRowsKeepsTheCount() =>
        Assert.Equal("battle-items choice=0xab focus=0 array=0x1000 count=5 rows=? focused=?",
            CaptureLines.BattleItems(0xab, 0, 0x1000, 5, []));

    [Fact]
    public void ABattleItemLineWithAnEmptyListSaysSo() =>
        Assert.Equal("battle-items choice=0xab focus=0 array=0x1000 count=0 rows=- focused=?",
            CaptureLines.BattleItems(0xab, 0, 0x1000, 0, []));

    [Theory]
    [InlineData(0u, true)]
    [InlineData(11u, true)]
    [InlineData(511u, true)]
    [InlineData(512u, false)]
    [InlineData(0x43022011u, false)]
    public void TheBattleItemCountIsBoundedByTheArraysCapacity(uint count, bool fits) =>
        Assert.Equal(fits, CaptureLines.BattleItemCountFits(count));

    // #935: R3's read: the current slot, the rank ArchetypeRank finds and every used slot's first bytes.
    [Fact]
    public void AnArchetypeLineHasTheCurrentSlotItsRankAndTheUsedSlots()
    {
        var unit = new byte[ArchetypeRank.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(unit, 2);
        var slot = LearnClassCall.SlotsOffset - ArchetypeRank.Offset + 2 * LearnClassCall.SlotSize;
        unit[slot] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(unit.AsSpan(slot + LearnClassCall.SlotClassOffset), 7);
        unit[slot + ArchetypeRank.RankOffset] = 16;

        Assert.Equal("archetype-rank unit=3 current=2 rank=16 used=2:7:16:01000000070000001000000000000000",
            CaptureLines.Archetypes(3, unit));
    }

    [Fact]
    public void AShortArchetypeReadSaysSo() =>
        Assert.Equal("archetype-rank unit=3 bytes=?", CaptureLines.Archetypes(3, new byte[4]));

    [Fact]
    public void TheMessageLogWritesACaptureLineWithItsTime()
    {
        var text = new StringWriter();

        new MessageLog(text, () => 900).Capture("press pad0 Start");

        Assert.Equal($"900 ms capture press pad0 Start{Environment.NewLine}", text.ToString());
    }

    private static void Floats(byte[] into, int at, params float[] values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(into.AsSpan(at + i * 4), values[i]);
        }
    }
}
