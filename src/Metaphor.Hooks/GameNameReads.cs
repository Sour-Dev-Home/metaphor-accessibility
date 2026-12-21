using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Hooks;

/// <summary>Reads the game-data block <c>G</c> (#81, #107): the story flags and the typed names. <c>G</c> is the pointer
/// at the global the <c>.ecode</c> flag test (<c>0x3b0ab0</c>) loads with <c>mov rcx,[rip+disp32]</c> (7 bytes) at
/// <c>+0x15</c>; its signature keeps the flags' offset <c>0x22c5c</c>. The names' offsets come from the new-game reset
/// (docs/raw-sources/game-names-static-2026-11-20.md) and session 1 (docs/findings/player-name-in-game-data.md). Game
/// build 548ddc95… (Steam build 18330018). Only read, through <see cref="ModuleMemoryReader"/>; nothing is hooked,
/// called or written.</summary>
internal sealed class GameDataRead : IReadsGlobal
{
    private const int Flags = 0x22c5c;
    private const int PlayerName = 0x24770;
    // [NEEDS VERIFICATION] by ear: the protagonist's by elimination (docs/raw-sources/game-names-static-2026-11-20.md).
    private const int HeroName = 0x2472c;
    private const int LastFlag = 0xfffe;

    private static readonly GlobalSpec Spec = new(
        "game data", [GameBuilds.Steam18330018], "StoryFlagTest",
        LoadOffset: 0x15, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "speaker aliases and typed names");

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => global = address;

    /// <summary>Whether story flag <paramref name="flag"/> is set: bit <c>flag &amp; 31</c> of the dword at
    /// <c>G + 0x22c5c + (flag &gt;&gt; 5) × 4</c>; null when unknown.</summary>
    public bool? StoryFlag(int flag)
    {
        if (flag is < 0 or > LastFlag || Data() is not { } data ||
            ModuleMemoryReader.ReadInt32(data + Flags + (flag >> 5) * 4) is not { } word)
        {
            return null;
        }
        return (word & (1 << (flag & 31))) != 0;
    }

    /// <summary>The address of the story flag table's dword <paramref name="index"/> (flags <c>index × 32</c> up), for
    /// the dev-mode story jump's write in <see cref="FieldIdleFrameHook"/> (#1919); null outside the table's
    /// <c>0x798</c> bytes (docs/findings/story-flags-and-quests-for-the-trail-static.md) or while <c>G</c> is unknown.
    /// This only works the address out; nothing here writes.</summary>
    public nint? StoryFlagWord(int index) =>
        index >= 0 && index < Core.Logging.PlaythroughProbeLayout.StoryFlagBytes / 4 && Data() is { } data
            ? data + Flags + index * 4 : null;

    /// <summary>The field of a typed name, or null when unknown.</summary>
    public byte[]? TypedName(TypedName name)
    {
        if (Data() is not { } data)
        {
            return null;
        }
        var field = new byte[TypedNameText.Size];
        return ModuleMemoryReader.ReadBytes(data + (name == Core.Messages.TypedName.Player ? PlayerName : HeroName), field)
            ? field
            : null;
    }

    // The party (#247), in the same block: unit n at G+0x228 + n × 0x16A8 (0x3b0eb0), party slot s's unit number at
    // G+0x1c748 + s × 4, 0 for none (0x3b0e30, which 0x3e5ac0 calls per slot before 0x3b0eb0). Static, build 548ddc95…
    // (docs/findings/battle-party-units-static.md). The units end where the slots begin, so unit numbers run 1 to 19.
    private const int Units = 0x228;
    private const int UnitSize = 0x16A8;
    private const int PartySlots = 0x1c748;
    private const int LastUnit = (PartySlots - Units) / UnitSize - 1;

    /// <summary>The party slots read: four, the party's size (docs/raw-sources/menu-screens-inventory-2026-11-17.md).
    /// </summary>
    public const int SlotCount = 4;

    /// <summary>The unit number party slot <paramref name="slot"/> holds, or null when empty or unreadable.</summary>
    public int? SlotUnit(int slot) =>
        slot is >= 0 and < SlotCount && Data() is { } data &&
        ModuleMemoryReader.ReadInt32(data + PartySlots + slot * 4) is { } unit && unit is > 0 and <= LastUnit
            ? unit
            : null;

    /// <summary>Party unit <paramref name="unit"/>'s address, or null when unknown.</summary>
    public nint? UnitAddress(int unit) =>
        unit is > 0 and <= LastUnit && Data() is { } data ? data + Units + unit * UnitSize : null;

