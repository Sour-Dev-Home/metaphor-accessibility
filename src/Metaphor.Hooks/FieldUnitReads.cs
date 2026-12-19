using System.Buffers.Binary;
using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Messages;
using Metaphor.Features.Field;

namespace Metaphor.Hooks;

/// <summary>What one field unit is and its state (#181, #1381): its name, log fields and names-table id, and the
/// per-kind reads (an enemy's stun, a person's talk prompt, a pickup's and a chest's state), on game build
/// 548ddc95… (Steam build 18330018). <see cref="FieldMemory"/> walks the lists; this reads each unit it finds. Every
/// read goes through <see cref="ModuleMemoryReader"/>; nothing is hooked, called or written. <paramref name="enemies"/>,
/// made in dev mode only, adds an enemy's AI state and HP to its log fields; null in a player's run.</summary>
internal sealed class FieldUnitReads(DataTableRead people, GameNames names, FieldEnemyCapture? enemies)
{
    // fldNpc: the NpcID kind at +0x3630 and, for kind 7, the NpcID index at +0x365c (FldNpcGetCharaID's 0x67a650).
    private const int NpcBlock = 0x3630;
    private const int NpcBlockSize = 0x30;
    private const int NpcDirectKind = 7;
    private const int NpcDirectIndex = 0x2c;
    // The model id at +0x3634 that fldNpc::vf5 (0x67b9e0) sets for every kind; logged only, to learn whether it tells a
    // character from an object that talks (#687; docs/findings/field-npc-kinds-objects-static.md).
    private const int NpcModel = 0x4;
    // fldNpc's talk-prompt byte, 1 while the game's talk prompt is on the person (#1168): TalkPrompt below.
    private const int NpcTalkPrompt = 0x3748;
    // A gimmick's layout index (doors, chests and objects), which FldGimmickLayoutName (0x697a70) looks up
    // (docs/raw-sources/field-actors-2026-11-16.md): the names table's object id. Stable across loads is [NEEDS
    // VERIFICATION]. Internal for the capture build's reads (CaptureProbes).
    internal const int GimmickLayout = 0x2888;
    // NpcID.bin: 0x20-byte entries, up to 0x99d, the CharaID index a u16 at +0x4 (0xffff for none).
    private const int NpcEntrySize = 0x20;
    private const int NpcLast = 0x99d;
    // fldEnemy's u16 at +0x3634 indexes the enemy row (FldEnemyGetEnemyID's 0x65f8c0): logged, and the enemy's
    // encounter for the weaknesses line (#2211, EnemyEncounter).
    private const int EnemyRow = 0x3634;
    // fldEnemy's break byte, 1 while stunned: what FldEnemyIsBreak (0x8dc160) returns (#772;
    // docs/findings/enemy-stun-break-and-battle-condition-static.md). That it is the stun the player sees is [NEEDS
    // VERIFICATION]; it is said only behind the testing setting field.stunCallouts.
    private const int EnemyBreak = 0x36d0;
    // fldGmcDoor's link row index (FldDoorGetLinkFlag_ED's 0x699c00), -1 for none; logged only.
    private const int DoorLink = 0x28c4;

