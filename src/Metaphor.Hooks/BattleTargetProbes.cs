using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Battle;

namespace Metaphor.Hooks;

/// <summary>Debug builds only (#253): looks for where the game keeps the battle target. In play on 2026-12-01 every
/// target move played cursor cue 13 from code in <c>.text1</c>, and neither the target cursor's vtable slot 4 nor its
/// layout's focus ran (docs/findings/battle-target-cursor-index-static.md). So on each cue 13 in a battle this snapshots
/// the battle package and each enemy record the package hook last listed, and logs the 4-byte words that changed since
/// the previous cue 13: a word that steps with the cursor is the target. The record length is the party unit's
/// (<c>0x16A8</c>); that enemies' are as long is <c>[NEEDS VERIFICATION]</c>, so every read checks its pages first.
/// Only reads.</summary>
internal sealed class TargetMoveProbe(MessageLog log, IBattleScene scene)
{
    /// <summary>The cursor-move cue every target move played (2026-12-01).</summary>
    public const int CursorMoveCue = 13;

    private const string Function = "TargetMove";
    private const int PackageBytes = 0x1000;
    private const int RecordBytes = 0x16A8;
    private const int Cap = 24;

    private readonly Lock gate = new();
    private long package;
    private long[] records = [];
    private byte[][]? last;

    /// <summary>The package hook's latest enemy list; the next cue starts a new baseline.</summary>
    public void Enemies(long battlePackage, IReadOnlyList<long> enemyRecords)
    {
        ArgumentNullException.ThrowIfNull(enemyRecords);
        lock (gate)
        {
            package = battlePackage;
            records = [.. enemyRecords];
            last = null;
        }
    }

    /// <summary>The list index of the enemy whose record is <paramref name="unit"/>, or null.</summary>
    public int? EnemyIndex(long unit)
    {
        lock (gate)
        {
            var index = Array.IndexOf(records, unit);
            return index < 0 || unit == 0 ? null : index;
        }
    }

    /// <summary>A cue is about to play: on cue 13 in a battle, logs what changed since the last one.</summary>
    public void CueSet(int cue)
    {
        if (cue != CursorMoveCue || !scene.InBattle())
        {
            return;
        }
        long at;
        long[] enemies;
        lock (gate)
        {
            (at, enemies) = (package, records);
        }
        if (at == 0)
        {
            return;
        }
        var now = new byte[enemies.Length + 1][];
        now[0] = Read(at, PackageBytes);
        for (var i = 0; i < enemies.Length; i++)
        {
            now[i + 1] = Read(enemies[i], RecordBytes);
        }
        byte[][]? before;
        lock (gate)
        {
            if (at != package)
            {
                return;
            }
            (before, last) = (last, now);
        }
        if (before is null)
        {
            log.Requested(Function, string.Create(CultureInfo.InvariantCulture,
                $"baseline package=0x{at:x} enemies={enemies.Length}"));
            return;
        }
        // One line per object that changed, so a cue with no change writes nothing.
        if (WordDiff.Describe(before[0], now[0], Cap) is { Length: > 0 } inPackage)
        {
            log.Requested(Function, "package changed=" + inPackage);
        }
        for (var i = 0; i < enemies.Length; i++)
        {
            if (WordDiff.Describe(before[i + 1], now[i + 1], Cap) is { Length: > 0 } inRecord)
            {
                log.Requested(Function, string.Create(CultureInfo.InvariantCulture,
                    $"enemy index={i} record=0x{enemies[i]:x} changed={inRecord}"));
            }
        }
    }

    // Empty when any page is unreadable, so the diff compares nothing.
    private static byte[] Read(long address, int length)
    {
        var bytes = new byte[length];
        return address != 0 && ModuleMemoryReader.ReadBytesAvoidingGuardPages((nint)address, bytes) ? bytes : [];
    }
}

/// <summary>Debug builds only (#253): a unit's affinity to one element, <c>short (unit*, ushort archetype, int
/// element, int flag)</c> at <c>0x3e45a0</c> in <c>.ecode</c> on build 548ddc95… (Steam build 18330018), a full
/// function body (docs/findings/menu-values-party-unit-static.md; its arguments in
/// docs/raw-sources/menu-values-session5-2026-11-17.md). Session 5 logged it 44 times while a target was
/// chosen (docs/raw-sources/battle-inventory-2026-11-17.md), so in a battle this logs the unit, which listed enemy it
/// is, and the calling code: if it follows the cursor, the unit is the target and its caller leads to the target code.
/// A unit is logged again only after <see cref="RepeatMilliseconds"/>, and no line within <see cref="GapMilliseconds"/>
/// of the last, in case the game asks every frame. Only reads: the loader's adapter calls the original first and
/// returns its result (rule 14). Never installs in a Release build.</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true)]
internal sealed class UnitAffinityListener : IGameHook, IObserves4WithResult
{
    /// <summary>How long before the same unit is logged again.</summary>
    public const long RepeatMilliseconds = 250;

    /// <summary>The least time between two lines.</summary>
    public const long GapMilliseconds = 20;

    private readonly MessageLog? log;
    private readonly BattleSceneRead scene;
    private readonly TargetMoveProbe? probe;
    private readonly CallerAddress caller = new();
    private readonly Lock gate = new();
    private nint lastUnit;
    private long lastAt = long.MinValue / 2;

    public UnitAffinityListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        scene = services.BattleScene;
        probe = services.TargetMoveProbe;
    }

    public string SignatureName => "UnitAffinity";

    public void Observe(nint unit, nint archetype, nint element, nint flag, nint result)
    {
        if (log is null || !scene.InBattle())
        {
            return;
        }
        var now = Environment.TickCount64;
        lock (gate)
        {
            if (now - lastAt < GapMilliseconds || (unit == lastUnit && now - lastAt < RepeatMilliseconds))
            {
                return;
            }
            (lastUnit, lastAt) = (unit, now);
        }
        var enemy = probe?.EnemyIndex(unit) is { } index ? index.ToString(CultureInfo.InvariantCulture) : "-";
        log.Requested(SignatureName, string.Create(CultureInfo.InvariantCulture,
            $"unit=0x{unit:x} enemy={enemy} archetype={(ushort)archetype} element={(int)element} flag={(int)flag} result={(short)result} {caller.Find()}"));
    }
}
