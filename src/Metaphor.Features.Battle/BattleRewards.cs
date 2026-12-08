using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says a won battle's money and MAG (#166): "Gained 30 MAG and 240 money" (the money held was dropped, #1092).
/// The idea of saying the results is Unseen Desire's (0.1.9 release notes, docs/raw-sources/unseen-desire-0.1.9-2026-11-28.md,
/// "Battle results"; GPL-3.0 per its docs, idea only, no code read; #921). The purse is read as
/// "Victory" plays (#1450) and watched after it; what rose is said, queued, once both have held for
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
/// isn't heard. The line's words are <see cref="ResultsLine"/>'s and the purse's watch <see cref="PurseWatch"/>'s.
/// Safe to call from several threads.</summary>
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

    /// <summary>How long a results screen heard with no "Victory" waits for one before its line is said alone. In the
    /// 2026-12-04c by-ear session (Debug, main 500e91b0, game build 548ddc95…, Steam 18330018; log outside git) chapter
    /// 1's four story fights filled the screen (<c>afterVictory=False</c>) and played no "Victory", so the line waited
    /// for one and was never said. In the one logged fight with both (2026-12-04), "Victory" came 1.8 s before the
    /// screen; one heard before it is unlogged, so this wait is <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public const long ScreenAloneMilliseconds = 3_000;

    /// <summary>How long after a screen's line is taken, or the screen last filled, a fill of the same numbers or a
    /// "Victory" counts as that screen's again (#1764). A start wipe was the only other end to it, and the 2026-12-08
    /// by-ear session (Debug, main b8daf254, game build 548ddc95…; log outside git) had two fights with none, whose
    /// results went unsaid. No screen filled twice is logged, so this length is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const long SameScreenMilliseconds = 10_000;

    private readonly IBattlePurse purse;
    private readonly IAnnouncer announcer;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private readonly HeldLines held;
    private readonly PurseWatch watch;
    private string? pending;
    private long pendingAt;
    private bool purseCloses;
    private string? shown;
    private long shownUntil;
    private long? victoryAt;
    // #1385: a win's results lines are one set, so none replaces another while they wait.
    private SpeechSet results = new("results");
    private string? screenLine;
    private IReadOnlyList<BattleSpoil> screenSpoils = [];
    private IReadOnlyList<BattleSpoil> pendingSpoils = [];
    private bool screenHeard;
    private long screenAloneAt;
    // When the screen's line was taken (to say after "Victory" or alone) or its screen last filled, and its numbers: a
    // "Victory" or a fill of the same numbers within SameScreenMilliseconds says it no more.
    private long screenSaidAt = long.MinValue / 2;
    private BattleResultNumbers screenNumbers;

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
        watch = new PurseWatch(Read, ReadParty);
        held = new HeldLines(gate);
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
        return held.Behind(next, Holds);
    }

    // Under the gate: the results line waits, or the purse is rising and its line is about to be said (#1092: a
    // rank-up line came 34 ms before it on 2026-12-01).
    private bool Holds() => pending is not null || screenLine is not null && On() || watch.Rising ||
        watch.ExpRoseAt is { } rose && (held.Count > 0 || Now() - rose <= HoldMilliseconds);

    // Under the gate: a screen's line was taken, or its screen filled, lately enough to be this screen's (#1764).
    private bool ScreenSaid(long now) => now - screenSaidAt <= SameScreenMilliseconds;

    /// <summary>A start wipe stops any watch; "Victory" takes the purse and starts the watch; another ending stops it.
    /// </summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == BattleStartLine.Layout)
        {
            lock (gate)
            {
                watch.Start();
                pending = null;
                shown = null;
                victoryAt = null;
                screenLine = null;
                screenSpoils = [];
                pendingSpoils = [];
                screenHeard = false;
                screenSaidAt = long.MinValue / 2;
                held.Clear();
            }
        }
        else if (played.Layout == BattleEndLine.Layout &&
            played.Animation is BattleEndLine.VictoryAnimation or BattleEndLine.EscapedAnimation
                or BattleEndLine.DefeatedAnimation)
        {
            var won = played.Animation == BattleEndLine.VictoryAnimation;
            // The EXP the results screen awards, taken as "Victory" plays; money and MAG are the purse's line alone.
            var line = won && On() && ExpOn() && AwardedExp?.Invoke() is { } awarded
                ? ResultsLine.ExpSays(awarded.Exp, awarded.ArchetypeExp)
                : null;
            var purseNow = won ? Read() : null;
            var expNow = won ? ReadParty() : null;
            var now = Now();
            lock (gate)
            {
                var watched = watch.Ended(now, won, purseNow, expNow);
                victoryAt = won ? now : null;
                // Kept (#1450): the player's own move waits for the results line rather than cutting it.
                results = won ? new SpeechSet("results") { Kept = true } : results;
                // A results screen heard before "Victory" played is said after it, as one heard after is; one already
                // said alone is not said again.
                // A screen waiting to be said alone is not said yet, whatever was said before it.
                pending = won ? screenLine ?? (ScreenSaid(now) ? null : line) : null;
                pendingSpoils = won && screenLine is not null ? screenSpoils : [];
                screenSaidAt = !won ? long.MinValue / 2 : screenLine is not null ? now : screenSaidAt;
                screenLine = null;
                screenSpoils = [];
                screenHeard = won && screenHeard;
                pendingAt = now + ResultsDelayMilliseconds;
                // Only a watched purse takes the line off the screen again, so only then is it offered.
                purseCloses = watched;
                shown = null;
                shownUntil = now + WaitMilliseconds;
                held.Clear();
            }
            if (won && purseNow is { } taken)
            {
                // That the rewards aren't in the purse yet as "Victory" plays is what the purse line rests on (#1450).
                Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                    $"victory purse money={taken.Money} mag={taken.Mag}"));
            }
        }
    }

    /// <summary>The EXP and archetype EXP the results screen awards as "Victory" plays, or null when unknown; none when
    /// unset. The enemy tables' sums aren't it (2026-12-01 by ear, #1092: 495 and 180 said, 1067 and 467 shown), and no
    /// read of the screen's own values is located yet, so the module leaves it unset; the units' EXP rises only as the
    /// results close, so <see cref="Party"/>'s joins the purse's line instead.</summary>
    public Func<(int Exp, int ArchetypeExp)?>? AwardedExp { get; init; }

    /// <summary>The party units' EXP (#1092): with <see cref="ExpOn"/>, read as "Victory" plays and again as the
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
    /// <see cref="ResultsDelayMilliseconds"/> after "Victory", or at once when that has passed, or
    /// <see cref="ScreenAloneMilliseconds"/> after the screen when no "Victory" comes; once a screen
    /// (<see cref="SameScreenMilliseconds"/>), and the purse's rise that follows says nothing. The screen's
    /// <paramref name="spoils"/> (#166) follow the line, named by <see cref="Spoils"/>, which hears the names the
    /// screen's fill fetches, so the line waits at least <see cref="SpoilNames.WatchMilliseconds"/> for them. A Debug build logs them either way.</summary>
    public void Opened(BattleResultNumbers numbers, IReadOnlyList<BattleSpoil>? spoils = null)
    {
        // The battle is over: the last action's line goes first, not after the level-up screens.
        ScreenOpened?.Invoke();
        var exp = ExpOn();
        var on = On() && ScreenOn();
        var line = on
            ? ResultsLine.Says(numbers.Money, numbers.Mag, exp ? numbers.Exp : 0, exp ? numbers.ArchetypeExp : 0)
            : null;
        var items = on && spoils is not null ? spoils : [];
        if (items.Count > 0)
        {
            Spoils?.Watch();
        }
        var now = Now();
        bool afterVictory;
        var again = false;
        lock (gate)
        {
            afterVictory = victoryAt is not null;
            if (line is not null || items.Count > 0)
            {
                screenHeard = true;
                again = ScreenSaid(now) && numbers == screenNumbers;
                screenNumbers = numbers;
                if (again)
                {
                    // Once a screen: a second fill of the same screen is not said again.
                    screenSaidAt = now;
                }
                else if (victoryAt is { } victory)
                {
                    pending = line ?? string.Empty;
                    pendingSpoils = items;
                    var named = items.Count > 0 ? now + SpoilNames.WatchMilliseconds : now;
                    pendingAt = Math.Max(named, victory + ResultsDelayMilliseconds);
                    victoryAt = null;
                    screenSaidAt = now;
                }
                else
                {
                    screenLine = line ?? string.Empty;
                    screenSpoils = items;
                    // Said alone if no "Victory" comes (story fights play none), the spoils' names given their time.
                    var named = items.Count > 0 ? now + SpoilNames.WatchMilliseconds : now;
                    screenAloneAt = Math.Max(named, now + ScreenAloneMilliseconds);
                }
            }
        }
        var ids = string.Join(',', (spoils ?? []).Select(spoil =>
            string.Create(CultureInfo.InvariantCulture, $"0x{spoil.ItemId:x}x{spoil.Count}")));
        Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"results screen exp={numbers.Exp} archetypeExp={numbers.ArchetypeExp} money={numbers.Money} mag={numbers.Mag} spoils={ids} afterVictory={afterVictory} said={(line is null && items.Count == 0 ? "no" : again ? "again" : "yes")}"));
    }

    /// <summary>Told as each results screen fills, before anything is said: the battle is over, so the module ends the
    /// action under way there and its line comes before the results (in the 2026-12-04c story fights, which play no
    /// "Victory", the killing blows were said only as the battle scene ended, after the level-up screens, up to 100 s
    /// late). None when unset.</summary>
    public Action? ScreenOpened { get; init; }

    /// <summary>Names the results screen's spoils (#166); none when unset, so they are said unnamed.</summary>
    public SpoilNames? Spoils { get; init; }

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

    private void Tick()
    {
        var now = Now();
        List<(IAnnouncer Through, Announcement Line)> due = [];
        string? said = null;
        string? logged = null;
        SpeechSet set;
        lock (gate)
        {
            var alone = screenLine is not null && victoryAt is null && now >= screenAloneAt;
            if (alone && screenLine is { } screen)
            {
                // No "Victory" came for the screen (a story fight): its line is said now, once this battle.
                results = new SpeechSet("results") { Kept = true };
                pending = screen;
                pendingSpoils = screenSpoils;
                pendingAt = now;
                screenLine = null;
                screenSpoils = [];
                purseCloses = false;
                screenSaidAt = now;
            }
            set = results;
            if (pending is { } numbers && now >= pendingAt)
            {
                var names = pendingSpoils.Count > 0 ? Spoils?.Names() ?? [] : [];
                var spoils = Spoils is { } naming ? naming.Says(pendingSpoils) : SpoilNames.Says(pendingSpoils, []);
                var line = WithSpoils(numbers, spoils);
                if (line.Length > 0)
                {
                    due.Add((announcer, Result(line, set)));
                }
                held.MoveTo(due);
                pending = null;
                // Lines sent behind while these are said still wait for them; see HeldLines.Release.
                held.Releasing = due.Count > 0;
                shown = purseCloses && line.Length > 0 ? line : null;
                var when = alone
                    ? "with no Victory"
                    : string.Create(CultureInfo.InvariantCulture,
                        $"after {now - (pendingAt - ResultsDelayMilliseconds)} ms");
                logged = string.Create(CultureInfo.InvariantCulture,
                    $"results line said {when} spoils={pendingSpoils.Count} names={string.Join('|', names)}");
                pendingSpoils = [];
            }
            if (logged is null)
            {
                bool moved;
                (said, logged, moved) = watch.Watch(now, screenHeard);
                if (moved)
                {
                    // The purse rises as the results close, so the results line leaves the screen.
                    shown = null;
                }
                if (logged is not null)
                {
                    screenHeard = false;
                }
                if (said is not null && pending is null)
                {
                    // Lines sent behind meanwhile wait until the purse line has been said; see HeldLines.Release.
                    held.Releasing = true;
                }
                else if (logged is not null && pending is null && held.Count > 0)
                {
                    // The settled purse said nothing (a net loss, say): what waited is not left stuck.
                    held.MoveTo(due);
                    held.Releasing = true;
                }
            }
            if (watch.ExpRoseAt is { } rose && now - rose > HoldMilliseconds && pending is null && !held.Releasing &&
                !watch.Rising)
            {
                // No results line came within the limit, so what waited is said.
                // Kept set, far back, so the same rise isn't taken for a new one.
                watch.ExpRoseAt = long.MinValue / 2;
                held.MoveTo(due);
                held.Releasing = due.Count > 0;
            }
        }
        if (logged is not null)
        {
            Log?.Invoke(logged);
        }
        if (due.Count > 0)
        {
            held.Release(due);
        }
        if (said is not null)
        {
            try
            {
                announcer.Announce(Result(said, set));
            }
            finally
            {
                bool waiting;
                lock (gate)
                {
                    waiting = held.Releasing && pending is null;
                }
                if (waiting)
                {
                    held.Release([]);
                }
            }
        }
    }

    // A results line: a battle event of the win's set that never goes stale (#1326, #1385).
    private static Announcement Result(string text, SpeechSet set) =>
        new(text, Interrupt: false) { Kind = SpeechKind.BattleEvent, Lasting = true, Set = set };

    // The fill sets the item rows after the number lines, so the spoils come after the numbers' line; that the screen
    // shows them in that order is [NEEDS VERIFICATION] by ear (docs/findings/battle-results-screen-spoils-static.md).
    private static string WithSpoils(string numbers, string? spoils) =>
        spoils is null ? numbers : numbers.Length == 0 ? spoils : numbers + ". " + spoils;

    private (int Money, int Mag)? Read() =>
        purse.Money() is { } money && purse.Mag() is { } mag ? (money, mag) : null;

    /// <summary>The units' EXP while <see cref="ExpOn"/> is on, or null; read only then.</summary>
    private Dictionary<int, UnitExp>? ReadParty() => Party is { } party && On() && ExpOn() ? PartyExp.Read(party) : null;

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();
}