    public (string? Name, string Raw, string? Id) Identify(FieldKind kind, nint unit)
    {
        switch (kind)
        {
            case FieldKind.Person:
                var block = new byte[NpcBlockSize];
                if (!ModuleMemoryReader.ReadBytes(unit + NpcBlock, block))
                {
                    return (null, "npc=?", null);
                }
                var npcKind = BinaryPrimitives.ReadInt32LittleEndian(block);
                var index = BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(NpcDirectIndex));
                int? chara = null;
                var entry = new byte[NpcEntrySize];
                if (npcKind == NpcDirectKind && index is >= 0 and <= NpcLast && people.ReadEntry(index, NpcEntrySize, entry))
                {
                    chara = BinaryPrimitives.ReadUInt16LittleEndian(entry.AsSpan(4));
                }
                var model = BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(NpcModel));
                var source = NpcSource(npcKind) is { } at ? BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(at)) : (int?)null;
                var raw = string.Create(CultureInfo.InvariantCulture,
                    $"npcKind={npcKind} npcIndex={index} source={Number(source)} model={model} chara={chara?.ToString(CultureInfo.InvariantCulture) ?? "?"}");
                var id = source is { } row and >= 0 and <= 0xffff
                    ? string.Create(CultureInfo.InvariantCulture, $"npc-{npcKind}-{row}") : null;
                return (chara is { } character ? names.Character(character) : null, raw, id);
            case FieldKind.Enemy:
                var enemyRow = string.Create(CultureInfo.InvariantCulture,
                    $"enemyRow={Number(EnemyEncounter(unit))} break={(EnemyStunned(unit) ? 1 : 0)}");
                // Dev mode only (#649): the AI state and HP are logged to settle #649's and #696's leads in a session,
                // and never in a player's run (DevOnlyFieldEnemyStateTests).
                if (enemies is not null)
                {
                    enemyRow += " " + enemies.Describe(unit);
                }
                return (null, enemyRow, null);
            case FieldKind.Door:
                var doorLayout = ModuleMemoryReader.ReadInt32(unit + GimmickLayout);
                return (null, string.Create(CultureInfo.InvariantCulture,
                    $"link={Number(ModuleMemoryReader.ReadInt32(unit + DoorLink))} layout={Number(doorLayout)}"),
                    LayoutId("door", doorLayout));
            case FieldKind.Chest:
                var chestLayout = ModuleMemoryReader.ReadInt32(unit + GimmickLayout);
                return (null, string.Create(CultureInfo.InvariantCulture, $"layout={Number(chestLayout)}"),
                    LayoutId("chest", chestLayout));
            case FieldKind.Pickup:
                return (null, string.Create(CultureInfo.InvariantCulture,
                    $"row={Number(ModuleMemoryReader.ReadInt32(unit + GatherPoint.RowOffset))}"), null);
            case FieldKind.Examinable:
                // An fldGmcObject's layout index at +0x2888, which a linked gather point matches on game build 548ddc95
                // (Steam 18330018; docs/findings/field-gather-points-and-taken-state-static.md, static only), so the
                // names table can key it (#949). Seen in memory, and its +0x80 position kept current, are [NEEDS
                // VERIFICATION]: the by-ear check of field.examineObjects logs both with I.
                var objectLayout = ModuleMemoryReader.ReadInt32(unit + GimmickLayout);
                return (null, string.Create(CultureInfo.InvariantCulture, $"layout={Number(objectLayout)}"),
                    ObjectId(objectLayout));
            default:
                return (null, "", null);
        }
    }

    // A person's talk-prompt byte (#1168): fldNpc::vf3 (0x67d020) sets it to 1 once the game's talk prompt is theirs
    // and clears it when their talk test fails or the prompt goes to someone else, on game build 548ddc95 (Steam
    // 18330018; docs/findings/field-npc-talk-prompt-flag-static.md). Read-only; unread is false.
    public static bool TalkPrompt(nint unit)
    {
        var value = new byte[1];
        return ModuleMemoryReader.ReadBytes(unit + NpcTalkPrompt, value) && value[0] != 0;
    }

    // The enemy's encounter (#2211): the u16 at +0x3634, as the dev log's enemyRow, or null when unreadable. A bounded
    // read through ModuleMemoryReader, as the HP and break byte.
    public static int? EnemyEncounter(nint unit) => ModuleMemoryReader.ReadInt32(unit + EnemyRow) & 0xffff;

    // The break byte read whole; any value but 1 (or an unreadable one) is not stunned.
    public static bool EnemyStunned(nint unit)
    {
        var value = new byte[1];
        return ModuleMemoryReader.ReadBytes(unit + EnemyBreak, value) && value[0] == 1;
    }

    /// <summary>The pickup at <paramref name="unit"/>'s row, link and taken bit (#949, #950), through the field database
    /// and the flag banks, both build-checked globals (<see cref="GatherPoint"/>).</summary>
    internal static GatherState Gather(nint unit, FieldGlobal database, GameDataRead data) =>
        GatherPoint.Read(unit, database.Object(), data.FlagBanks(),
            address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address),
            ReadByte);

    /// <summary>The chest at <paramref name="unit"/>'s row and opened bit (#1306), through the same build-checked
    /// globals (<see cref="TreasureBox"/>).</summary>
    internal static TreasureState Treasure(nint unit, FieldGlobal database, GameDataRead data) =>
        TreasureBox.Read(unit, database.Object(), data.FlagBanks(),
            address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address),
            ReadByte);

    /// <summary>Where the game keeps the lock states of the doors on the player's map (#2056), through the same
    /// build-checked globals (<see cref="DoorReads"/>); null when unread.</summary>
    internal static SavedDoorList? SavedDoors(FieldGlobal database, GameDataRead data) =>
        DoorReads.DoorsOfMap(database.Object(), data.FlagBanks(),
            address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address));

    /// <summary>The door at <paramref name="unit"/>'s open and lock state (#2056, <see cref="DoorReads"/>).</summary>
    internal static DoorState Door(nint unit, SavedDoorList? saved) =>
        DoorReads.Read(unit, saved,
            address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address),
            ReadByte);

    /// <summary>The person at <paramref name="unit"/>'s prompt type (#949), through the field database, a build-checked
    /// global (<see cref="NpcPrompt"/>); null when unread.</summary>
    internal static int? Prompt(nint unit, FieldGlobal database) =>
        NpcPrompt.Read(unit, database.Object(),
            address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address));

    /// <summary>The <c>NpcName.msg</c> label hash of the person at <paramref name="unit"/> (#687): their NpcID index
    /// through the field database, for kind 5 the follower layout (#1404) or for kind 1 the quest NPC layout, all
    /// build-checked globals, then that entry's hash, or its CharaID's <c>CharaName.msg</c> one when it has none
    /// (<see cref="FieldNameKeys.PersonKey"/>); null when they have none or it is unread.</summary>
    internal string? PersonLabel(nint unit, FieldGlobal database, FieldGlobal followers, FieldGlobal quests)
    {
        if (FieldNameKeys.NpcIdIndex(unit, database.Object(), followers.Object(), quests.Object(),
                address => ModuleMemoryReader.ReadPointer((nint)address),
                address => ModuleMemoryReader.ReadInt32((nint)address)) is not { } index)
        {
            return null;
        }
        var entry = new byte[FieldNameKeys.NpcEntrySize];
        return people.ReadEntry(index, FieldNameKeys.NpcEntrySize, entry)
            // The protagonist goes by his typed name, which no label holds, so he gets no key here.
            ? FieldNameKeys.PersonKey(entry,
                character => character == GameNames.HeroCharacter ? null : names.CharacterLabel(character))
            : null;
    }

    /// <summary>The label hash of the door at <paramref name="unit"/>'s link row (#687), through the field database
    /// (<see cref="FieldNameKeys"/>); null when it has none or it is unread.</summary>
    internal static string? DoorLabel(nint unit, FieldGlobal database) =>
        FieldNameKeys.DoorLabel(unit, database.Object(), address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address),
            (address, into) => ModuleMemoryReader.ReadBytes((nint)address, into));

    internal static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";

    internal static byte? ReadByte(long address)
    {
        var value = new byte[1];
        return ModuleMemoryReader.ReadBytes((nint)address, value) ? value[0] : null;
    }

    // Where each NpcID kind keeps the index it was made from, from npc+0x3630, as fldNpc::vf5 (0x67b9e0) writes it.
    private static int? NpcSource(int npcKind) => npcKind switch
    {
        0 => 0x8,
        1 => 0xc,
        2 or 3 or 4 => 0x18,
        5 => 0x20,
        6 => 0x28,
        7 => NpcDirectIndex,
        _ => null,
    };

    /// <summary>An object's id from its layout index, as its unit and a pickup's link to it (#1713) both give it.</summary>
    internal static string? ObjectId(int? layout) => LayoutId("object", layout);

    private static string? LayoutId(string prefix, int? layout) => layout is { } index and >= 0 and <= 999_999
        ? string.Create(CultureInfo.InvariantCulture, $"{prefix}-{index}") : null;
}