    /// <summary>The highest unit number <see cref="UnitAddress"/> reads.</summary>
    public const int LastUnitNumber = LastUnit;

    /// <summary>Unit <paramref name="unit"/>'s current archetype and archetype slots (#935), the
    /// <see cref="ArchetypeRank.Length"/> bytes from <see cref="ArchetypeRank.Offset"/>, inside the unit's
    /// <c>0x16A8</c> bytes; null when unreadable.</summary>
    public byte[]? UnitArchetypes(int unit)
    {
        var bytes = new byte[ArchetypeRank.Length];
        return UnitAddress(unit) is { } address && ModuleMemoryReader.ReadBytes(address + ArchetypeRank.Offset, bytes)
            ? bytes
            : null;
    }

    /// <summary>Unit <paramref name="unit"/>'s character EXP, its <c>int</c> at <see cref="Core.Battle.UnitExp.CharacterOffset"/>
    /// (#1092; docs/raw-sources/battle-exp-capture-by-ear-2026-12-01.md, build 548ddc95…), or null when unreadable.</summary>
    public int? UnitExp(int unit) =>
        UnitAddress(unit) is { } address ? ModuleMemoryReader.ReadInt32(address + Core.Battle.UnitExp.CharacterOffset) : null;

    // The turn icons (#252), in the same block: the side's int at G+0x25460, then the full and half icons' shorts, as
    // 0x3b0f80, 0x3b0f10 and 0x3b0ed0 read them (docs/findings/battle-turn-icons-and-ui-components-static.md); their
    // meanings from four Debug session logs (docs/findings/battle-turn-side-start-and-end-layouts-logged.md).
    private const int TurnSide = 0x25460;

    /// <summary>The turn icons now, or null when unknown or out of range.</summary>
    public Core.Battle.TurnIcons? TurnIcons()
    {
        var bytes = new byte[Core.Battle.TurnIcons.Size];
        return Data() is { } data && ModuleMemoryReader.ReadBytes(data + TurnSide, bytes)
            ? Core.Battle.TurnIcons.From(bytes)
            : null;
    }

    // Money and MAG (#166), in the same block: GetMoney's 0x3b0c30 returns the int at G+0x22c58, which session 5 saw
    // match the shop's money box (docs/findings/money-follower-rank-and-shop-static.md); MAG is the int at G+0x233fc
    // (docs/findings/menu-values-party-unit-static.md). Build 548ddc95… (Steam 18330018).
    private const int MoneyAt = 0x22c58;
    private const int MagAt = 0x233fc;

    /// <summary>The party's money, or null when unknown.</summary>
    public int? Money() => Data() is { } data ? ModuleMemoryReader.ReadInt32(data + MoneyAt) : null;

    /// <summary>The party's MAG, or null when unknown.</summary>
    public int? Mag() => Data() is { } data ? ModuleMemoryReader.ReadInt32(data + MagAt) : null;

    // The days left to a story deadline (#192), in the same block: counter 3 of the ints at G+0x233f4 that CounterGet
    // reads (its handler 0x904a10 is a thunk to 0x3b07e0, which returns G+0x233f4 + 4 x index; Ghidra 12.2, decompile
    // 0x904a10 and 0x3b07e0, 2026-12-20). The scripts' set_day_limit(n) is CounterSet(3, n), and init_everyday takes
    // one off while it is above 0 (docs/findings/deadline-countdown-and-weather-static.md). Read-only. Build 548ddc95…
    // (Steam 18330018).
    private const int DaysLeftAt = 0x233f4 + 3 * 4;

    /// <summary>Counter 3, the days left to the story deadline, or null when unknown.</summary>
    public int? DaysLeft() => Data() is { } data ? ModuleMemoryReader.ReadInt32(data + DaysLeftAt) : null;

    /// <summary>Follower <paramref name="follower"/>'s rank (#199), the int at
    /// <see cref="Core.Menus.FollowerRanks.OffsetOf"/> that the 2026-12-03 session's capture matched against the
    /// Followers screen (docs/findings/follower-rank-array-by-follower-id.md); null when unknown or not a rank.</summary>
    public int? FollowerRank(int follower) =>
        Core.Menus.FollowerRanks.OffsetOf(follower) is { } at && Data() is { } data &&
        ModuleMemoryReader.ReadInt32(data + at) is { } raw
            ? Core.Menus.FollowerRanks.Rank(raw)
            : null;

