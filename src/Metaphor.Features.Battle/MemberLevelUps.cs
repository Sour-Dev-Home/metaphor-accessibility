using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says each member's level-up after a won battle (#166): "Strohl leveled up, 11 to 12". The level-up screen's
/// text isn't read; the units' levels are, as <see cref="ArchetypeRankUps"/> reads ranks: taken as the battle's start
/// wipe plays (or, with no "Victory", as the results open: <see cref="Opened"/>), and after "Victory" read again on
/// input reads, at most once every <see cref="ReadEveryMilliseconds"/>, for <see cref="WaitMilliseconds"/>; a rise is
/// said, queued, once it has held for <see cref="SettleMilliseconds"/>, and the watch goes on for a later one. Every
/// read reaches the game unchanged. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): the level is the unit's <c>short</c> at
/// <see cref="Core.Battle.PartyMember.LevelOffset"/> (docs/findings/party-unit-level-and-max-hp-logged.md). The results
/// record's member array is left empty by the setup (docs/findings/battle-results-screen-spoils-static.md), so the
/// levels are the only source. That they rise as the results close, with the EXP, and that the level-up screen
/// shows the same members in unit order, is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleLevelUps)]
public sealed class MemberLevelUps : ILayoutAnimationObserver, IBattleResultsObserver, IInputControls
{
    /// <summary>The least time between two reads of the units after a win: <see cref="ArchetypeRankUps"/>' own, so
    /// both read on the same input reads.</summary>
    public const long ReadEveryMilliseconds = ArchetypeRankUps.ReadEveryMilliseconds;

    /// <summary>How long a risen level holds before it is said, so members levelling up together are said together.
    /// </summary>
    public const long SettleMilliseconds = ArchetypeRankUps.SettleMilliseconds;

    /// <summary>How long after a win the levels are watched: the results can stay up for minutes.</summary>
    public const long WaitMilliseconds = ArchetypeRankUps.WaitMilliseconds;

    private readonly Func<int, int?> levelOf;
    private readonly int lastUnit;
    private readonly Func<int, string?> nameOf;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private Dictionary<int, int>? atStart;
    private long? wonAt;
    // "Victory" started the watch and no results screen has opened since (#1765).
    private bool fromVictory;
    private SpeechSet levelUps = new("level-ups");
    private long lastRead = long.MinValue / 2;
    private string? risen;
    private long risenSince;

    /// <summary>Levels read by <paramref name="levelOf"/> (a unit's number to its level, null when unreadable) for
    /// units 1 to <paramref name="lastUnit"/>, members named by <paramref name="nameOf"/> (null when unknown) and said
    /// through <paramref name="announcer"/>, timed by <paramref name="time"/>.</summary>
    public MemberLevelUps(
        Func<int, int?> levelOf, int lastUnit, Func<int, string?> nameOf, IAnnouncer announcer, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(levelOf);
        ArgumentNullException.ThrowIfNull(nameOf);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        this.levelOf = levelOf;
        this.lastUnit = lastUnit;
        this.nameOf = nameOf;
        this.announcer = announcer;
        this.time = time;
    }

    /// <summary>Hears each level-up read (dev mode); none when null. Numbers only.</summary>
    public Action<string>? Log { get; init; }

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [BattleStartLine.Layout, BattleEndLine.Layout];

    /// <summary>A start wipe takes the levels; "Victory" starts the watch; another ending stops it.</summary>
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
                fromVictory = false;
                risen = null;
            }
        }
        else if (played.Layout == BattleEndLine.Layout &&
            played.Animation is BattleEndLine.VictoryAnimation or BattleEndLine.EscapedAnimation
                or BattleEndLine.DefeatedAnimation)
        {
            lock (gate)
            {
                var won = played.Animation == BattleEndLine.VictoryAnimation && atStart is not null;
                wonAt = won ? Now() : null;
                fromVictory = won;
                // #1385: a win's level-ups are one set, so none replaces another while they wait.
                levelUps = won ? new SpeechSet("level-ups") : levelUps;
                // A battle's start is compared with its own end only.
                atStart = won ? atStart : null;
                risen = null;
            }
        }
    }

    /// <summary>A results screen starts a fresh watch from the levels read now (#1765), as
    /// <see cref="ArchetypeRankUps.Opened"/> does for ranks, unless "Victory" started one since the last results
    /// screen: that watch keeps its start wipe's levels. A watch left from an earlier battle is replaced, so it can't
    /// run out before this battle's rise.</summary>
    public void Opened(BattleResultNumbers numbers, IReadOnlyList<BattleSpoil>? spoils = null)
    {
        var now = Read();
        lock (gate)
        {
            if (fromVictory)
            {
                fromVictory = false;
                return;
            }
            atStart = now;
            wonAt = Now();
            levelUps = new SpeechSet("level-ups");
            risen = null;
        }
    }

    /// <summary>Another save may load (<see cref="LoadForgetsTheWin"/>): the watch ends and its levels are dropped.
    /// </summary>
    public void Forget()
    {
        lock (gate)
        {
            atStart = null;
            wonAt = null;
            fromVictory = false;
            risen = null;
        }
    }

    /// <summary>What a level-up says; <paramref name="name"/> null leaves the member unnamed.</summary>
    public static string Says(string? name, int from, int to)
    {
        var who = name is null ? "Level up" : name + " leveled up";
        return string.Create(CultureInfo.InvariantCulture, $"{who}, {from} to {to}");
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
        List<(int Unit, int From, int To)>? said = null;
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
            var ups = Read()
                .Where(unit => start.TryGetValue(unit.Key, out var from) && unit.Value > from)
                .OrderBy(unit => unit.Key)
                .Select(unit => (unit.Key, start[unit.Key], unit.Value))
                .ToList();
            if (ups.Count == 0)
            {
                risen = null;
                return;
            }
            var key = string.Join(',', ups.Select(up => $"{up.Key}:{up.Item3}"));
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
            // The watch goes on from the levels said, so a member whose level rises later is said then.
            said = ups;
            set = levelUps;
            foreach (var (unit, _, to) in ups)
            {
                start[unit] = to;
            }
            risen = null;
        }
        foreach (var (unit, from, to) in said)
        {
            Log?.Invoke(string.Create(CultureInfo.InvariantCulture, $"levelup unit={unit} from={from} to={to}"));
            announcer.Announce(new Announcement(Says(nameOf(unit), from, to), Interrupt: false)
            {
                Kind = SpeechKind.BattleEvent,
                Set = set,
            });
        }
    }

    private Dictionary<int, int> Read()
    {
        var read = new Dictionary<int, int>();
        for (var unit = 1; unit <= lastUnit; unit++)
        {
            if (levelOf(unit) is { } level)
            {
                read[unit] = level;
            }
        }
        return read;
    }

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();
}
