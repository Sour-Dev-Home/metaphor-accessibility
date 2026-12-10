using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says a buff, debuff or ailment wearing off by itself (#164), for party members and enemies, as one line per
/// burst: "Wore off: Strohl attack up, defence down; Second enemy, Poison". On build 548ddc95… the game ends them as a
/// unit's turn comes round, in <c>btl::action::Participate::vf34</c> (<c>0x18dfa0</c>): a buff whose turns reached 0
/// is cleared there (<c>0x18cd70</c>), an ailment whose count ran out is taken off (<c>0x1c3520</c>), and each queues
/// the game's own situation banner, "Attack returned to normal!" or "Recovered from …!", with no name
/// (docs/findings/battle-buffs-and-ailments-wear-off-at-the-units-turn-static.md). So the banner says that something wore
/// off, and a change in the unit records the mod already reads says who and what: each input read, at most every
/// <see cref="ReadEveryMilliseconds"/>, reads every party member's and listed enemy's condition word and buff stages and
/// keeps what went (a stage back to 0, a condition bit cleared, not on a knock-out). A loss is a wear-off when a banner
/// of its kind comes within <see cref="BannerBeforeMilliseconds"/> before it or <see cref="BannerAfterMilliseconds"/>
/// after it, and the unit wasn't hit in the <see cref="HitQuietMilliseconds"/> before it (a hit's row, a cure or a
/// dispel, is applied after its popup); losses no banner explains are dropped. Whether other code, a cure skill say,
/// shows these banners too is <c>[NEEDS VERIFICATION]</c>: such a banner is still taken, and said as the game words it
/// when no loss explains it. Once no wear-off banner has come for <see cref="SettleMilliseconds"/>, or the battle ends,
/// the burst is said in one queued line, with the game's own text for a banner no loss explains (a critical rate or
/// barrier effect, which the mod doesn't read). The banners themselves are then not said (<see cref="Banner"/>). A gap in
/// the reads longer than <see cref="StaleMilliseconds"/> (the setting off) starts afresh. Safe to call from any of the
/// game's threads.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleWearOffs)]
public sealed class WearOffLines : IInputControls, IBattleHitObserver
{
    /// <summary>How long after a hit on a unit its losses are the hit's, not a wear-off: the row is applied after the
    /// popup (docs/findings/battle-unit-condition-word-written-after-the-popup-static.md). A guess to check by ear.
    /// </summary>
    public const long HitQuietMilliseconds = 3000;

    /// <summary>A gap in the reads after which what was kept is forgotten, as when the setting was off.</summary>
    public const long StaleMilliseconds = 3000;

    /// <summary>The least time between two questions to the scene.</summary>
    public const long AskSceneEveryMilliseconds = 1000;

    /// <summary>The least time between two reads of the units.</summary>
    public const long ReadEveryMilliseconds = 200;

    /// <summary>How long before a loss is read its banner may have come: the game clears the effect before it queues
    /// the banner, but the read comes up to <see cref="ReadEveryMilliseconds"/> late. A guess to check by ear.</summary>
    public const long BannerBeforeMilliseconds = 1000;

    /// <summary>How long after a loss its banner may come: the game shows queued banners about a second apart (the
    /// 2026-11-22 log), so a unit losing four effects at once waits about four. A guess to check by ear.</summary>
    public const long BannerAfterMilliseconds = 6000;

    /// <summary>How long after the last wear-off banner the burst is said: banners came a second apart in the
    /// 2026-11-22 log.</summary>
    public const long SettleMilliseconds = 1500;

    /// <summary>The situation banners a buff stage's end shows (<c>jyokyo_help_Message.msg</c>), from <c>0x18cd70</c>'s
    /// table at <c>0x279c658</c> and its all-four case.</summary>
    public static IReadOnlySet<string> BuffLabels { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "jyokyo_helpText_RESET_ATK", "jyokyo_helpText_RESET_DEF", "jyokyo_helpText_RESET_HIT",
        "jyokyo_helpText_RESET_AVO", "jyokyo_helpText_RESET_HIT_AVO", "jyokyo_helpText_RESET_STATUS",
    };

    /// <summary>The situation banners an ailment's end shows, from <c>0x1c3520</c>: positions 2 and 214.</summary>
    public static IReadOnlySet<string> ConditionLabels { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "jyokyo_helpText_BAD_RECOVER", "jyokyo_helpText_KIZETSU_KAIFUKU",
    };

    /// <summary>The other effects' end banners in <c>0x18cd70</c>'s table (effects 4 to 35, which the mod doesn't
    /// read): said in the burst as the game words them.</summary>
    public static IReadOnlySet<string> OtherLabels { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "jyokyo_helpText_RESET_CRI", "jyokyo_helpText_HATE_OVER", "jyokyo_helpText_BAD_BLOCK_OVER",
        "jyokyo_helpText_CURE_AUTO_OVER", "jyokyo_helpText_REVIVAL_AUTO_OVER", "jyokyo_helpText_ALL_BARRIER_OVER",
    };

    private static readonly string[] Words = ["attack", "defence", "evasion", "hit"];
    private const int Evasion = 2;
    private const int Hit = 3;

    private readonly IBattleParty party;
    private readonly IBattleUnits units;
    private readonly HitLines hits;
    private readonly IBattleScene scene;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private readonly Dictionary<(bool Ally, long Id), (int? Conditions, UnitBuffs? Buffs)> before = [];
    private readonly List<Loss> losses = [];
    private readonly List<Shown> banners = [];
    private long sceneAsked = long.MinValue / 2;
    private readonly Dictionary<(bool Ally, long Id), long> hitAt = [];
    private long unitsRead = long.MinValue / 2;
    private long lastTick = long.MinValue / 2;
    private bool inBattle;

    /// <summary>Wear-offs said through <paramref name="announcer"/>, timed by <paramref name="time"/>.</summary>
    public WearOffLines(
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

    /// <summary>Whether it takes the wear-off banners and says the bursts (<see cref="BattleFeature.BattleWearOffs"/>);
    /// off when unset.</summary>
    public Func<bool> On { get; init; } = () => false;

    /// <summary>A condition bit's word, or null to say its number.</summary>
    public Func<int, string?> Name { get; init; } = _ => null;

    /// <summary>A situation banner of <paramref name="label"/> showed, which the banners would say as
    /// <paramref name="said"/>. True when it is a wear-off banner and this takes it, so the banners say nothing.
    /// </summary>
    public bool Banner(string label, string said)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(said);
        var kind = BuffLabels.Contains(label) ? Kind.Buff
            : ConditionLabels.Contains(label) ? Kind.Condition
            : OtherLabels.Contains(label) ? Kind.Other
            : (Kind?)null;
        if (kind is not { } known || !On())
        {
            return false;
        }
        lock (gate)
        {
            banners.Add(new Shown(known, said, Now()));
        }
        return true;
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

    /// <summary>A hit landed: its target's losses in the next <see cref="HitQuietMilliseconds"/> are the hit's.</summary>
    public void Observe(BattleHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        var now = Now();
        lock (gate)
        {
            if (hit.Side == BattleSide.Ally && hit.Unit is { } unit)
            {
                hitAt[(true, unit)] = now;
            }
            else if (hit.Side == BattleSide.Enemy)
            {
                hitAt[(false, hit.Target)] = now;
            }
        }
    }

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();

    private void Forget()
    {
        before.Clear();
        losses.Clear();
        banners.Clear();
        hitAt.Clear();
    }

    private void Tick()
    {
        var now = Now();
        string? said = null;
        lock (gate)
        {
            if (now - lastTick > StaleMilliseconds)
            {
                // The setting was off, or nothing read: what was kept is stale, and banners taken since are old.
                Forget();
            }
            lastTick = now;
            if (now - sceneAsked >= AskSceneEveryMilliseconds)
            {
                sceneAsked = now;
                var was = inBattle;
                inBattle = scene.InBattle();
                if (!inBattle && was)
                {
                    // A burst the battle's end cut short is still said.
                    said = Settled(now, force: true);
                    Forget();
                }
            }
            if (inBattle && now - unitsRead >= ReadEveryMilliseconds)
            {
                unitsRead = now;
                Read(now);
            }
            if (inBattle)
            {
                said = Settled(now, force: false);
            }
        }
        if (said is not null)
        {
            announcer.Announce(new Announcement(said, Interrupt: false)
            {
                Kind = SpeechKind.BattleEvent,
                Set = new SpeechSet("wear off"),
            });
        }
    }

    // Reads every unit and keeps what each lost since its last read.
    private void Read(long now)
    {
        foreach (var member in party.Members())
        {
            var slot = member.Slot;
            var unit = member.Unit;
            Compare((true, unit), member.Conditions, member.Buffs, rest => hits.MemberSays(slot, unit, rest), now);
        }
        foreach (var enemy in hits.AllEnemies())
        {
            var label = enemy.Label;
            Compare((false, enemy.Target), units.Conditions(enemy.Target), units.Buffs(enemy.Target),
                rest => $"{label}, {rest}", now);
        }
    }

    private void Compare(
        (bool Ally, long Id) key, int? conditions, UnitBuffs? buffs, Func<string, string> who, long now)
    {
        var had = before.GetValueOrDefault(key);
        before[key] = (conditions, buffs);
        // A knock-out clears every buff and ailment (0x3e82f0), and a hit's row is applied after its popup: the hit's
        // losses, not wear-offs.
        if ((conditions is { } bits && (bits & UnitStatusWords.KnockedOutBit) != 0) ||
            (hitAt.TryGetValue(key, out var hit) && now - hit <= HitQuietMilliseconds))
        {
            return;
        }
        if (had.Buffs is { } oldBuffs && buffs is { } newBuffs)
        {
            foreach (var word in Ended(oldBuffs, newBuffs))
            {
                losses.Add(new Loss(key, who, word, Kind.Buff, now));
            }
        }
        if (had.Conditions is { } oldBits && conditions is { } newBits)
        {
            var gone = oldBits & ~newBits & ~UnitStatusWords.KnockedOutBit;
            for (var bit = 0; bit < 32; bit++)
            {
                if ((gone & (1 << bit)) != 0)
                {
                    var word = Name(1 << bit) ??
                        string.Create(CultureInfo.InvariantCulture, $"condition {bit}");
                    losses.Add(new Loss(key, who, word, Kind.Condition, now));
                }
            }
        }
    }

    // Each stage that went back to 0, attack first; hit and evasion as one when both of one sign ended together.
    private static IEnumerable<string> Ended(UnitBuffs old, UnitBuffs now)
    {
        bool Gone(int kind) => old.Stage(kind) != 0 && now.Stage(kind) == 0;
        string Word(string name, int kind) => $"{name} {(old.Stage(kind) > 0 ? "up" : "down")}";
        for (var kind = 0; kind < Evasion; kind++)
        {
            if (Gone(kind))
            {
                yield return Word(Words[kind], kind);
            }
        }
        if (Gone(Hit) && Gone(Evasion) && Math.Sign(old.Stage(Hit)) == Math.Sign(old.Stage(Evasion)))
        {
            yield return Word("hit and evasion", Hit);
            yield break;
        }
        if (Gone(Hit))
        {
            yield return Word(Words[Hit], Hit);
        }
        if (Gone(Evasion))
        {
            yield return Word(Words[Evasion], Evasion);
        }
    }

    // The burst's line once its banners have settled, or null; drops losses no banner can still explain.
    private string? Settled(long now, bool force)
    {
        if (banners.Count == 0)
        {
            losses.RemoveAll(loss => now - loss.At > BannerAfterMilliseconds);
            return null;
        }
        if (!force && now - banners[^1].At < SettleMilliseconds)
        {
            return null;
        }
        var parts = new List<string>();
        var explained = new List<Loss>();
        foreach (var banner in banners)
        {
            var matched = losses.Where(loss => loss.Kind == banner.Kind &&
                banner.At >= loss.At - BannerBeforeMilliseconds && banner.At <= loss.At + BannerAfterMilliseconds).ToList();
            if (matched.Count == 0)
            {
                parts.Add(banner.Said);
            }
            explained.AddRange(matched.Except(explained));
        }
        banners.Clear();
        losses.RemoveAll(loss => explained.Contains(loss) || now - loss.At > BannerAfterMilliseconds);
        var byUnit = explained.GroupBy(loss => loss.Key)
            .Select(group => group.First().Who(string.Join(", ", group.Select(loss => loss.What))))
            .ToList();
        if (byUnit.Count > 0)
        {
            parts.Insert(0, $"Wore off: {string.Join("; ", byUnit)}");
        }
        return parts.Count > 0 ? string.Join(". ", parts.Distinct(StringComparer.Ordinal)) : null;
    }

    private enum Kind
    {
        Buff,
        Condition,
        Other,
    }

    private sealed record Loss((bool Ally, long Id) Key, Func<string, string> Who, string What, Kind Kind, long At);

    private sealed record Shown(Kind Kind, string Said, long At);
}
