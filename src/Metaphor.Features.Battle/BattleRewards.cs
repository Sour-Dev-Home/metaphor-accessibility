using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says a won battle's money and MAG (#166): "Gained 240 money and 30 MAG" (the money held was dropped, #1092).
/// The idea of saying the results is Unseen Desire's (0.1.9 release notes, docs/raw-sources/unseen-desire-0.1.9-2026-11-28.md,
/// "Battle results"; GPL-3.0 per its docs, idea only, no code read; #921). The purse is read as the battle's
/// start wipe plays and again after "Victory"; what rose is said, queued, once both have held for
/// <see cref="SettleMilliseconds"/>. The results screen's numbers aren't drawn through anything the mod reads (the
/// 2026-11-23 review on #166), so the purse stands in for them. With <see cref="ExpOn"/> the purse's line also says the
/// party units' rise in EXP and archetype EXP (<see cref="Party"/>, #1092), which rises as the purse does. With it too,
/// an EXP read as "Victory" plays (<see cref="AwardedExp"/>, none located yet) would make a results line, said
/// <see cref="ResultsDelayMilliseconds"/> after "Victory" (#1092), since the purse rises only as the results close, 43 s
/// later in the 2026-11-24 session (#921) and 79 s in the 2026-11-30 one; spoils aren't read yet. What queues
/// <see cref="Behind"/> it waits for it, and it stays <see cref="OnScreen"/> for the repeat key until the purse rises.
/// Takes each input read only as a clock, at most once every <see cref="ReadEveryMilliseconds"/> for the purse, and
/// only for <see cref="WaitMilliseconds"/> after a win. Every read reaches the game unchanged. With
/// <see cref="ScreenOn"/>, the results screen's own numbers (<see cref="Opened"/>, #1092) make the line instead, said
/// while the screen is up, and the purse's rise then says nothing; the purse's line stays the fallback when the screen
/// isn't heard. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): money and MAG are the game data block's <c>int</c>s at
/// <c>+0x22c58</c> and <c>+0x233fc</c> (docs/findings/money-follower-rank-and-shop-static.md,
/// docs/findings/menu-values-party-unit-static.md); the start wipe and victory animations are in
/// docs/findings/battle-turn-side-start-and-end-layouts-logged.md. When the game adds the rewards, before or after the
/// results screen, was settled by ear on 2026-12-01 (#1092): the purse rose as the results closed, by the screen's money
/// and MAG, which the enemy tables' sums weren't.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleRewards, BattleFeature.BattleRewardExp, BattleFeature.BattleResultsScreen)]
public sealed class BattleRewards : ILayoutAnimationObserver, IInputControls, IBattleResultsObserver
{
    /// <summary>The least time between two reads of the purse after a win.</summary>
    public const long ReadEveryMilliseconds = 100;

    /// <summary>How long a changed purse holds before it is said: a guess to check by ear.</summary>
    public const long SettleMilliseconds = 500;

    /// <summary>How long after a win the purse is watched: past the 79 s the results stayed up on 2026-11-30.</summary>
    public const long WaitMilliseconds = 180_000;

    /// <summary>How long after "Victory" the results line waits (#1092): queued as "Victory" played on 2026-11-30, with
    /// the game's victory sounds, only its last words were heard. That session (the by-ear comment on #1092; Debug, main
    /// 53c3c73b, game build 548ddc95…, Steam 18330018) logged cues 42 and 1090 in the same millisecond as
    /// "Victory", 43, 440 and 0 about 2 s later, and 44, 52 and 10504 up to 7 s later. That the sounds masked it, and
    /// that this delay clears them, is <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public const long ResultsDelayMilliseconds = 2_500;

    /// <summary>How long lines sent <see cref="Behind"/> are held from the party's EXP rise (#1092): the rank-up line
    /// came about 390 ms after the rise and 34 ms before the purse on 2026-12-01, so the purse's line (or this limit,
    /// when there is none) comes first. One sample (session log of 2026-12-01e, outside git; build 548ddc95…), so the
    /// limit is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const long HoldMilliseconds = 2_000;

    /// <summary>The awarded EXP's word: NVDA read "EXP" as "express" (the maintainer's by-ear comment of 2026-12-01
    /// on #1092).</summary>
    private const string Experience = "experience";

    /// <summary>The awarded archetype EXP's word, for the same reason.</summary>
    private const string ArchetypeExperience = "archetype experience";