    /// <summary>Royal Virtue <paramref name="virtue"/>'s points (#1917), the <c>short</c> at
    /// <see cref="Core.Menus.RoyalVirtueRanks.PointsOffset"/> + virtue × 2 that <c>0x3b3610</c> reads
    /// (docs/findings/virtue-and-follower-detail-screens-have-no-rows-static.md); null when unknown.</summary>
    public int? VirtuePoints(int virtue)
    {
        var points = new byte[2];
        return virtue is >= 0 and < Core.Menus.RoyalVirtueRanks.Count && Data() is { } data &&
            ModuleMemoryReader.ReadBytes(data + Core.Menus.RoyalVirtueRanks.PointsOffset + virtue * 2, points)
                ? (short)(points[0] | points[1] << 8)
                : null;
    }

    // The date (#192), in the same block: the day count at G+0x311e8, the weekday at +0x311ec and the time of day at
    // +0x311f0, which GetCalendarDay's 0x3b0390, SetDay's 0x3b0410 and GetCalendarTime's 0x3b03e0 read and write
    // (docs/findings/calendar-date-time-and-quests-static.md; Ghidra 12.2, decompile 0x3b03e0 and offset 0x311f0,
    // 2026-12-03). The day count and weekday were read live on 2026-11-23; that the time changes with the HUD is
    // [NEEDS VERIFICATION] by ear. Build 548ddc95… (Steam 18330018).
    private const int CalendarAt = 0x311e8;
    private const int CalendarLength = 12;

    /// <summary>Today's date, the three ints read in one copy, or null when unknown or out of range. The copy isn't
    /// atomic: a read across a change can pair the old time with the new day once; the next read puts it right.
    /// </summary>
    public GameDate? Today()
    {
        var bytes = new byte[CalendarLength];
        return Data() is { } data && ModuleMemoryReader.ReadBytes(data + CalendarAt, bytes)
            ? GameDate.From(BitConverter.ToInt32(bytes, 0), BitConverter.ToInt32(bytes, 4), BitConverter.ToInt32(bytes, 8))
            : null;
    }

    // The weather getter 0x72a8d0's cache keys (#192): counters 30 and 31, beside counter 3 above, and the day count and
    // time of day at CalendarAt and +8, as the getter reads them (Ghidra 12.2, decompile 0x72a8d0, 2026-12-20;
    // docs/findings/deadline-countdown-and-weather-static.md). Read-only. Build 548ddc95… (Steam 18330018).
    private const int WeatherCountersAt = 0x233f4 + 30 * 4;

    /// <summary>The values the weather getter keys its cache on, as they are now, or null when unknown.</summary>
    public (int Counter30, int Counter31, int DayCount, int Time)? WeatherKeys()
    {
        var counters = new byte[8];
        var date = new byte[CalendarLength];
        return Data() is { } data && ModuleMemoryReader.ReadBytes(data + WeatherCountersAt, counters) &&
            ModuleMemoryReader.ReadBytes(data + CalendarAt, date)
                ? (BitConverter.ToInt32(counters, 0), BitConverter.ToInt32(counters, 4), BitConverter.ToInt32(date, 0),
                    BitConverter.ToInt32(date, 8))
                : null;
    }

    /// <summary>The elements the game records as known for <c>Enemy.TBL</c> row <paramref name="id"/> (#255), bit n for
    /// element n: two bytes of the bit array <c>0x3b07b0</c> returns, <c>G+0x237f4</c> (Ghidra, disasm 0x3b07b0,
    /// 2026-12-03; docs/findings/analyse-known-affinities-static.md). Null when unreadable or past the array.</summary>
    public int? KnownAffinityMask(int id)
    {
        if (KnownAffinities.Bytes(id) is not { } at || Data() is not { } data)
        {
            return null;
        }
        var bytes = new byte[at.Length];
        return ModuleMemoryReader.ReadBytes(data + KnownAffinities.Offset + at.Offset, bytes)
            ? KnownAffinities.Mask(id, bytes)
            : null;
    }

    // The capture probes' reads (CaptureProbes), dev mode only. The follower ranks (#199): ints at G+0x24674, one
    // per follower (docs/findings/money-follower-rank-and-shop-static.md). Build 548ddc95… (Steam 18330018).

