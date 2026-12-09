namespace Metaphor.Core.Battle;

/// <summary>Told the battle's enemies (#750): each enemy's unit record, in the battle package's list order, when the
/// list may have changed. A record is an identity only, the one each hit names (<see cref="BattleHit.Target"/>).</summary>
public interface IBattleEnemyObserver
{
    void Enemies(long package, IReadOnlyList<long> records);

    /// <summary>The same list with each enemy's place on screen from the left (#1447), by list index, or null when
    /// unread (<see cref="BattleEnemyList.ScreenPlaces"/>). An observer that passes the list on forwards this one;
    /// the rest ignore the places.</summary>
    void Enemies(long package, IReadOnlyList<long> records, IReadOnlyList<int>? places) => Enemies(package, records);
}

/// <summary>An observer that ignores the enemy list: what the package hook reports to when nothing uses it.</summary>
public sealed class NoBattleEnemies : IBattleEnemyObserver
{
    public void Enemies(long package, IReadOnlyList<long> records)
    {
    }
}

/// <summary>Reads a battle unit's HP and MP from its record (#750, #692): an enemy not yet hit, or a party member's MP.
/// </summary>
public interface IBattleUnits
{
    /// <summary>The unit record's HP now, or null when unreadable.</summary>
    int? Hp(long record);

    /// <summary>The unit record's MP now, or null when unreadable.</summary>
    int? Mp(long record);

    /// <summary>An enemy record's <c>Enemy.TBL</c> row id (#921), or null when unreadable or not read: the <c>u32</c> at
    /// <c>+0x8</c> on build 548ddc95… (docs/findings/battle-enemy-record-table-id-and-start-stun.md).</summary>
    int? TableId(long record) => null;

    /// <summary>A unit record's condition bits (#772), or null when unreadable or not read: the <c>u32</c> at
    /// <c>+0x1c</c> on build 548ddc95… (docs/findings/enemy-stun-break-and-battle-condition-static.md).</summary>
    int? Conditions(long record) => null;

    /// <summary>A unit record's buff stages and turns (#164, #1734), or null when unreadable or not read: the eight
    /// bytes at <see cref="UnitBuffs.StagesOffset"/>, which party members and enemies share on build 548ddc95…
    /// (docs/findings/battle-enemy-unit-record-shares-the-party-layout-static.md).</summary>
    UnitBuffs? Buffs(long record) => null;

    /// <summary>The elements the game's own record says the player knows for <c>Enemy.TBL</c> row
    /// <paramref name="tableId"/> (#255), bit n for <see cref="AffinityElement"/> n, or null when unreadable or not
    /// read (<see cref="Battle.KnownAffinities"/>).</summary>
    int? KnownAffinities(int tableId) => null;
}

/// <summary>Walks the battle package's enemy list (#750), as kept here so it is tested without the game. On build
/// 548ddc95… the list is at package <c>+0x128</c> (head <see cref="HeadAt"/>, count <see cref="CountAt"/>); a node's
/// next is at <c>+0x0</c> and its action at <c>+0x28</c>, the action's unit at <c>+0x30</c> and the unit's record at
/// <c>+0x8</c> (docs/findings/battle-enemy-list-maps-hits-to-slots-static.md). The list holds the encounter's enemies in
/// its slot order, which is not yet known to be the order on screen
/// (docs/findings/battle-enemy-list-order-and-update-hook-static.md, <c>[NEEDS VERIFICATION]</c>).</summary>
public static class BattleEnemyList
{
    /// <summary>The list's head node, in the package.</summary>
    public const int HeadAt = 0x130;

    /// <summary>The list's count, in the package.</summary>
    public const int CountAt = 0x140;

    /// <summary>The most nodes walked: an encounter has six slots, so more is a misread.</summary>
    public const int MostEnemies = 12;

    private const int NextAt = 0x0;
    private const int ActionAt = 0x28;
    private const int UnitAt = 0x30;
    private const int RecordAt = 0x8;

    /// <summary>The float on an enemy's unit that is its world X (#1447), on build 548ddc95…: it grew left to right on
    /// screen in one 3-enemy fight; other fights and cameras are <c>[NEEDS VERIFICATION]</c>
    /// (docs/findings/battle-enemy-screen-x-on-the-unit.md).</summary>
    public const int ScreenXAt = 0x90;

    /// <summary>Each enemy's unit record in list order, or null when a link can't be read or a record is null.
    /// </summary>
    public static IReadOnlyList<long>? Records(long package, Func<long, long?> readAddress) =>
        Units(package, readAddress)?.Select(enemy => enemy.Record).ToList();

