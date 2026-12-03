using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says the archetype rank-up screen after a won battle (#1093): "Hulkenberg's archetype ranked up, 9 to 10".
/// The screen logged no message fetch and no layout animation (docs/findings/archetype-rank-up-screen-logged.md), so
/// its text isn't read; the ranks are. Each unit's current archetype and rank (<see cref="ArchetypeRank.Current"/>) is
/// taken as the battle's start wipe plays, and after "Victory" read again on input reads, at most once every
/// <see cref="ReadEveryMilliseconds"/>, for <see cref="WaitMilliseconds"/>; a rise in the same archetype is said,
/// queued, once it has held for <see cref="SettleMilliseconds"/>, and the watch goes on for a later one. The archetype
/// isn't named: which name its number goes by is <c>[NEEDS VERIFICATION]</c>, so a Debug build logs it. Every read
/// reaches the game unchanged. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the unit's slots and rank are
/// docs/findings/archetype-rank-slot-and-max-static.md's, matched to the screen by a 2026-11-29 Debug capture. When the
/// ranks rise, as the results close or later, is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleRankUps)]
public sealed class ArchetypeRankUps : ILayoutAnimationObserver, IInputControls
{
    /// <summary>The least time between two reads of the units after a win.</summary>
    public const long ReadEveryMilliseconds = 250;

    /// <summary>How long a risen rank holds before it is said, so members ranking up together are said together.</summary>
    public const long SettleMilliseconds = 500;

    /// <summary>How long after a win the ranks are watched: the results can stay up for minutes.</summary>
    public const long WaitMilliseconds = 600_000;

    private readonly IUnitArchetypes units;
    private readonly Func<int, string?> nameOf;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private Dictionary<int, ArchetypeSlot>? atStart;
    private long? wonAt;
    private SpeechSet rankUps = new("rank-ups");
    private long lastRead = long.MinValue / 2;
    private string? risen;
    private long risenSince;

    /// <summary>Ranks read from <paramref name="units"/>, members named by <paramref name="nameOf"/> (a unit's number to
    /// its name, null when unknown) and said through <paramref name="announcer"/>, timed by <paramref name="time"/>.</summary>
    public ArchetypeRankUps(IUnitArchetypes units, Func<int, string?> nameOf, IAnnouncer announcer, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(nameOf);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        this.units = units;
        this.nameOf = nameOf;
        this.announcer = announcer;
        this.time = time;
    }

    /// <summary>Hears each rank-up read, with the unit's archetype number (Debug builds); none when null. Numbers
    /// only.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>Told the name of the member said reaching <see cref="ArchetypeRank.Max"/> (null when unnamed), whom
    /// the master-bonus lines after it name (#108), and null as a battle starts or when a second member masters after
    /// the same battle, since which one a line means is then unknown; none when null.</summary>
    public Action<string?>? Mastered { get; init; }

    private int masteredSinceStart;

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [BattleStartLine.Layout, BattleEndLine.Layout];

    /// <summary>A start wipe takes the ranks; "Victory" starts the watch; another ending stops it.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == BattleStartLine.Layout)
        {
            var start = Read();
            lock (gate)
            {
                atStart = start;
                wonAt = null;
                risen = null;
            }
            Interlocked.Exchange(ref masteredSinceStart, 0);
            Mastered?.Invoke(null);
        }
        else if (played.Layout == BattleEndLine.Layout &&
            played.Animation is BattleEndLine.VictoryAnimation or BattleEndLine.EscapedAnimation
                or BattleEndLine.DefeatedAnimation)
        {
            lock (gate)
            {
                var won = played.Animation == BattleEndLine.VictoryAnimation && atStart is not null;
                wonAt = won ? Now() : null;
                // #1385: a win's rank-ups are one set, so none replaces another while they wait.
                rankUps = won ? new SpeechSet("rank-ups") : rankUps;
                // A battle's start is compared with its own end only.
                atStart = won ? atStart : null;
                risen = null;
            }
        }
    }

    /// <summary>What a rank-up says; <paramref name="name"/> null leaves the member unnamed.</summary>
    public static string Says(string? name, int from, int to)
    {
        var whose = name is null ? "Archetype" : name + "'s archetype";
        return string.Create(CultureInfo.InvariantCulture, $"{whose} ranked up, {from} to {to}");
    }

    public int Pad(int pad, int buttons, bool made)
    {
        Tick();
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Tick();
        return keys;
    }

    private void Tick()
    {
        var now = Now();
        List<(int Unit, ArchetypeSlot From, int To)>? said = null;
        SpeechSet? set = null;
        lock (gate)
        {
            if (wonAt is not { } won || atStart is not { } start || now - lastRead < ReadEveryMilliseconds)
            {
                return;
            }
            lastRead = now;
            if (now - won > WaitMilliseconds)
            {
                wonAt = null;
                atStart = null;
                return;
            }
            var ups = RankUps(start, Read());
            if (ups.Count == 0)
            {
                risen = null;
                return;
            }
            var key = string.Join(',', ups.Select(up => $"{up.Unit}:{up.To}"));
            if (risen != key)
            {
                risen = key;
                risenSince = now;
                return;
            }
            if (now - risenSince < SettleMilliseconds)
            {
                return;
            }
            // The watch goes on from the ranks said, so a member whose rank rises later is said then.
            said = ups;
            set = rankUps;
            foreach (var up in ups)
            {
                start[up.Unit] = up.From with { Rank = up.To };
            }
            risen = null;
        }
        foreach (var (unit, from, to) in said)
        {
            Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"rankup unit={unit} archetype={from.Archetype} from={from.Rank} to={to}"));
            var name = nameOf(unit);
            announcer.Announce(new Announcement(Says(name, from.Rank, to), Interrupt: false)
            {
                Kind = SpeechKind.BattleEvent,
                Set = set,
            });
            if (to == ArchetypeRank.Max)
            {
                Mastered?.Invoke(Interlocked.Increment(ref masteredSinceStart) == 1 ? name : null);
            }
        }
    }

    // The units whose current archetype is the one they started with, at a higher rank, in unit order.
    private static List<(int Unit, ArchetypeSlot From, int To)> RankUps(
        Dictionary<int, ArchetypeSlot> start, Dictionary<int, ArchetypeSlot> now) =>
        [.. now.Where(unit => start.TryGetValue(unit.Key, out var from) && from.Archetype == unit.Value.Archetype &&
                unit.Value.Rank > from.Rank)
            .OrderBy(unit => unit.Key)
            .Select(unit => (unit.Key, start[unit.Key], unit.Value.Rank))];

    private Dictionary<int, ArchetypeSlot> Read()
    {
        var read = new Dictionary<int, ArchetypeSlot>();
        for (var unit = 1; unit <= units.LastUnit; unit++)
        {
            if (units.Read(unit) is { } bytes && ArchetypeRank.Current(bytes) is { } slot)
            {
                read[unit] = slot;
            }
        }
        return read;
    }

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();
}
