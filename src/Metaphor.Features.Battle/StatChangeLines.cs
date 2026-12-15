using System.Globalization;
using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says who a boost or drop landed on (#1971), for party members and enemies, as one line per action: "Strohl
/// attack up; Second enemy, defence down 2 levels". The game's own situation banner ("Defence rose!") names no one, so
/// it says that a stage changed, and a change in the unit records says who and what. Each input read, at most every
/// <see cref="ReadEveryMilliseconds"/>, reads every party member's and listed enemy's stages and turns and keeps what
/// changed since the read before. A change is a banner's when it is of the banner's stat and direction and no action has
/// started between them (<see cref="ActionStarted"/>). The line is said once no hit, change or stat banner has come for
/// <see cref="SettleMilliseconds"/>, at most <see cref="LongestMilliseconds"/> after the first banner, or as the next
/// action starts or the battle ends; several changes of one stat on one unit are said once, as they ended. Each change
/// answers for one banner a stage, so a later banner of the same action that repeats what was said is not said. A banner
/// beyond that, or beside a unit the action hit that can't be read, is said as the game words it, so nothing is lost. Safe to call from any of the game's threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018). The stages and turns are those of
/// docs/findings/battle-unit-buffs-and-debuffs-static.md. In the 2026-12-15 session's F8 recording (main 9476d690; kept
/// outside the repo) an enemy's defence boost landed as a hit with no number at 834051 ms, its banner showed at 834052
/// and the first read after it, at 834171, had the new stage; the read before found the old one. The banner was heard 3 s
/// later only because it waited behind the action's line. So the stage is written up to a read either side of the
/// banner, and the settle starts after both. That each unit of a wider boost gets its stage within the settle of its
/// hit, and how many banners one shows, is <c>[NEEDS VERIFICATION]</c> by ear; so is whether casting a boost again
/// refreshes its turns.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleStatChanges)]
public sealed partial class StatChangeLines : IInputControls, IBattleHitObserver
{
    /// <summary>The least time between two reads of the units.</summary>
    public const long ReadEveryMilliseconds = WearOffLines.ReadEveryMilliseconds;

    /// <summary>The least time between two questions to the scene.</summary>
    public const long AskSceneEveryMilliseconds = WearOffLines.AskSceneEveryMilliseconds;

    /// <summary>A gap in the reads after which what was kept is forgotten, as when the setting was off.</summary>
    public const long StaleMilliseconds = WearOffLines.StaleMilliseconds;

    /// <summary>How long after the last hit, change or stat banner the line is said: three reads. The targets of one
    /// action were hit up to 170 ms apart in the 2026-12-15 recording. A guess to check by ear.</summary>
    public const long SettleMilliseconds = 600;

    /// <summary>The longest the line waits after its first banner, however many hits still land.</summary>
    public const long LongestMilliseconds = 3000;

    /// <summary>How long a change waits for its banner, as <see cref="WearOffLines"/>' losses do, unless an action
    /// starts first.</summary>
    public const long KeptMilliseconds = WearOffLines.BannerAfterMilliseconds;

    /// <summary>How old a banner may be when the reads come back after a gap, and still be said.</summary>
    public const long OldestBannerMilliseconds = 10_000;

    // The stat banners' labels (docs/findings/battle-unit-buffs-and-debuffs-static.md, "The stat banners"): which stats,
    // which way. The critical rate (CRI), which isn't a stage, doesn't match, nor do the dispels (ERASE_, RESET_).
    [GeneratedRegex("^jyokyo_helpText_(?:MIRYOU_|BIG_|ADD_)?(ATK_DEF|HIT_AVO|ATK|DEF|HIT|AVO|STATUS)_?(UP|DOWN)(?:_ALL)?$")]
    private static partial Regex StatLabel();

    private readonly IBattleParty party;
    private readonly IBattleUnits units;
    private readonly HitLines hits;
    private readonly IBattleScene scene;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private Dictionary<(bool Ally, long Id), UnitBuffs> before = [];
    // The units the action under way hit, and those whose stages the last read couldn't have.
    private readonly HashSet<(bool Ally, long Id)> hitUnits = [];
    private readonly HashSet<(bool Ally, long Id)> unread = [];
    // How often each banner has shown in it.
    private readonly Dictionary<string, int> shown = new(StringComparer.Ordinal);
    private readonly List<Change> changes = [];
    private readonly List<Shown> banners = [];
    private long sceneAsked = long.MinValue / 2;
    private long unitsRead = long.MinValue / 2;
    private long lastTick = long.MinValue / 2;
    private long lastHit = long.MinValue / 2;
    private bool inBattle;
    private long lines;

    /// <summary>Stat changes said through <paramref name="announcer"/>, timed by <paramref name="time"/>.</summary>
    public StatChangeLines(
        IBattleParty party, IBattleUnits units, HitLines hits, IBattleScene scene, IAnnouncer announcer,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        this.party = party;
        this.units = units;
        this.hits = hits;
        this.scene = scene;
        this.announcer = announcer;
        this.time = time;
    }

    /// <summary>Whether it takes the stat banners and says the changes (<see cref="BattleFeature.BattleStatChanges"/>);
    /// off when unset.</summary>
    public Func<bool> On { get; init; } = () => false;

    /// <summary>A situation banner of <paramref name="label"/> showed, which the banners would say as
    /// <paramref name="said"/>. True when it is a stat banner and this takes it, so the banners say nothing.</summary>
    public bool Banner(string label, string said)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(said);
        if (StatLabel().Match(label) is not { Success: true } match || !On())
        {
            return false;
        }
        int[] kinds = match.Groups[1].Value switch
        {
            "ATK" => [BuffWords.Attack],
            "DEF" => [BuffWords.Defence],
            "HIT" => [BuffWords.Hit],
            "AVO" => [BuffWords.Evasion],
            "HIT_AVO" => [BuffWords.Hit, BuffWords.Evasion],
            "ATK_DEF" => [BuffWords.Attack, BuffWords.Defence],
            _ => [BuffWords.Attack, BuffWords.Defence, BuffWords.Evasion, BuffWords.Hit],
        };
        lock (gate)
        {
            banners.Add(new Shown(kinds, match.Groups[2].Value == "UP" ? 1 : -1, said, Now()));
        }
        return true;
    }

    /// <summary>A move or item banner showed, so an action starts: the last one's changes are said, and later ones are
    /// the new action's.</summary>
    public void ActionStarted()
    {
        if (!On())
        {
            return;
        }
        string? said;
        lock (gate)
        {
            var now = Now();
            if (inBattle)
            {
                // Read now, so what changed before the action, a wear-off say, isn't taken for its own.
                Read(now);
            }
            said = Settled(now, force: true);
            NewAction();
        }
        Say(said);
    }

    /// <summary>A hit landed: another target's stage may still be coming.</summary>
    public void Observe(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        lock (gate)
        {
            lastHit = Now();
            if (hit.Side == BattleSide.Enemy)
            {
                hitUnits.Add((false, hit.Target));
            }
            else if (hit.Unit is { } unit)
            {
                hitUnits.Add((true, unit));
            }
        }
    }

    private void NewAction()
    {
        changes.Clear();
        hitUnits.Clear();
        shown.Clear();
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

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();

    private void Tick()
    {
        var now = Now();
        string? said = null;
        lock (gate)
        {
            if (now - lastTick > StaleMilliseconds)
            {
                // The setting was off, or nothing read: the last read is no baseline, and an old banner is past saying.
                before.Clear();
                NewAction();
                banners.RemoveAll(banner => now - banner.At > OldestBannerMilliseconds);
            }
            lastTick = now;
            var ended = false;
            if (now - sceneAsked >= AskSceneEveryMilliseconds)
            {
                sceneAsked = now;
                var was = inBattle;
                inBattle = scene.InBattle();
                ended = was && !inBattle;
            }
            if (inBattle && now - unitsRead >= ReadEveryMilliseconds)
            {
                Read(now);
            }
            said = Settled(now, force: ended);
            if (ended)
            {
                before.Clear();
                NewAction();
            }
        }
        Say(said);
    }

    private void Say(string? said)
    {
        if (said is not null)
        {
            announcer.Announce(new Announcement(said, Interrupt: false)
            {
                Kind = SpeechKind.BattleEvent,
                // A set of its own, as each situation banner is, so no later line takes its place while it waits.
                Set = new SpeechSet(string.Create(
                    CultureInfo.InvariantCulture, $"stat change {Interlocked.Increment(ref lines)}")),
            });
        }
    }

    // Reads every unit and keeps what changed since its last read. A unit not read before has nothing to compare with,
    // and one knocked out lost its stages to that.
    private void Read(long now)
    {
        unitsRead = now;
        var read = new Dictionary<(bool Ally, long Id), UnitBuffs>();
        unread.Clear();
        foreach (var unit in UnitRead.All(party, units, hits))
        {
            if (unit.Buffs is not { } buffs)
            {
                unread.Add(unit.Key);
                continue;
            }
            read[unit.Key] = buffs;
            if (unit.KnockedOut || !before.TryGetValue(unit.Key, out var old))
            {
                continue;
            }
            for (var kind = 0; kind < UnitBuffs.Kinds; kind++)
            {
                var (from, to) = (old.Stage(kind), buffs.Stage(kind));
                var extended = from == to && to != 0 && buffs.Turns(kind) > old.Turns(kind);
                // Back to 0 with no turns left is a wear-off, WearOffLines' to say
                // (docs/findings/battle-buffs-and-ailments-wear-off-at-the-units-turn-static.md).
                var woreOff = to == 0 && old.Turns(kind) == 0;
                if ((from != to && !woreOff) || extended)
                {
                    changes.Add(new Change(unit, kind, extended ? Math.Sign(to) : Math.Sign(to - from), to, extended,
                        Math.Max(1, Math.Abs(to - from)), now));
                }
            }
        }
        before = read;
    }

    // The line once its action's banners have settled, or null. With no banner waiting, changes are kept for one to
    // come, or to know its repeat by.
    private string? Settled(long now, bool force)
    {
        if (banners.Count == 0)
        {
            changes.RemoveAll(change => now - change.At > KeptMilliseconds);
            return null;
        }
        var last = Math.Max(banners[^1].At, Math.Max(lastHit, changes.Count > 0 ? changes[^1].At : lastHit));
        if (!force && now - last < SettleMilliseconds && now - banners[0].At < LongestMilliseconds)
        {
            return null;
        }
        var parts = new List<string>();
        var fresh = new List<Change>();
        foreach (var banner in banners)
        {
            var own = changes.Where(change => change.Way == banner.Way && banner.Kinds.Contains(change.Kind)).ToList();
            // Each unit's change answers for a banner a stage; hit and evasion, which move together, for one.
            var answers = own.GroupBy(change => change.Unit.Key)
                .Sum(unit => unit.GroupBy(change => change.Kind).Max(kind => kind.Sum(change => change.Stages)));
            var times = shown[banner.Said] = shown.GetValueOrDefault(banner.Said) + 1;
            if (times > answers || hitUnits.Overlaps(unread))
            {
                parts.Add(banner.Said);
            }
            fresh.AddRange(own.Where(change => !change.Told).Except(fresh));
        }
        banners.Clear();
        var byUnit = fresh.OrderBy(change => change.At).GroupBy(change => change.Unit.Key)
            .Select(unit => unit.First().Unit.Says(string.Join(", ",
                BuffWords.Each(kind => Words([.. unit.Where(change => change.Kind == kind)])))))
            .ToList();
        foreach (var change in fresh)
        {
            change.Told = true;
        }
        if (byUnit.Count > 0)
        {
            parts.Insert(0, string.Join("; ", byUnit));
        }
        return parts.Count > 0 ? string.Join(". ", parts.Distinct(StringComparer.Ordinal)) : null;
    }

    // What one stat's changes say, as it ended: "up", "down 2 levels", "up extended", "back to normal", or "still down"
    // for a boost that only softened a drop. Null for no change.
    private static string? Words(List<Change> of)
    {
        if (of.Count == 0)
        {
            return null;
        }
        var last = of[^1];
        if (last.To == 0)
        {
            return "back to normal";
        }
        var way = last.To > 0 ? "up" : "down";
        if (Math.Sign(last.To) != last.Way)
        {
            return $"still {way}";
        }
        var levels = Math.Abs(last.To) > 1 ? $" {Math.Abs(last.To)} levels" : "";
        return way + levels + (of.TrueForAll(change => change.Extended) ? " extended" : "");
    }

    private sealed record Shown(int[] Kinds, int Way, string Said, long At);

    private sealed record Change(UnitRead Unit, int Kind, int Way, int To, bool Extended, int Stages, long At)
    {
        public bool Told { get; set; }
    }
}