    /// <summary>Each enemy's unit and its record in list order, or null when a link can't be read or a record is null.
    /// </summary>
    public static IReadOnlyList<(long Unit, long Record)>? Units(long package, Func<long, long?> readAddress)
    {
        ArgumentNullException.ThrowIfNull(readAddress);
        if (readAddress(package + HeadAt) is not { } node)
        {
            return null;
        }
        var units = new List<(long, long)>();
        while (node != 0 && units.Count < MostEnemies)
        {
            if (readAddress(node + ActionAt) is not { } action || action == 0 ||
                readAddress(action + UnitAt) is not { } unit || unit == 0 ||
                readAddress(unit + RecordAt) is not { } record || record == 0 ||
                readAddress(node + NextAt) is not { } next)
            {
                return null;
            }
            units.Add((unit, record));
            node = next;
        }
        return units;
    }

    /// <summary>Each enemy's place on screen from the left (#1447), by list index: the smallest X is place 0, and equal
    /// Xs keep the list order. Null when an X is unread or not finite, or when several enemies all share one X, as
    /// before the fight has placed them; the list order stands then.</summary>
    public static IReadOnlyList<int>? ScreenPlaces(IReadOnlyList<float?> xs)
    {
        ArgumentNullException.ThrowIfNull(xs);
        if (xs.Any(x => x is not { } read || !float.IsFinite(read)) ||
            (xs.Count > 1 && xs.All(x => x == xs[0])))
        {
            return null;
        }
        var places = new int[xs.Count];
        var place = 0;
        // OrderBy is stable, so a tie keeps the list order.
        foreach (var index in Enumerable.Range(0, xs.Count).OrderBy(index => xs[index]!.Value))
        {
            places[index] = place++;
        }
        return places;
    }
}

/// <summary>Watches the battle package's per-frame update for the enemy list (#750): each frame costs one read, the
/// count, and the list is walked and handed on only when the package is new, the count changed, or the frames stopped
/// for <see cref="GapMilliseconds"/> (between two battles, which may reuse one package). Called on the game's battle
/// thread; not for several threads at once. With <paramref name="readSingle"/> each list goes with the enemies' places
/// on screen (#1447, <see cref="BattleEnemyList.ScreenPlaces"/>); a list whose places can't be read yet goes on without
/// them, then once more with them if they can be read within <see cref="MostPlaceTries"/> frames.</summary>
public sealed class BattleEnemyWatch(
    IBattleEnemyObserver observer, Func<long> millisecondsNow, Func<long, long?> readAddress, Func<long, int?> readNumber,
    Func<long, float?>? readSingle = null)
{
    /// <summary>How long without a frame before the next one is taken as a new battle's.</summary>
    public const long GapMilliseconds = 2000;

    /// <summary>How many more frames a list whose places were unread is walked again for them: about two seconds.
    /// </summary>
    public const int MostPlaceTries = 120;

    private long package;
    private int? count;
    private long lastFrame = long.MinValue / 2;
    private int placeTries;

    /// <summary>One update of <paramref name="framePackage"/>.</summary>
    public void Frame(long framePackage)
    {
        var now = millisecondsNow();
        if (framePackage != package || now - lastFrame > GapMilliseconds)
        {
            // Walked again even at the same count, until a walk succeeds.
            package = framePackage;
            count = null;
            placeTries = 0;
        }
        lastFrame = now;
        if (readNumber(framePackage + BattleEnemyList.CountAt) is not { } read)
        {
            return;
        }
        var tryPlaces = read == count && placeTries > 0;
        if (tryPlaces)
        {
            // Counted before the walk, so a list that stops being readable is not walked for ever.
            placeTries--;
        }
        if ((read == count && !tryPlaces) || BattleEnemyList.Units(framePackage, readAddress) is not { } units)
        {
            return;
        }
        var places = readSingle is null
            ? null
            : BattleEnemyList.ScreenPlaces(
                [.. units.Select(unit => readSingle(unit.Unit + BattleEnemyList.ScreenXAt))]);
        if (tryPlaces)
        {
            if (places is null)
            {
                return;
            }
            placeTries = 0;
        }
        else
        {
            count = read;
            placeTries = readSingle is not null && places is null ? MostPlaceTries : 0;
        }
        observer.Enemies(framePackage, [.. units.Select(unit => unit.Record)], places);
    }
}
