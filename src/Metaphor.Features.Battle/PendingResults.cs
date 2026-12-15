using System.Globalization;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>The results line <see cref="BattleRewards"/> has ready to say (#1092): its numbers and spoils, when it is
/// due, and, once said, whether it is still on the screen for the repeat key. Not thread-safe: its owner calls it under
/// its own gate.</summary>
internal sealed class PendingResults
{
    private string? numbers;
    private IReadOnlyList<BattleSpoil> spoils = [];
    private long at;
    private bool purseCloses;
    private string? shown;
    private long shownUntil;

    /// <summary>Whether a line waits to be said.</summary>
    public bool Waiting => numbers is not null;

    /// <summary>The line said, while its screen is up at <paramref name="now"/>; null otherwise.</summary>
    public string? OnScreen(long now) => now <= shownUntil ? shown : null;

    /// <summary>Forgets the waiting line and the one on the screen.</summary>
    public void Clear()
    {
        numbers = null;
        spoils = [];
        shown = null;
    }

    /// <summary>The results have closed: no line is on the screen.</summary>
    public void LeaveScreen() => shown = null;

    /// <summary>A battle ended at <paramref name="now"/>: <paramref name="line"/> (null for none) and
    /// <paramref name="with"/> its spoils wait for <see cref="BattleRewards.ResultsDelayMilliseconds"/>. Only a purse
    /// <paramref name="watched"/> takes the line off the screen again, so only then is it offered there.</summary>
    public void Ended(string? line, IReadOnlyList<BattleSpoil> with, long now, bool watched)
    {
        Wait(line, with, now + BattleRewards.ResultsDelayMilliseconds);
        purseCloses = watched;
        shown = null;
        shownUntil = now + BattleRewards.WaitMilliseconds;
    }

    /// <summary><paramref name="line"/> and its spoils wait until <paramref name="due"/>.</summary>
    public void Wait(string? line, IReadOnlyList<BattleSpoil> with, long due)
    {
        numbers = line;
        spoils = with;
        at = due;
    }

    /// <summary><paramref name="line"/> is due at <paramref name="now"/> with no "Victory", so nothing takes it off the
    /// screen.</summary>
    public void Alone(string line, IReadOnlyList<BattleSpoil> with, long now)
    {
        Wait(line, with, now);
        purseCloses = false;
    }

    /// <summary>Takes the line when it is due at <paramref name="now"/>, its spoils named by <paramref name="names"/>:
    /// what it says, which may be empty, and its dev-mode log line; null while none is due. <paramref name="alone"/>
    /// says no "Victory" came, for the log.</summary>
    public (string Line, string Logged)? Take(long now, bool alone, SpoilNames? names)
    {
        if (numbers is not { } waiting || now < at)
        {
            return null;
        }
        var named = spoils.Count > 0 ? names?.Names() ?? [] : [];
        var line = ResultsLine.WithSpoils(waiting, names is null ? SpoilNames.Says(spoils, []) : names.Says(spoils));
        var when = alone
            ? "with no Victory"
            : string.Create(CultureInfo.InvariantCulture,
                $"after {now - (at - BattleRewards.ResultsDelayMilliseconds)} ms");
        var logged = string.Create(CultureInfo.InvariantCulture,
            $"results line said {when} spoils={spoils.Count} names={string.Join('|', named)}");
        shown = purseCloses && line.Length > 0 ? line : null;
        numbers = null;
        spoils = [];
        return (line, logged);
    }
}
