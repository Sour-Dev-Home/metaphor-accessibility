using System.Diagnostics.CodeAnalysis;
using Metaphor.Core;
using Metaphor.Core.Menus;
using Metaphor.Features.Field;

namespace Metaphor.Hooks;

/// <summary>The capture probes' poll (dev mode only, ADR 0034): every 250 ms it reads what a by-ear session needs to
/// pin blocked issues' reads, and writes a <see cref="CaptureLines"/> line to the message log when one changes. It
/// reads through <see cref="ModuleMemoryReader"/> only; it hooks, calls and writes nothing, so it needs no build check,
/// like <c>LiveInspector</c>, and it starts after the hooks are in. Every offset is a static lead on game build
/// 548ddc95… (Steam build 18330018), <c>[NEEDS VERIFICATION]</c> until the session reads it:
/// <list type="bullet">
/// <item>#693: the nearest field enemy's sight zone 1, <c>C+0x1c0</c> to <c>C+0x1f8</c> with <c>C = [enemy+0x3110]</c>
/// (docs/findings/field-enemy-sight-zones-static.md), with its AI state (<see cref="FieldEnemyState"/>).</item>
/// <item>#949, #950: the pickups (<c>fldGmcGather</c>) in the list at manager <c>+0x1d8</c>, each one's row
/// <c>+0x28c0</c>, link <c>+0x28c4</c> and, for link -1, its taken bit: bit <c>u32 row+0xc</c> of the bytes at
/// <c>[[[G+0xac368]+0x1f8]+0xa0]</c>, the row <c>[[fldDatabase+0x107d0+0x8] + n×8]</c>
/// (docs/findings/field-gather-points-and-taken-state-static.md; Ghidra 12.2, decompile <c>0x69b5c0</c>,
/// <c>0x70cf20</c>, <c>0x3b0b20</c>, <c>0x58e2f0</c>, 2026-11-24). And the nearest chest's <c>+0x2880</c> block,
/// whole the first time, then its changed bytes (docs/findings/field-units-names-exits-static.md, stop 3).</item>
/// <item>#702: the player's lock words (<see cref="IFieldReads.PlayerLocks"/>) with free roam and the map, on every
/// change rather than only at the beacon's pause and resume.</item>
/// <item>#199: the follower rank array (<see cref="GameDataRead.FollowerRanks"/>).</item>
/// <item>#1092: the purse's money and MAG (<see cref="GameDataRead.Money"/>, <see cref="GameDataRead.Mag"/>;
/// docs/findings/battle-results-rewards-static.md), on every change, to time a battle's money against "Victory".</item>
/// <item>#564: the last Key Configuration choice's rebind state (<see cref="CaptureLines.KeyConfigWait"/>; mode, prompt
/// serial, cell being rebound, device tab, sub-tab, staged binding; docs/findings/key-config-bindings-and-capture-static.md),
/// which no cursor input shows while the game waits for a key.</item>
/// <item>#255, #1092: the game data block's changed words (<see cref="DataBlockChanges"/>), to find where the game keeps
/// the affinities the Analyse page shows and the EXP the results screen awards; no static read found either
/// (docs/findings/battle-results-rewards-static.md).</item>
/// <item>#1091: the lip-sync controller's playing byte at <c>base+0x2ee8a00</c> with its <c>+0x51</c> and <c>+0x54</c>,
/// and the voice-table value at <c>base+0x27b5930</c> (<see cref="CaptureLines.Voice"/>;
/// docs/findings/message-voice-play-path-static.md), on every change, so a session times a voice's end against the
/// mod's speech.</item>
/// </list></summary>
internal sealed class CaptureProbes
{
    private const int PollMilliseconds = 250;
    // How many pickups a poll logs, nearest first, so their change filter never overflows.
    private const int MaxPickups = InputStateChanges.MaxSources / 2;
    private const int MaxChests = 256;
    // #1091: static leads on build 548ddc95… (docs/findings/message-voice-play-path-static.md), [NEEDS VERIFICATION].
    internal const long VoiceControllerRva = 0x2ee8a00;
    private const long VoiceTableRva = 0x27b5930;

    private readonly MessageLog log;
    private readonly IFieldReads field;
    private readonly FieldGlobal world;
    private readonly FieldGlobal database;
    private readonly GameDataRead data;
    private readonly KeyConfigChoice keyConfig;
    private readonly InputStateChanges changes = new();
    private readonly InputStateChanges pickups = new();
    private readonly Dictionary<nint, byte[]> chests = [];
    private readonly byte[] dataBlock = new byte[GameDataRead.DiffedLength];
    private readonly DataBlockChanges dataChanges = new();