    /// <summary>The follower rank array's bytes, or null when unknown.</summary>
    public byte[]? FollowerRanks()
    {
        var ranks = new byte[CaptureLines.FollowerRanksLength];
        return Data() is { } data && ModuleMemoryReader.ReadBytes(data + Core.Menus.FollowerRanks.Offset, ranks)
            ? ranks
            : null;
    }

    // The block's length the diff reads (#255, #1092): through the flag banks pointer, the furthest field the mod reads
    // in it. Where its end is isn't known; past this, other memory would be diffed.
    private const int ReadPage = 0x1000;

    /// <summary>The bytes of the block the diff reads.</summary>
    public const int DiffedLength = FlagBanksAt + 8;

    /// <summary>Reads the block's first <see cref="DiffedLength"/> bytes into <paramref name="block"/> a page at a time;
    /// a page that can't be read keeps what <paramref name="block"/> held. False when the block isn't located.</summary>
    public bool ReadBlock(Span<byte> block)
    {
        if (block.Length != DiffedLength || Data() is not { } data)
        {
            return false;
        }
        var page = new byte[ReadPage]; // not stackalloc: that compiles to Span<T>(void*, int), which the hook rules bar
        for (var at = 0; at < block.Length; at += ReadPage)
        {
            var part = page.AsSpan(0, Math.Min(ReadPage, block.Length - at));
            if (ModuleMemoryReader.ReadBytes(data + at, part))
            {
                part.CopyTo(block[at..]);
            }
        }
        return true;
    }

    // The flag banks (#949, #950): the pointer at G+0xac368, which 0x3b0b20 returns (Ghidra 12.2, decompile 0x3b0b20,
    // 2026-11-24), read in memory on 2026-11-29 (docs/findings/field-gather-points-and-taken-state-static.md). Build
    // 548ddc95… (Steam 18330018).
    private const int FlagBanksAt = 0xac368;

    /// <summary>The flag banks object, or null when unknown.</summary>
    public nint? FlagBanks() =>
        Data() is { } data && ModuleMemoryReader.ReadPointer(data + FlagBanksAt) is { } banks && banks != 0 ? banks : null;

    /// <summary>Whether pickup gather bit <paramref name="bit"/> is set (#1584), through the same build-checked flag
    /// banks the live pickup read uses (<see cref="GatherPoint.Taken"/>); read-only, null when unread.</summary>
    public bool? PickupTaken(int bit) =>
        GatherPoint.Taken(bit, FlagBanks(), address => ModuleMemoryReader.ReadPointer((nint)address),
            FieldUnitReads.ReadByte);

    /// <summary>Quest or bounty <paramref name="id"/>'s state (#2421): the <c>u16</c> at <c>+0</c> of its record,
    /// <c>G + 0x247b4 + id × 0x18</c> (<c>0x3b1340</c>), 0 none, 1 obtained, 2 accepted, 3 ready to debrief, 4 completed,
    /// 5 expired (docs/findings/story-flags-and-quests-for-the-trail-static.md, game build 548ddc95…). The same block as
    /// the story flags, read only; null outside the 135 records or while <c>G</c> is unknown.</summary>
    public int? QuestState(int id)
    {
        if (id is < 0 or >= Core.Logging.PlaythroughProbeLayout.QuestCount)
        {
            return null;
        }
        var bytes = new byte[sizeof(ushort)];
        return Data() is { } data && ModuleMemoryReader.ReadBytes(
            data + Core.Logging.PlaythroughProbeLayout.QuestRecordsOffset +
            (id * Core.Logging.PlaythroughProbeLayout.QuestRecordSize), bytes)
            ? BitConverter.ToUInt16(bytes)
            : null;
    }

    private nint? Data() =>
        global != 0 && ModuleMemoryReader.ReadPointer(global) is { } data && data != 0 ? data : null;

    /// <summary>A copy of the <paramref name="size"/> bytes at <c>G + </c><paramref name="offset"/>, or null when
    /// unknown: the playthrough probes' tables (#1598, <see cref="PlaythroughProbeMemory"/>), dev mode only.
    /// </summary>
    public byte[]? Block(int offset, int size)
    {
        var bytes = new byte[size];
        return Data() is { } data && ModuleMemoryReader.ReadBytes(data + offset, bytes) ? bytes : null;
    }
}

