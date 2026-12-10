using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>What <see cref="BattleRewards"/> knows of the results screen apart from its "Victory": the line a heard
/// screen waits with, and the once-per-screen guard (#1764): when a screen's line was taken, or the screen last filled,
/// and its numbers, so a "Victory" or a fill of the same numbers within
/// <see cref="BattleRewards.SameScreenMilliseconds"/> says it no more. Not thread-safe: its owner calls it under its
/// own gate.</summary>
internal sealed class ResultsScreenGuard
{
    private const long Never = long.MinValue / 2;

    private long saidAt = Never;
    private BattleResultNumbers numbers;

    /// <summary>The line of a screen heard before any "Victory", waiting for one or for <see cref="AloneAt"/>; null
    /// when none waits.</summary>
    public string? Line { get; private set; }

    /// <summary>The waiting screen's spoils.</summary>
    public IReadOnlyList<BattleSpoil> Spoils { get; private set; } = [];

    /// <summary>Whether a screen was heard and not yet answered by the purse's watch.</summary>
    public bool Heard { get; set; }

    /// <summary>When the waiting line is said alone, if no "Victory" comes.</summary>
    public long AloneAt { get; private set; }

    /// <summary>Whether a screen's line was taken, or its screen filled, lately enough to be this screen's.</summary>
    public bool Said(long now) => now - saidAt <= BattleRewards.SameScreenMilliseconds;

    /// <summary>A new battle starts: forgets the waiting line and that a screen was said.</summary>
    public void Reset()
    {
        Drop();
        Heard = false;
        saidAt = Never;
    }

    /// <summary>Drops the waiting line and its spoils.</summary>
    public void Drop()
    {
        Line = null;
        Spoils = [];
    }

    /// <summary>The screen's line is taken at <paramref name="now"/>, to be said.</summary>
    public void Take(long now) => saidAt = now;

    /// <summary>"Victory" played at <paramref name="now"/>: a loss or escape forgets the screen; a win with a waiting
    /// line takes it.</summary>
    public void Victory(long now, bool won)
    {
        saidAt = !won ? Never : Line is not null ? now : saidAt;
        Drop();
        Heard = won && Heard;
    }

    /// <summary>The screen filled with <paramref name="filled"/> at <paramref name="now"/>: whether it is the same
    /// screen again, which says nothing more and keeps the guard open.</summary>
    public bool Fills(long now, BattleResultNumbers filled)
    {
        var again = Said(now) && filled == numbers;
        numbers = filled;
        if (again)
        {
            saidAt = now;
        }
        return again;
    }

    /// <summary>Holds a screen's <paramref name="line"/> and <paramref name="spoils"/> until a "Victory" or
    /// <paramref name="aloneAt"/>.</summary>
    public void Wait(string line, IReadOnlyList<BattleSpoil> spoils, long aloneAt)
    {
        Line = line;
        Spoils = spoils;
        AloneAt = aloneAt;
    }
}
