using System.Globalization;

namespace Metaphor.Core;

/// <summary>A door's (<c>fldGmcDoor</c>) state as the game holds it (#2056), on game build 548ddc95… (Steam build
/// 18330018; docs/findings/field-door-open-and-lock-state-static.md, static only). Idea: Unseen Desire, a Persona 5
/// Royal accessibility mod (github.com/AquaRose7/unseen-desire, GPL-3.0, commit
/// a849efc9baa7fd12f665f66d782ebe139b64c199, p5r.accessibility/Native/DoorModels.cs lines 6-10), which reads a door the
/// way the game's own prompt does; no code or offset taken.</summary>
/// <param name="Motion">The motion its model plays: 0 at rest, the only one at which the game offers to open it, above 0
/// opening or opened, -1 when its model isn't there or plays none; null when unread.</param>
/// <param name="Lock">The lock state the game keeps for it on this map (<c>FldDoorGetLockState</c>): 1 found locked, 2
/// unlocked, 0 neither, and 0 when the game has no entry for it; null when unread.</param>
/// <param name="Prompt">Whether the game's action prompt is on it; null when unread.</param>
public readonly record struct DoorState(int? Motion, int? Lock, bool? Prompt)
{
    /// <summary>The lock state of a door found locked: its prompt and its map icon then show a locked door.</summary>
    public const int FoundLocked = 1;

    // The motions the scripts ask for are at most 6 (FldDoorSetAnim); a number past this is a bad read, not a motion.
    private const int HighestMotion = 64;

    /// <summary>Whether it is known to be shut. A model that plays no motion isn't: it may not have loaded.</summary>
    public bool Shut => Motion == 0;

    /// <summary>Whether it is known to be opening or opened.</summary>
    public bool Opened => Motion is > 0 and <= HighestMotion;

    /// <summary>Whether it is shut and the game marks it locked.</summary>
    public bool MarkedLocked => Shut && Lock == FoundLocked;

    /// <summary>The state as the message log writes it, <c>?</c> for what is unread.</summary>
    public string Log => string.Create(CultureInfo.InvariantCulture,
        $"motion={Number(Motion)} lock={Number(Lock)} prompt={(Prompt is { } on ? (on ? "1" : "0") : "?")}");

    private static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";
}

/// <summary>Reads <see cref="DoorState"/> from the game's memory through the reads given, writing and calling nothing.
/// The offsets are on game build 548ddc95… (Steam build 18330018), each from the function named beside it
/// (docs/findings/field-door-open-and-lock-state-static.md).</summary>
public static class DoorReads
{
    /// <summary>The byte set once a unit is set up (<c>fldUnit::vf8</c>, <c>0xfec630</c>).</summary>
    public const int Ready = 0xa50;
    /// <summary>The door's model, null until it loads, and the byte set once it has (<c>0x96e750</c> on
    /// <c>door+0x10</c>).</summary>
    public const int Model = 0x28;
    /// <inheritdoc cref="Model"/>
    public const int ModelLoaded = 0xa0;
    /// <summary>The model's motion player (<c>0x1079a40</c>).</summary>
    public const int Player = 0x70;
    /// <summary>In the player's first track, the motion, a <c>u16</c> of bits and the number of the bit that says the
    /// motion is in use (<c>0x108dc10</c>).</summary>
    public const int PlayerMotion = 0x20;
    /// <inheritdoc cref="PlayerMotion"/>
    public const int PlayerUsed = 0x64;
    /// <summary>The byte that is 1 while the game's prompt is on the door (<c>fldGmcDoor::vf3</c>, <c>0x699d50</c>).
    /// </summary>
    public const int PromptOn = 0x28cc;
    /// <summary>The door's layout row, a <c>u64</c>: <see cref="DoorTag"/> in its top 6 bits (<c>FldDoorGetType</c>'s
    /// <c>0x8844f0</c>), the lock states' key in bits 36 to 51 (<c>0x698e00</c>).</summary>
    public const int LayoutRow = 0x20;
    /// <summary>The tag of a door's layout row.</summary>
    public const int DoorTag = 0xe;
    /// <summary>The map the lock states are kept under, in the field database (<c>0x5ab4c0</c>).</summary>
    public const int DatabaseMap = 0x48;
    /// <summary>The saved maps, in the flag banks (<c>0x698e00</c>).</summary>
    public const int SavedMaps = 0xa8;
    /// <summary>In a saved map, a pointer to its map id (<c>0x712400</c>) and its doors (<c>0x698e00</c>).</summary>
    public const int SavedMapId = 0xa0;
    /// <inheritdoc cref="SavedMapId"/>
    public const int SavedDoors = 0x148;
    /// <summary>In the saved doors, their lock states, two bits each in the list's order (<c>0x70feb0</c>).</summary>
    public const int LockBits = 0x110;
    /// <summary>A saved list: its holder, the holder's begin and end, an entry's length and the pointer in it
    /// (<c>0x712570</c>, <c>0x70feb0</c>).</summary>
    public const int ListHolder = 0xa0;
    /// <inheritdoc cref="ListHolder"/>
    public const int ListBegin = 0x10;
    /// <inheritdoc cref="ListHolder"/>
    public const int ListEnd = 0x18;
    /// <inheritdoc cref="ListHolder"/>
    public const int EntryLength = 0x38;
    /// <inheritdoc cref="ListHolder"/>
    public const int EntryPointer = 0x30;

