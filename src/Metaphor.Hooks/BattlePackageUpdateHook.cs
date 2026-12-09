using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Battle;

namespace Metaphor.Hooks;

/// <summary>The battle package's per-frame update (#750), <c>void (Package* this, float seconds)</c> at <c>0x21e1c0</c> in
/// <c>.ecode</c>, a full function body with one caller, the battle task's update
/// (docs/findings/battle-enemy-list-order-and-update-hook-static.md, build 548ddc95…). Observed before the original
/// runs; each call hands the package to <see cref="BattleEnemyWatch"/>, which reads the enemy count, and walks the enemy
/// list only when it may have changed, with each enemy unit's world X for its place on screen (#1447). Reads through
/// <see cref="ModuleMemoryReader"/> only, never writes or calls. The float travels in <c>xmm1</c>, which the shape passes on untouched. First built and reviewed on the closed
/// <c>247-battle</c> branch (commit <c>8be3b86</c>, #251). In a Debug build each list it hands on is logged, one line per
/// enemy, so a by-ear run can match list order against the screen.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class BattlePackageUpdateHook : IGameHook, IObserves2WithDouble
{
    private readonly BattleEnemyWatch watch;
    private readonly BattleHeartbeat package;
    private readonly BattleRoundWatch? rounds;

    public BattlePackageUpdateHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        package = services.BattleScene.Package;
        // The round (#257, #262): the package's flags, player turns and its Gui's Auto Battle byte, read only and only
        // while a feature wants it, as its setting is on (docs/findings/battle-auto-battle-and-retry-state-static.md).
        rounds = services.BattleRounds is { } observer
            ? new BattleRoundWatch(
                observer, address => ModuleMemoryReader.ReadPointer((nint)address),
                address => ModuleMemoryReader.ReadInt32((nint)address))
            : null;
        var enemies = services.Log is { } log
            ? new LoggedEnemies(services.BattleEnemies, services.BattleParty, log, SignatureName, services.TargetMoveProbe)
            : services.BattleEnemies;
        watch = new BattleEnemyWatch(
            enemies, () => Environment.TickCount64,
            address => ModuleMemoryReader.ReadPointer((nint)address),
            address => ModuleMemoryReader.ReadInt32((nint)address),
            // Each enemy unit's world X (#1447, docs/findings/battle-enemy-screen-x-on-the-unit.md), read as its bits.
            address => ModuleMemoryReader.ReadInt32((nint)address) is { } bits
                ? BitConverter.Int32BitsToSingle(bits)
                : null);
    }

    public string SignatureName => "BtlPackageUpdate";

    public void Observe(nint first, double second)
    {
        // Each frame also beats the battle scene's fallback (#1254) for a battle with no field scene.
        package.Beat();
        watch.Frame(first);
        rounds?.Frame(first);
    }

    // Debug builds: each enemy's list index, record and HP, then the list goes on to the target-move probe (#253) and
    // the feature.
    private sealed class LoggedEnemies(
        IBattleEnemyObserver next, IBattleUnits units, MessageLog log, string function, TargetMoveProbe? probe)
        : IBattleEnemyObserver
    {
        private const int HeadLength = 0x60;

        public void Enemies(long package, IReadOnlyList<long> records) => Enemies(package, records, null);

        // With each enemy's place on screen from the left (#1447), or "-" when unread.
        public void Enemies(long package, IReadOnlyList<long> records, IReadOnlyList<int>? places)
        {
            var placed = places is null ? "-" : string.Join(',', places);
            log.Requested(function, string.Create(CultureInfo.InvariantCulture,
                $"package=0x{package:x} enemies={records.Count} places={placed}"));
            for (var i = 0; i < records.Count; i++)
            {
                // The record's first bytes too, to find its enemy id (EnemyName serial minus 122, #739) and the
                // conditions at +0x1c offline (#164, #255).
                var head = new byte[HeadLength];
                var bytes = records[i] != 0 && ModuleMemoryReader.ReadBytes((nint)records[i], head)
                    ? Convert.ToHexString(head)
                    : "unread";
                log.Requested(function, string.Create(CultureInfo.InvariantCulture,
                    $"enemy index={i} record=0x{records[i]:x} hp={units.Hp(records[i])} mp={units.Mp(records[i])} head={bytes}"));
            }
            probe?.Enemies(package, records);
            next.Enemies(package, records, places);
        }
    }
}
