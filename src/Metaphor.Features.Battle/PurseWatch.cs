using System.Globalization;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>Watches the purse after a won battle (#166, #1092) for <see cref="BattleRewards"/>: taken as "Victory"
/// plays (#1450), read at most once every <see cref="BattleRewards.ReadEveryMilliseconds"/> for
/// <see cref="BattleRewards.WaitMilliseconds"/> after "Victory", and its rise said once it has held for
/// <see cref="BattleRewards.SettleMilliseconds"/>, with the party units' EXP rise. Not thread-safe: its owner holds its
/// gate around every call.</summary>
internal sealed class PurseWatch(Func<(int Money, int Mag)?> read, Func<Dictionary<int, UnitExp>?> readParty)
{
    private (int Money, int Mag)? atStart;
    private Dictionary<int, UnitExp>? expAtStart;
    private long? wonAt;
    private long lastRead = long.MinValue / 2;
    private (int Money, int Mag)? changed;
    private long changedSince;

    /// <summary>When the party's EXP was seen to rise after the win, the first sign of the results closing; null
    /// before. Its owner sets it far back once what waited on it has been said, so the same rise isn't taken again.
    /// </summary>
    public long? ExpRoseAt { get; set; }

    /// <summary>Whether the purse has changed and its line is about to be said.</summary>
    public bool Rising => changed is not null;

    /// <summary>A battle starts: stops any watch.</summary>
    public void Start()
    {
        atStart = null;
        expAtStart = null;
        ExpRoseAt = null;
        wonAt = null;
        changed = null;
    }

    /// <summary>A battle ended at <paramref name="now"/>: a win is watched from the <paramref name="purse"/> and
    /// <paramref name="exp"/> read as "Victory" plays, when the purse read, and any other ending stops the watch.
    /// Returns whether it is watched. The rewards are added only as the results close (#1092), and a battle may play no
    /// start wipe (#1450: the 2026-12-03 mimic chest fight), so a start's reading may be a battle old, with gains
    /// between battles in it.</summary>
    public bool Ended(long now, bool won, (int Money, int Mag)? purse, Dictionary<int, UnitExp>? exp)
    {
        atStart = won ? purse : null;
        expAtStart = won ? exp : null;
        wonAt = won && atStart is not null ? now : null;
        ExpRoseAt = null;
        changed = null;
        return wonAt is not null;
    }

    /// <summary>Reads the purse while watched and returns what its settled rise says and logs, given whether the
    /// results screen's line was said already (<paramref name="screenHeard"/>), and whether the purse has moved from
    /// the start's, which takes the results line off the screen.</summary>
    public (string? Said, string? Logged, bool Moved) Watch(long now, bool screenHeard)
    {
        if (wonAt is not { } won || atStart is not { } start || now - lastRead < BattleRewards.ReadEveryMilliseconds)
        {
            return (null, null, false);
        }
        lastRead = now;
        if (now - won > BattleRewards.WaitMilliseconds)
        {
            wonAt = null;
            changed = null;
            return (null, null, false);
        }
        // The party's EXP rises as the results close, a little before the purse: the first sign of the battle's end.
        if (ExpRoseAt is null && expAtStart is { } first && readParty() is { } later &&
            PartyExp.Awarded(first, later) is not (0, 0))
        {
            ExpRoseAt = now;
        }
        if (read() is not { } current || current == start)
        {
            changed = null;
            return (null, null, false);
        }
        if (changed != current)
        {
            changed = current;
            changedSince = now;
            return (null, null, true);
        }
        if (now - changedSince < BattleRewards.SettleMilliseconds)
        {
            return (null, null, true);
        }
        var (exp, archetypeExp) = expAtStart is { } before && readParty() is { } after
            ? PartyExp.Awarded(before, after)
            : (0, 0);
        // The results screen's line was said already, so the purse's would say the same again.
        var said = screenHeard ? null : ResultsLine.Says(current.Money - start.Money, current.Mag - start.Mag, exp, archetypeExp);
        var logged = string.Create(CultureInfo.InvariantCulture,
            $"purse money={current.Money - start.Money} mag={current.Mag - start.Mag} exp={exp} archetypeExp={archetypeExp} screen={(screenHeard ? "yes" : "no")}");
        wonAt = null;
        atStart = null;
        expAtStart = null;
        ExpRoseAt = null;
        changed = null;
        return (said, logged, true);
    }
}