    private CaptureProbes(MessageLog log, IFieldReads field, HookServices services)
    {
        this.log = log;
        this.field = field;
        world = services.FieldWorld;
        database = services.FieldDatabase;
        data = services.GameData;
        keyConfig = services.KeyConfigChoice;
    }

    /// <summary>Starts the poll on a background thread, or returns null out of dev mode, or when there's no message log
    /// or field read.</summary>
    public static CaptureProbes? Start(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (!services.DevMode.IsOn || services.Log is not { } log || services.Field is not { } field)
        {
            return null;
        }
        var probes = new CaptureProbes(log, field, services);
        new Thread(probes.Run) { IsBackground = true, Name = "metaphor capture probes" }.Start();
        return probes;
    }

    /// <summary>The R3 rank's unit reads (#935, #1061): <paramref name="units"/>, which in dev mode with a message log
    /// also log what each read (<see cref="ArchetypeCapture"/>).</summary>
    public static IUnitArchetypes Archetypes(IUnitArchetypes units, DevMode devMode, MessageLog? log)
    {
        ArgumentNullException.ThrowIfNull(devMode);
        return devMode.IsOn && log is not null ? new ArchetypeCapture(units, log.Capture) : units;
    }

    private void Run()
    {
        while (true)
        {
            Guarded(Locks);
            Guarded(Ranks);
            Guarded(Purse);
            Guarded(KeyConfigWait);
            Guarded(DataBlock);
            Guarded(Voice);
            if (Manager() is { } manager && field.ReadPose() is { } player)
            {
                Guarded(() => Zone(manager, player));
                Guarded(() => Pickups(manager, player));
                Guarded(() => Chest(manager, player));
            }
            Thread.Sleep(PollMilliseconds);
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "A probe must never stop the poll or reach the game.")]
    private static void Guarded(Action probe)
    {
        try
        {
            probe();
        }
        catch (Exception)
        {
            // A probe that fails this poll tries again on the next.
        }
    }

    private void Write(string key, string line)
    {
        if (changes.Changed(key, line))
        {
            log.Capture(line);
        }
    }

    private void Locks() => Write("locks", CaptureLines.Locks(field.PlayerLocks(), field.InFreeRoam(), field.MapId()));

    private void Ranks()
    {
        if (data.FollowerRanks() is { } ranks)
        {
            Write("ranks", CaptureLines.Ranks(ranks));
        }
    }

    private void Purse() => Write("purse", CaptureLines.Purse(data.Money(), data.Mag()));

    // #1091: the lip-sync controller's +0x50 to +0x57 (0x2ee89b0 + 0x50) and the voice-table value, through
    // ModuleMemoryReader only (docs/findings/message-voice-play-path-static.md).
    private void Voice()
    {
        var controller = new byte[CaptureLines.VoiceControllerLength];
        var moduleBase = ModuleMemoryReader.MainModuleBase();
        Write("voice", CaptureLines.Voice(
            ModuleMemoryReader.ReadAt(moduleBase, VoiceControllerRva, controller) ? controller : [],
            ModuleMemoryReader.ReadInt32(moduleBase + (nint)VoiceTableRva)));
    }

    // #255, #1092: the game data block's changed words since the last poll, through ModuleMemoryReader only.
    private void DataBlock()
    {
        if (data.ReadBlock(dataBlock) && dataChanges.Next(dataBlock) is { } line)
        {
            log.Capture(line);
        }
    }

    // #564: the last Key Configuration choice's rebind state, which no cursor input shows while the game waits for a
    // key. Five 32-bit reads and one 12-byte read at offsets Core names, each through the choice readers below.
    private void KeyConfigWait()
    {
        var choice = keyConfig.Current;
        if (choice == 0)
        {
            return;
        }
        var staged = new byte[3 * sizeof(int)];
        Write("keyconfig", CaptureLines.KeyConfigWait(
            choice, ReadChoiceInt(choice, SettingsPages.KeyConfigModeOffset),
            ReadChoiceInt(choice, KeyConfigTable.PromptOffset),
            ReadChoiceInt(choice, KeyConfigTable.BindingCellOffset),
            ReadChoiceInt(choice, KeyConfigTable.DeviceOffset),
            ReadChoiceInt(choice, KeyConfigTable.SubTabOffset),
            ReadChoiceBytes(choice, KeyConfigTable.StagedOffset, staged) ? staged : []));
    }