    // A bound that keeps a bad read from becoming a long walk; not the game's own size.
    private const int MaxEntries = 4096;

    /// <summary>The state of the door at <paramref name="door"/>, its lock state from <paramref name="savedDoors"/>
    /// (<see cref="DoorsOfMap"/>), null when those are unread.</summary>
    public static DoorState Read(long door, SavedDoorList? savedDoors, Func<long, long?> readPointer,
        Func<long, int?> readInt32, Func<long, byte?> readByte)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        ArgumentNullException.ThrowIfNull(readByte);
        return new DoorState(
            Motion(door, readPointer, readInt32, readByte), LockOf(door, savedDoors, readPointer, readInt32, readByte),
            readByte(door + PromptOn) is { } prompt ? prompt != 0 : null);
    }

    /// <summary>The doors the game keeps lock states for on the map the player is on, read once for all the doors of a
    /// read; null when unread, with address 0 when it keeps none there.</summary>
    public static SavedDoorList? DoorsOfMap(
        long? database, long? flagBanks, Func<long, long?> readPointer, Func<long, int?> readInt32)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        if (database is not { } db || readInt32(db + DatabaseMap) is not { } map ||
            flagBanks is not { } banks || readPointer(banks + SavedMaps) is not { } maps || maps == 0 ||
            Entries(maps, readPointer) is not var (begin, count))
        {
            return null;
        }
        for (var i = 0; i < count; i++)
        {
            if (readPointer(begin + ((long)i * EntryLength) + EntryPointer) is not { } saved || saved == 0 ||
                readPointer(saved + SavedMapId) is not { } at || at == 0 || readInt32(at) is not { } id)
            {
                return null;
            }
            if (id == map)
            {
                return readPointer(saved + SavedDoors) is { } doors && doors != 0 ? new SavedDoorList(doors) : null;
            }
        }
        return new SavedDoorList(0);
    }

    private static int? Motion(long door, Func<long, long?> readPointer, Func<long, int?> readInt32, Func<long, byte?> readByte)
    {
        if (readByte(door + Ready) is not { } ready || readPointer(door + Model) is not { } model ||
            readByte(door + ModelLoaded) is not { } loaded)
        {
            return null;
        }
        if (ready == 0 || model == 0 || loaded == 0)
        {
            return -1;
        }
        if (readPointer(model + Player) is not { } player)
        {
            return null;
        }
        if (player == 0)
        {
            return -1;
        }
        if (readInt32(player + PlayerUsed) is not { } used)
        {
            return null;
        }
        // The u16 of bits, then the byte that numbers one of them; the game shifts by its low 5 bits.
        return (((used & 0xffff) >> ((used >> 16) & 0x1f)) & 1) == 0 ? -1 : readInt32(player + PlayerMotion);
    }

    private static int? LockOf(long door, SavedDoorList? savedDoors, Func<long, long?> readPointer,
        Func<long, int?> readInt32, Func<long, byte?> readByte)
    {
        if (savedDoors is not { } list || readPointer(door + LayoutRow) is not { } row || row == 0 ||
            readPointer(row) is not { } bits || (int)((ulong)bits >> 58) != DoorTag)
        {
            return null;
        }
        if (list.Address == 0)
        {
            return 0;
        }
        var key = (int)((ulong)bits >> 36) & 0xffff;
        if (Entries(list.Address, readPointer) is not var (begin, count))
        {
            return null;
        }
        for (var i = 0; i < count; i++)
        {
            if (readPointer(begin + ((long)i * EntryLength) + EntryPointer) is not { } saved || saved == 0 ||
                readInt32(saved) is not { } id)
            {
                return null;
            }
            if (id == key)
            {
                return readPointer(list.Address + LockBits) is { } states && states != 0 &&
                    readByte(states + (i >> 2)) is { } value ? (value >> ((i & 3) * 2)) & 3 : null;
            }
        }
        return 0;
    }

    private static (long Begin, int Count)? Entries(long owner, Func<long, long?> readPointer)
    {
        if (readPointer(owner + ListHolder) is not { } holder || holder == 0 ||
            readPointer(holder + ListBegin) is not { } begin || readPointer(holder + ListEnd) is not { } end ||
            begin < 0 || end < begin || (end - begin) % EntryLength != 0 || (end - begin) / EntryLength > MaxEntries ||
            (begin == 0 && end != 0))
        {
            return null;
        }
        return (begin, (int)((end - begin) / EntryLength));
    }
}

/// <summary>Where the game keeps one map's door lock states, 0 for a map it keeps none for.</summary>
public readonly record struct SavedDoorList(long Address);
