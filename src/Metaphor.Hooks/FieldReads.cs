using System.Buffers.Binary;
using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Messages;
using Metaphor.Features.Field;

namespace Metaphor.Hooks;

/// <summary>The field around the player (#181), read on the press from the game's unit manager and copied into plain
/// values. On game build 548ddc95… (Steam build 18330018): the manager is <c>M = [fldWorld+0x20]</c>, the player
/// <c>[M]</c> with its position at <c>+0x80</c> and facing quaternion at <c>+0x90</c>; the camera
/// <c>[[fldWorld+0x10]]</c> with its eye at <c>+0x60</c> and look-at at <c>+0x70</c>; each list's <c>begin</c> and
/// <c>end</c> sit at fixed offsets in <c>M</c> and every unit's position at <c>+0x80</c>; free roam is the scene
/// <c>[[[fldScene_Root]+0x10]+0x10]</c> of class <c>fldScene_Idle</c>; the map id is <c>fldDatabase+0x48</c>
/// (docs/findings/field-position-facing-map-static.md, field-units-names-exits-static.md,
/// field-nearby-unit-names-static.md, field-player-frame-hook-static.md). A person's character name is read only for NpcID kind 7,
/// whose index sits in the unit; a person's and a door's label hash (#687) for kinds 0, 1, 5, 6 and 7 and every door
/// (docs/findings/field-people-and-door-labels-static.md, field-follower-layout-names-kind-5-static.md,
/// field-quest-npc-layout-names-kind-1-static.md). Every read goes through
/// <see cref="ModuleMemoryReader"/>; nothing is hooked, called or written. <paramref name="devMode"/> adds the field
/// enemies' AI state and HP to their log fields (<see cref="FieldEnemyCapture"/>).</summary>
internal sealed class FieldMemory(
    FieldGlobal world, FieldGlobal sceneRoot, FieldGlobal database, FieldGlobal followers, FieldGlobal quests,
    DataTableRead people, GameNames names, MenusOpenRead menus, DialogueWindowPointer window, GameDataRead data,
    DevMode devMode) : IFieldReads
{
    private const string IdleScene = "fldScene_Idle@fld@app";
    // Manager, Position and MaxPerList are internal for the capture build's reads (CaptureProbes).
    internal const int Manager = 0x20;
    internal const int Position = 0x80;
    private const int Facing = 0x90;
    private const int CameraManager = 0x10;
    private const int CameraEye = 0x60;
    private const int CameraLookAt = 0x70;
    private const int MapIdOffset = 0x48;
    // 0x5ab030 returns this int when it isn't -1; otherwise it reads a table through .text1, which stays unread.
    private const int DoorReachOffset = 0x58;
    internal const int MaxPerList = 1024;

    private readonly CallerAddress module = new();
    private readonly FieldUnitReads unitReads = new(people, names, FieldEnemyCapture.For(devMode));
    // The idle scene's vtable once its class name has matched; a pointer-sized field is read and written whole.
    private nint idleVtable;
    private FieldUnitScan? scan;

    public bool InFreeRoam() =>
        !menus.IsOpen() && window.Read() is null or 0 && SceneIsIdle();

    // The player's input-lock word, a 32-bit read at +0x34CC, non-zero while the game holds the controls: seen at 128, 8,
    // 1026 and 262144 with the idle scene still reading as free roam in the session logs of 2026-11-29 to 2026-12-01
    // (game build 548ddc95, Steam 18330018). Only read behind field.lockPause, via InputLockGate.
    public bool InputLocked() => InputLockState() is true;

    public bool? InputLockState() =>
        UnitManager() is { } manager && ModuleMemoryReader.ReadPointer(manager) is { } player && player != 0 &&
        ModuleMemoryReader.ReadInt32(player + 0x34CC) is { } word ? word != 0 : null;

    // #702's probe, for the message log, so dev mode only: the player's input-lock count (+0x34CC, what
    // FldPlayerIsInputLock reads) and action flags (+0x34C8), both read as raw 32-bit values, on game build 548ddc95
    // (Steam 18330018) (docs/raw-sources/field-state-and-map-2026-11-16.md, field-state-map-session6-2026-11-17.md).
    public string? PlayerLocks() =>
        UnitManager() is { } manager && ModuleMemoryReader.ReadPointer(manager) is { } player && player != 0
            ? string.Create(CultureInfo.InvariantCulture,
                $"lock34CC={Number(ModuleMemoryReader.ReadInt32(player + 0x34CC))} " +
                $"action34C8={Number(ModuleMemoryReader.ReadInt32(player + 0x34C8))}")
            : null;

    public int? MapId() =>
        database.Object() is { } db ? ModuleMemoryReader.ReadInt32(db + MapIdOffset) : null;

    // Which lists a read walks, and the one manager read it shares with ReadOptIn (#1179).
    public FieldView? Read() => Read(wholeArea: false);

    // Every unit of the map's lists (#2526): the same reads as Read's, without the distance cut.
    public FieldView? ReadArea() => Read(wholeArea: true);

    private FieldView? Read(bool wholeArea) => Scan().Read(
        manager => PoseAt((nint)manager),
        (pose, units) =>
        {
            int? doorValue = database.Object() is { } db &&
                ModuleMemoryReader.ReadInt32(db + DoorReachOffset) is { } value && value != -1 ? value : null;
            return new FieldView(
                pose.X, pose.Y, pose.Z, pose.Heading, units, doorValue, MapId(), pose.CameraHeading, pose.CameraPitch);
        },
        wholeArea);

    // The pickups and objects apart from Read's lists, so that only OptInListsGate reads them and only while
    // field.pickups or field.examineObjects is on (#1127, #949): with one off, none of its list is read.
    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => Scan().ReadOptIn(around, lists);

    // The beacon's poll (#183): the same reads as Read's player, and no allocation.
    public FieldPose? ReadPose() => UnitManager() is { } manager ? PoseAt(manager) : null;

    private FieldPose? PoseAt(nint manager)
    {
        if (Pose(manager) is not { } pose)
        {
            return null;
        }
        var (heading, pitch) = Camera();
        return pose with { CameraHeading = heading, CameraPitch = pitch };
    }

    // Made on first use, since its reads are this instance's; one instance is kept, so its last view is.
    private FieldUnitScan Scan() => LazyInitializer.EnsureInitialized(ref scan, () => new FieldUnitScan(
        () => UnitManager(),
        (manager, kind, begin, player, within, into) => ReadList((nint)manager, kind, begin, player, within, into),
        manager => ObjectLinks((nint)manager)));

    // The objects the pickups link to (#1713): each fldGmcGather's link at +0x28c4 names the fldGmcObject whose layout
    // index (+0x2888) matches, as 0x69b5c0 reads it on game build 548ddc95 (Steam 18330018;
    // docs/findings/field-gather-points-and-taken-state-static.md, static; every pickup read in memory so far had -1).
    private static HashSet<string> ObjectLinks(nint manager)
    {
        var links = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unit in Units(manager, FieldUnitScan.PickupList))
        {
            if (FieldUnitReads.ObjectId(ModuleMemoryReader.ReadInt32(unit + GatherPoint.LinkOffset)) is { } id)
            {
                links.Add(id);
            }
        }
        return links;
    }

    // The unit pointers of the list beginning at begin in the manager, at most MaxPerList, none when unreadable.
    private static nint[] Units(nint manager, int begin)
    {
        if (ModuleMemoryReader.ReadPointer(manager + begin) is not { } first ||
            ModuleMemoryReader.ReadPointer(manager + begin + 8) is not { } end || first == 0 || end < first)
        {
            return [];
        }
        var pointers = new byte[(int)Math.Min((end - first) / 8, MaxPerList) * 8];
        if (!ModuleMemoryReader.ReadBytes(first, pointers))
        {
            return [];
        }
        return [.. Enumerable.Range(0, pointers.Length / 8)
            .Select(i => (nint)BinaryPrimitives.ReadInt64LittleEndian(pointers.AsSpan(i * 8))).Where(unit => unit != 0)];
    }

    // The camera object [[fldWorld+0x10]+0x0], its eye at +0x60 and look-at at +0x70: the session-6 reader's chain, its
    // view heading that of look-at − eye and its pitch (#828) that vector's angle above the ground, since moving the
    // camera up and down moves the eye's height (docs/raw-sources/field-position-camera-session6-2026-11-17.md; the
    // static lead FldCameraGetRelativeToPlayerDir_Yaw 0x8d8870 in docs/raw-sources/field-position-2026-11-16.md).
    // Read only; the mod never writes the camera (#823).
    private (double? Heading, double? Pitch) Camera()
    {
        if (world.Object() is not { } fieldWorld ||
            ModuleMemoryReader.ReadPointer(fieldWorld + CameraManager) is not { } cameras || cameras == 0 ||
            ModuleMemoryReader.ReadPointer(cameras) is not { } camera || camera == 0 ||
            Vector(camera + CameraEye) is not { } eye || Vector(camera + CameraLookAt) is not { } lookAt)
        {
            return (null, null);
        }
        return CameraFrame.Camera(eye, lookAt);
    }

    private nint? UnitManager() =>
        world.Object() is { } fieldWorld && ModuleMemoryReader.ReadPointer(fieldWorld + Manager) is { } manager &&
        manager != 0 ? manager : null;

    private static FieldPose? Pose(nint manager)
    {
        if (ModuleMemoryReader.ReadPointer(manager) is not { } player || player == 0 ||
            Vector(player + Position) is not { } at ||
            ModuleMemoryReader.ReadVector4(player + Facing) is not (float x, float y, float z, float w))
        {
            return null;
        }
        // The session-6 reader's heading (docs/findings/field-position-facing-map-static.md).
        var heading = Math.Atan2(2 * (x * z + w * y), 1 - 2 * (x * x + y * y));
        return new FieldPose(at.X, at.Y, at.Z, heading);
    }

    private bool SceneIsIdle()
    {
        if (sceneRoot.Object() is not { } root || ModuleMemoryReader.ReadPointer(root + 0x10) is not { } holder ||
            holder == 0 || ModuleMemoryReader.ReadPointer(holder + 0x10) is not { } scene || scene == 0 ||
            ModuleMemoryReader.ReadPointer(scene) is not { } vtable)
        {
            return false;
        }
        // A vtable names its class for as long as the module is loaded, so once the idle scene's is known the beacon's
        // polls (#183) compare it instead of reading the class name again.
        if (vtable != 0 && vtable == idleVtable)
        {
            return true;
        }
        var idle = RttiName.Of(
            scene,
            module.ModuleBase,
            module.ModuleSize,
            address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address),
            address => ModuleMemoryReader.ReadAnsiString((nint)address, 128)) == IdleScene;
        if (idle)
        {
            idleVtable = vtable;
        }
        return idle;
    }

    private void ReadList(
        nint manager, FieldKind kind, int begin, (float X, float Y, float Z) player, double within, List<FieldUnit> units)
    {
        // The map's saved door lock states, read once for all its doors, when the first one near is met (#2056).
        SavedDoorList? savedDoors = null;
        var savedRead = false;
        foreach (var unit in Units(manager, begin))
        {
            if (Vector(unit + Position) is not { } at)
            {
                continue;
            }
            var dx = at.X - player.X;
            var dz = at.Z - player.Z;
            // Only what the asker can say: a poll's units stop at the nearby list's longest radius (the setting, #931),
            // so far ones' names aren't read; the area overview's go on to the whole map (#2526).
            if (dx * dx + dz * dz > within * within)
            {
                continue;
            }
            var taken = false;
            if (kind == FieldKind.Pickup)
            {
                // Only a pickup whose taken bit reads (#950): a linked one, or one mid-load at row -1, isn't said.
                if (FieldUnitReads.Gather(unit, database, data) is not { Taken: { } isTaken })
                {
                    continue;
                }
                taken = isTaken;
            }
            var (name, raw, id) = unitReads.Identify(kind, unit);
            var opened = false;
            if (kind == FieldKind.Chest)
            {
                // Its opened bit (#1306), logged with the unit so a by-ear session can check it against the chest; an
                // unread one is said as a chest, as before. OpenedChestsGate keeps it only while its setting is on.
                var chest = FieldUnitReads.Treasure(unit, database, data);
                opened = chest.Opened == true;
                raw += string.Create(CultureInfo.InvariantCulture,
                    $" treasureBit={Number(chest.Bit)} opened={(chest.Opened is { } o ? (o ? "1" : "0") : "?")}");
            }
            var stunned = kind == FieldKind.Enemy && FieldUnitReads.EnemyStunned(unit);
            int? aiState = null, aiRequested = null;
            EnemySight? sight = null;
            // Every build (#696): the strike callouts passed by ear on 2026-11-24 and read this HP in play too.
            var hp = kind == FieldKind.Enemy ? EnemyHp(unit) : null;
            // Every build (#1704): the awareness cue (#649) and the enemy pulse (#693) passed by ear on 2026-12-05 (run
            // 3) and ship on. Bounded reads through ModuleMemoryReader, as the HP above; the log record stays dev-mode only.
            if (kind == FieldKind.Enemy)
            {
                (aiState, aiRequested) = FieldEnemyReads.Ai(unit, address => ModuleMemoryReader.ReadPointer((nint)address),
                    address => ModuleMemoryReader.ReadInt32((nint)address));
                // Its sight zone 1 (#693): the pulse quickens while the player is inside it
                // (docs/findings/field-enemy-sight-sector-angle-static.md).
                sight = FieldEnemyReads.Sight(unit, address => ModuleMemoryReader.ReadPointer((nint)address),
                    (address, into) => ModuleMemoryReader.ReadBytes((nint)address, into));
            }
            var talk = kind == FieldKind.Person && FieldUnitReads.TalkPrompt(unit);
            int? prompt = null;
            if (kind == FieldKind.Person)
            {
                // Logged with the unit, so a by-ear session can check the byte and the prompt type (#949) against the
                // prompt on screen. CheckPromptsGate keeps a check only while field.checkPrompts is on.
                prompt = FieldUnitReads.Prompt(unit, database);
                raw += (talk ? " talk=1" : " talk=0") + " prompt=" + Number(prompt);
            }
            // The label hash the game's tables name a person or door by (#687), logged with the unit so a by-ear session
            // can check it against the name said. GameNamesGate says it only while its setting is on.
            var nameKey = kind switch
            {
                FieldKind.Person => unitReads.PersonLabel(unit, database, followers, quests),
                FieldKind.Door => FieldUnitReads.DoorLabel(unit, database),
                _ => null,
            };
            if (kind is FieldKind.Person or FieldKind.Door)
            {
                raw += " label=" + (nameKey ?? "?");
            }
            // Its open and lock state (#2056), logged with the unit; said only by DoorAhead, while its setting is on.
            DoorState? door = null;
            if (kind == FieldKind.Door)
            {
                if (!savedRead)
                {
                    (savedDoors, savedRead) = (FieldUnitReads.SavedDoors(database, data), true);
                }
                var state = FieldUnitReads.Door(unit, savedDoors);
                door = state;
                raw += " " + state.Log;
            }
            units.Add(new FieldUnit(kind, at.X, at.Y, at.Z, name, raw, id, Stunned: stunned, AiState: aiState,
                AiRequested: aiRequested, Hp: hp, Taken: taken, Sight: sight, Opened: opened, TalkPrompt: talk,
                CheckPrompt: NpcPrompt.IsCheck(prompt), NameKey: nameKey, ListenPrompt: NpcPrompt.IsListen(prompt),
                Door: door, Encounter: kind == FieldKind.Enemy ? FieldUnitReads.EnemyEncounter(unit) : null));
        }
    }

    // The enemy's current HP, the u32 at [enemy+0x34e0]+0xc (fldChara::vf14, 0x645110, through 0x3e60f0, on game build
    // 548ddc95, Steam 18330018; docs/findings/field-enemy-strikes-and-notice-static.md), or null when unreadable. The
    // offsets are constants, compiled in, so without dev mode nothing calls a FieldEnemyState member
    // (DevOnlyFieldEnemyStateTests).
    private static int? EnemyHp(nint unit) =>
        ModuleMemoryReader.ReadPointer(unit + FieldEnemyState.StatsOffset) is { } stats && stats != 0
            ? ModuleMemoryReader.ReadInt32(stats + FieldEnemyState.HpOffset)
            : null;

    private static string Number(int? value) => FieldUnitReads.Number(value);

    private static (float X, float Y, float Z)? Vector(nint address)
    {
        if (ModuleMemoryReader.ReadVector3(address) is not (float x, float y, float z))
        {
            return null;
        }
        return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z) ? (x, y, z) : null;
    }
}