    // The Key Configuration choice's only reads (#1397): Core names the offsets, so each reads only when
    // RowReadLimits.Outside passes it inside RowReadLimits.Fields, the limit the cursor hook reads the same owner in; a
    // refused read is null or false, as an unreadable one is. One bounded read through ModuleMemoryReader.
    private static int? ReadChoiceInt(nint choice, int offset) =>
        RowReadLimits.Outside(RowReadLimits.Fields, offset, sizeof(int)) is null
            ? ModuleMemoryReader.ReadInt32(choice + offset)
            : null;

    private static bool ReadChoiceBytes(nint choice, int offset, byte[] into) =>
        RowReadLimits.Outside(RowReadLimits.Fields, offset, into.Length) is null
            && ModuleMemoryReader.ReadBytes(choice + offset, into);

    private void Zone(nint manager, FieldPose player)
    {
        if (Nearest(manager, FieldUnitScan.EnemyList, player) is not { } nearest)
        {
            return;
        }
        var zone = new byte[CaptureLines.ZoneLength];
        if (ModuleMemoryReader.ReadPointer(nearest.Unit + FieldEnemyState.ControllerOffset) is not { } controller ||
            controller == 0 || !ModuleMemoryReader.ReadBytes(controller + CaptureLines.ZoneStart, zone))
        {
            zone = [];
        }
        var ai = FieldEnemyState.Describe(nearest.Unit, address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address));
        Write("zone", CaptureLines.Zone(nearest.Unit, nearest.Distance, ai, zone));
    }

    private void Pickups(nint manager, FieldPose player)
    {
        var near = Units(manager, FieldUnitScan.PickupList)
            .Select(unit => (Unit: unit, At: ModuleMemoryReader.ReadVector3(unit + FieldMemory.Position)))
            .Where(u => u.At is { } at && Distance(at, player) <= Nearby.MaxRadius)
            .OrderBy(u => Distance(u.At!.Value, player))
            .Take(MaxPickups);
        foreach (var (unit, at) in near)
        {
            var (row, link, bit, taken) = FieldUnitReads.Gather(unit, database, data);
            var line = CaptureLines.Pickup(unit, at!.Value.X, at.Value.Z, row, link, bit, taken);
            if (pickups.Changed(line[..line.IndexOf(" at=", StringComparison.Ordinal)], line))
            {
                log.Capture(line);
            }
        }
    }

    private void Chest(nint manager, FieldPose player)
    {
        if (Nearest(manager, FieldUnitScan.ChestList, player) is not { } nearest)
        {
            return;
        }
        var block = new byte[CaptureLines.ChestBlockLength];
        if (!ModuleMemoryReader.ReadBytes(nearest.Unit + CaptureLines.ChestBlockStart, block))
        {
            return;
        }
        if (chests.TryGetValue(nearest.Unit, out var before) && before.AsSpan().SequenceEqual(block))
        {
            return;
        }
        if (chests.Count >= MaxChests)
        {
            chests.Clear();
        }
        chests[nearest.Unit] = block;
        log.Capture(CaptureLines.Chest(nearest.Unit, ModuleMemoryReader.ReadInt32(nearest.Unit + FieldUnitReads.GimmickLayout),
            before ?? [], block));
    }

    private nint? Manager() =>
        world.Object() is { } fieldWorld && ModuleMemoryReader.ReadPointer(fieldWorld + FieldMemory.Manager) is { } manager &&
        manager != 0 ? manager : null;

    private static (nint Unit, double Distance)? Nearest(nint manager, int list, FieldPose player)
    {
        (nint Unit, double Distance)? nearest = null;
        foreach (var unit in Units(manager, list))
        {
            if (ModuleMemoryReader.ReadVector3(unit + FieldMemory.Position) is { } at &&
                Distance(at, player) is var distance && (nearest is null || distance < nearest.Value.Distance))
            {
                nearest = (unit, distance);
            }
        }
        return nearest;
    }

    // A list's units: begin at manager+list, end 8 bytes on, as FieldMemory reads its lists.
    private static List<nint> Units(nint manager, int list)
    {
        var units = new List<nint>();
        if (ModuleMemoryReader.ReadPointer(manager + list) is not { } first ||
            ModuleMemoryReader.ReadPointer(manager + list + 8) is not { } end || first == 0 || end < first)
        {
            return units;
        }
        var count = (int)Math.Min((end - first) / 8, FieldMemory.MaxPerList);
        for (var i = 0; i < count; i++)
        {
            if (ModuleMemoryReader.ReadPointer(first + i * 8) is { } unit && unit != 0)
            {
                units.Add(unit);
            }
        }
        return units;
    }

    private static double Distance((float X, float Y, float Z) at, FieldPose player)
    {
        var dx = at.X - player.X;
        var dz = at.Z - player.Z;
        return Math.Sqrt(dx * dx + dz * dz);
    }
}