/// <summary>Reads one of the game's data tables loaded from <c>COMMON/init/data</c> (#81, #107): the pointer at a
/// global, then its entries from <c>[[global]+0x40]+0x10</c>, as the table getters <c>0x898df0</c> and
/// <c>0x898e80</c> read them. The global is loaded with <c>lea rcx,[rip+disp32]</c> (7 bytes) in the <c>.ecode</c>
/// function that checks each table is loaded (<c>0x89b3b0</c>; docs/raw-sources/game-names-static-2026-11-20.md).
/// Game build 548ddc95… (Steam build 18330018). Only read, through <see cref="ModuleMemoryReader"/>.</summary>
internal sealed class DataTableRead : IReadsGlobal
{
    private const int Entries = 0x40;
    private const int FirstEntry = 0x10;

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    private DataTableRead(GlobalSpec spec) => Global = spec;

    /// <summary><c>CharaID.bin</c>, whose load is at <c>+0x4</c>.</summary>
    public static DataTableRead Characters() => new(new(
        "character name table", [GameBuilds.Steam18330018], "ResourceTablesLoaded",
        LoadOffset: 0x4, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "speaker aliases and character names"));

    /// <summary><c>FollowerTable.bin</c>, whose load is at <c>+0xa4</c>.</summary>
    public static DataTableRead Followers() => new(new(
        "follower table", [GameBuilds.Steam18330018], "ResourceTablesLoaded",
        LoadOffset: 0xa4, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "follower names"));

    /// <summary><c>NpcID.bin</c> (#181), whose load is at <c>+0x2c</c>: its global <c>0x2eebc38</c> is the one
    /// <c>FldNpcGetCharaID</c>'s table getter <c>0x8990c0</c> reads (docs/findings/field-units-names-exits-static.md;
    /// docs/findings/field-nearby-reads-static.md).</summary>
    public static DataTableRead People() => new(new(
        "person table", [GameBuilds.Steam18330018], "ResourceTablesLoaded",
        LoadOffset: 0x2c, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "people's names in the nearby list"));

    /// <summary><c>PCParamTable.bin</c> (#1917), whose load is at <c>+0x68</c>: its global <c>0x2eebc68</c> is the one
    /// the Royal Virtues' threshold getter <c>0x8990e0</c> reads, and <c>0x8994a0</c> fills it from that file
    /// (docs/findings/royal-virtues-screen-is-field-scene-4-static.md).</summary>
    public static DataTableRead VirtueTable() => new(new(
        "virtue table", [GameBuilds.Steam18330018], "ResourceTablesLoaded",
        LoadOffset: 0x68, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the Royal Virtues ranks"));

    public GlobalSpec Global { get; }

    public void Locate(nint address) => global = address;

    /// <summary>Fills <paramref name="buffer"/> from entry <paramref name="index"/> of <paramref name="size"/> bytes;
    /// false when unknown or unreadable.</summary>
    public bool ReadEntry(int index, int size, Span<byte> buffer)
    {
        if (global == 0 || index < 0 || ModuleMemoryReader.ReadPointer(global) is not { } table || table == 0 ||
            ModuleMemoryReader.ReadPointer(table + Entries) is not { } entries || entries == 0)
        {
            return false;
        }
        return ModuleMemoryReader.ReadBytes(entries + FirstEntry + (nint)index * size, buffer);
    }
}

/// <summary>The game memory <see cref="GameNames"/> reads, from the three globals above.</summary>
internal sealed class GameNameMemory(GameDataRead data, DataTableRead characters, DataTableRead followers)
    : IGameNameMemory
{
    // FollowerTable.bin entries are 0x1e bytes; the character number is the ushort at +0 (0xa01bc0).
    private const int FollowerSize = 0x1e;

    public byte[]? CharacterEntry(int character)
    {
        var entry = new byte[Core.Messages.CharacterEntry.Size];
        return character is >= 0 and <= Core.Messages.CharacterEntry.Last &&
            characters.ReadEntry(character, Core.Messages.CharacterEntry.Size, entry)
            ? entry
            : null;
    }

    public int? FollowerCharacter(int follower)
    {
        var number = new byte[2];
        return follower is >= 0 and <= GameNames.LastFollower && followers.ReadEntry(follower, FollowerSize, number)
            ? number[0] | number[1] << 8
            : null;
    }

    public bool? StoryFlag(int flag) => data.StoryFlag(flag);

    public byte[]? TypedName(TypedName name) => data.TypedName(name);
}

/// <summary>The followers' ranks as the game data block holds them (#199), read through <see cref="GameDataRead"/>
/// only.</summary>
internal sealed class FollowerRanksMemory(GameDataRead data) : Core.Menus.IFollowerRanks
{
    public int? RankOf(int follower) => data.FollowerRank(follower);
}