    private readonly IBattlePurse purse;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private readonly List<(IAnnouncer Through, Announcement Line)> queuedBehind = [];
    private (int Money, int Mag)? atStart;
    private Dictionary<int, UnitExp>? expAtStart;
    private long? wonAt;
    private long lastRead = long.MinValue / 2;
    private (int Money, int Mag)? changed;
    private long changedSince;
    private long? expRoseAt;
    private string? pending;
    private long pendingAt;
    private bool releasing;
    private bool purseCloses;
    private string? shown;
    private long shownUntil;
    private long? victoryAt;
    private string? screenLine;
    private bool screenHeard;

    /// <summary>Rewards read from <paramref name="purse"/> and said through <paramref name="announcer"/>, timed by
    /// <paramref name="time"/>.</summary>
    public BattleRewards(IBattlePurse purse, IAnnouncer announcer, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(purse);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(time);
        this.purse = purse;
        this.announcer = announcer;
        this.time = time;
    }

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [BattleStartLine.Layout, BattleEndLine.Layout];

    /// <summary>The results line while the results screen is up (#1092), for the repeat key: from when it is said until
    /// the purse rises, a new battle starts or <see cref="WaitMilliseconds"/> after "Victory"; null otherwise.</summary>
    public string? OnScreen
    {
        get
        {
            var now = Now();
            lock (gate)
            {
                return now <= shownUntil ? shown : null;
            }
        }
    }

    /// <summary>An announcer that says through <paramref name="next"/>, but while the results line waits, holds each
    /// line until it has been said (#1092).</summary>
    public IAnnouncer Behind(IAnnouncer next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return new HeldBehind(this, next);
    }

    /// <summary>A start wipe takes the purse; "Victory" starts the watch; another ending stops it.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == BattleStartLine.Layout)
        {
            var start = Read();
            var exp = ReadParty();
            lock (gate)
            {
                atStart = start;
                expAtStart = exp;
                expRoseAt = null;
                wonAt = null;
                changed = null;
                pending = null;
                shown = null;
                victoryAt = null;
                screenLine = null;
                screenHeard = false;
                queuedBehind.Clear();
            }
        }
        else if (played.Layout == BattleEndLine.Layout &&
            played.Animation is BattleEndLine.VictoryAnimation or BattleEndLine.EscapedAnimation
                or BattleEndLine.DefeatedAnimation)
        {
            var won = played.Animation == BattleEndLine.VictoryAnimation;
            // The EXP the results screen awards, taken as "Victory" plays; money and MAG are the purse's line alone.
            var line = won && On() && ExpOn() && AwardedExp?.Invoke() is { } awarded
                ? ResultsSays(awarded.Exp, awarded.ArchetypeExp)
                : null;
            var now = Now();
            lock (gate)
            {
                wonAt = won && atStart is not null ? now : null;
                victoryAt = won ? now : null;
                expRoseAt = null;
                changed = null;
                // A results screen heard before "Victory" played is said after it, as one heard after is.
                pending = won ? screenLine ?? line : null;
                screenLine = null;
                screenHeard = won && screenHeard;
                pendingAt = now + ResultsDelayMilliseconds;
                // Only a watched purse takes the line off the screen again, so only then is it offered.
                purseCloses = wonAt is not null;
                shown = null;
                shownUntil = now + WaitMilliseconds;
                queuedBehind.Clear();
            }
        }
    }

    /// <summary>The results line from the awarded EXP and archetype EXP (#1092), or null when none. Money and MAG are
    /// left to the purse's line (<see cref="Says"/>), so they are said once.</summary>
    public static string? ResultsSays(int exp, int archetypeExp)
    {
        var parts = new List<string>();
        void Add(int amount, string what)
        {
            if (amount > 0)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{amount} {what}"));
            }
        }
        Add(exp, Experience);
        Add(archetypeExp, ArchetypeExperience);
        return parts.Count switch
        {
            0 => null,
            1 => "Gained " + parts[0],
            _ => "Gained " + string.Join(", ", parts[..^1]) + " and " + parts[^1],
        };
    }

    /// <summary>The EXP and archetype EXP the results screen awards as "Victory" plays, or null when unknown; none when
    /// unset. The enemy tables' sums aren't it (2026-12-01 by ear, #1092: 495 and 180 said, 1067 and 467 shown), and no
    /// read of the screen's own values is located yet, so the module leaves it unset; the units' EXP rises only as the
    /// results close, so <see cref="Party"/>'s joins the purse's line instead.</summary>
    public Func<(int Exp, int ArchetypeExp)?>? AwardedExp { get; init; }

    /// <summary>The party units' EXP (#1092): with <see cref="ExpOn"/>, read as the start wipe plays and again as the
    /// purse's rise settles, and the rise (<see cref="PartyExp.Awarded"/>) is said in the purse's line. The 2026-12-01
    /// capture logged the units' EXP rise 447 ms before the purse's line was said, so inside its settle
    /// (docs/raw-sources/battle-exp-capture-by-ear-2026-12-01.md); that it always lands before the settle ends is
    /// <c>[NEEDS VERIFICATION]</c>, and the Debug log's <c>exp=</c> shows when it didn't. None when unset.</summary>
    public IPartyExp? Party { get; init; }

    /// <summary>Whether the results screen's own numbers make the line (<see cref="BattleFeature.BattleResultsScreen"/>,
    /// #1092); off when unset.</summary>
    public Func<bool> ScreenOn { get; init; } = () => false;

    /// <summary>The results screen's numbers as it is set up (#1092). With <see cref="On"/> and <see cref="ScreenOn"/>
    /// they make the results line, the EXP in it only with <see cref="ExpOn"/>: said
    /// <see cref="ResultsDelayMilliseconds"/> after "Victory", or at once when that has passed, and the purse's rise
    /// that follows says nothing. A Debug build logs them either way.</summary>
    public void Opened(BattleResultNumbers numbers)
    {
        var exp = ExpOn();
        var line = On() && ScreenOn()
            ? Says(numbers.Money, numbers.Mag, exp ? numbers.Exp : 0, exp ? numbers.ArchetypeExp : 0)
            : null;
        var now = Now();
        bool afterVictory;
        lock (gate)
        {
            afterVictory = victoryAt is not null;
            if (line is not null)
            {
                screenHeard = true;
                if (victoryAt is { } victory)
                {
                    pending = line;
                    pendingAt = Math.Max(now, victory + ResultsDelayMilliseconds);
                    // Once a battle: a second fill of the same screen waits for a "Victory" that never comes.
                    victoryAt = null;
                }
                else
                {
                    screenLine = line;
                }
            }
        }
        Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"results screen exp={numbers.Exp} archetypeExp={numbers.ArchetypeExp} money={numbers.Money} mag={numbers.Mag} afterVictory={afterVictory} said={(line is null ? "no" : "yes")}"));
    }

    /// <summary>Whether the results line is said (<see cref="BattleFeature.BattleRewardExp"/>); off when unset.</summary>
    public Func<bool> ExpOn { get; init; } = () => false;

    /// <summary>Whether the rewards are on (<see cref="BattleFeature.BattleRewards"/>), which gates the input reads that
    /// say the results line; off, no results line waits, so nothing is held <see cref="Behind"/> it. On when unset.
    /// </summary>
    public Func<bool> On { get; init; } = () => true;

    /// <summary>Hears the table's values beside the purse's (Debug builds), to check whether the results screen scales
    /// them, and when the results line is said; none when null.</summary>
    public Action<string>? Log { get; init; }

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

    /// <summary>What a rise in the purse says, with the awarded
    /// <paramref name="exp"/> and <paramref name="archetypeExp"/> before it (#1092), or null when nothing rose.</summary>
    public static string? Says(int money, int mag, int exp = 0, int archetypeExp = 0)
    {
        var parts = new List<string>();
        void Add(bool rose, FormattableString part)
        {
            if (rose)
            {
                parts.Add(part.ToString(CultureInfo.InvariantCulture));
            }
        }
        Add(exp > 0, $"{exp} {Experience}");
        Add(archetypeExp > 0, $"{archetypeExp} {ArchetypeExperience}");
        Add(money > 0, $"{money} money");
        Add(mag > 0, $"{mag} MAG");
        return parts.Count switch
        {
            0 => null,
            1 => "Gained " + parts[0],
            _ => "Gained " + string.Join(", ", parts[..^1]) + (parts.Count > 2 ? ", and " : " and ") + parts[^1],
        };
    }

    private void Tick()
    {
        var now = Now();
        List<(IAnnouncer Through, Announcement Line)> due = [];
        string? said = null;
        string? logged = null;
        lock (gate)
        {
            if (pending is { } line && now >= pendingAt)
            {
                due.Add((announcer, new Announcement(line, Interrupt: false)));
                due.AddRange(queuedBehind);
                queuedBehind.Clear();
                pending = null;
                // Lines sent behind while these are said still wait for them; see Release.
                releasing = true;
                shown = purseCloses ? line : null;
                logged = string.Create(CultureInfo.InvariantCulture, $"results line said after {now - (pendingAt - ResultsDelayMilliseconds)} ms");
            }
            if (logged is null)
            {
                (said, logged) = WatchPurse(now);
                if (said is not null && pending is null)
                {
                    // Lines sent behind meanwhile wait until the purse line has been said; see Release.
                    releasing = true;
                }
                else if (logged is not null && pending is null && queuedBehind.Count > 0)
                {
                    // The settled purse said nothing (a net loss, say): what waited is not left stuck.
                    due.AddRange(queuedBehind);
                    queuedBehind.Clear();
                    releasing = true;
                }
            }
            if (expRoseAt is { } rose && now - rose > HoldMilliseconds && pending is null && !releasing && changed is null)
            {
                // No results line came within the limit, so what waited is said.
                // Kept set, far back, so the same rise isn't taken for a new one.
                expRoseAt = long.MinValue / 2;
                due.AddRange(queuedBehind);
                queuedBehind.Clear();
                releasing = due.Count > 0;
            }
        }
        if (logged is not null)
        {
            Log?.Invoke(logged);
        }
        if (due.Count > 0)
        {
            Release(due);
        }
        if (said is not null)
        {
            try
            {
                announcer.Announce(new Announcement(said, Interrupt: false));
            }
            finally
            {
                bool held;
                lock (gate)
                {
                    held = releasing && pending is null;
                }
                if (held)
                {
                    Release([]);
                }
            }
        }
    }

    /// <summary>Says <paramref name="due"/>, then whatever was sent behind meanwhile, until none is left; only then do
    /// lines sent behind go straight through.</summary>
    private void Release(List<(IAnnouncer Through, Announcement Line)> due)
    {
        while (true)
        {
            foreach (var (through, line) in due)
            {
                through.Announce(line);
            }
            lock (gate)
            {
                if (queuedBehind.Count == 0)
                {
                    releasing = false;
                    return;
                }
                due = [.. queuedBehind];
                queuedBehind.Clear();
            }
        }
    }

    /// <summary>Reads the purse while watched and returns what its settled rise says and logs; the caller holds the
    /// gate.</summary>
    private (string? Said, string? Logged) WatchPurse(long now)
    {
        if (wonAt is not { } won || atStart is not { } start || now - lastRead < ReadEveryMilliseconds)
        {
            return (null, null);
        }
        lastRead = now;
        if (now - won > WaitMilliseconds)
        {
            wonAt = null;
            changed = null;
            return (null, null);
        }
        // The party's EXP rises as the results close, a little before the purse: the first sign of the battle's end.
        if (expRoseAt is null && expAtStart is { } first && ReadParty() is { } later &&
            PartyExp.Awarded(first, later) is not (0, 0))
        {
            expRoseAt = now;
        }
        if (Read() is not { } current || current == start)
        {
            changed = null;
            return (null, null);
        }
        // The purse rises as the results close, so the results line leaves the screen.
        shown = null;
        if (changed != current)
        {
            changed = current;
            changedSince = now;
            return (null, null);
        }
        if (now - changedSince < SettleMilliseconds)
        {
            return (null, null);
        }
        var (exp, archetypeExp) = expAtStart is { } before && ReadParty() is { } after
            ? PartyExp.Awarded(before, after)
            : (0, 0);
        // The results screen's line was said already, so the purse's would say the same again.
        var said = screenHeard ? null : Says(current.Money - start.Money, current.Mag - start.Mag, exp, archetypeExp);
        var logged = string.Create(CultureInfo.InvariantCulture,
            $"purse money={current.Money - start.Money} mag={current.Mag - start.Mag} exp={exp} archetypeExp={archetypeExp} screen={(screenHeard ? "yes" : "no")}");
        screenHeard = false;
        wonAt = null;
        atStart = null;
        expAtStart = null;
        expRoseAt = null;
        changed = null;
        return (said, logged);
    }

    private (int Money, int Mag)? Read() =>
        purse.Money() is { } money && purse.Mag() is { } mag ? (money, mag) : null;

    /// <summary>The units' EXP while <see cref="ExpOn"/> is on, or null; read only then.</summary>
    private Dictionary<int, UnitExp>? ReadParty() => Party is { } party && On() && ExpOn() ? PartyExp.Read(party) : null;

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();

    /// <summary>Holds what is said through it while the results line waits, or while the purse is rising and its line is
    /// about to be said (#1092: a rank-up line came 34 ms before it on 2026-12-01).</summary>
    private sealed class HeldBehind(BattleRewards rewards, IAnnouncer next) : IAnnouncer
    {
        public void Announce(Announcement announcement)
        {
            ArgumentNullException.ThrowIfNull(announcement);
            lock (rewards.gate)
            {
                if (rewards.pending is not null || rewards.releasing || rewards.changed is not null ||
                    rewards.expRoseAt is { } rose &&
                        (rewards.queuedBehind.Count > 0 || rewards.Now() - rose <= HoldMilliseconds))
                {
                    rewards.queuedBehind.Add((next, announcement));
                    return;
                }
            }
            next.Announce(announcement);
        }
    }
}
