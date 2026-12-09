using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says "Retried to turn 2" after a retry (#262): the package's retry flag (<see cref="BattleRound.RetryBit"/>)
/// rising is taken as one, and the line waits for the turn the battle goes back to, which is the player-turn count once it
/// rises again after the retry, or the first count of a new package. A retry with no turn within
/// <see cref="WaitMilliseconds"/> says nothing. Called on the game's battle thread.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018), read statically
/// (docs/findings/battle-auto-battle-and-retry-state-static.md): the flag sends the battle into
/// <c>btl::phase::Rewind</c>, which restores the package's undo data and finalizes; a wiped party's retry sets it.
/// That the Retry key's Yes sets it too, whether the restore lowers the player-turn count, whether a retry keeps its
/// package or starts a new one, and whether anything clears the flag (if not, a second retry in one package is not
/// heard) are <c>[NEEDS VERIFICATION]</c> by ear, so <see cref="Log"/> takes each round's flag and count in a Debug
/// build.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleRetry)]
public sealed class RetryLine(IAnnouncer announcer, Func<long> clock) : IBattleRoundObserver
{
    /// <summary>How long after a retry its turn may come; a guess to check by ear. Later, the retry is dropped so it
    /// isn't said in another battle.</summary>
    public const long WaitMilliseconds = 30_000;

    private readonly IAnnouncer announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    private readonly Func<long> clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private long package;
    private bool? retrying;
    private bool waiting;
    private long since;
    private long retriedPackage;
    private int? lowest;

    /// <summary>Whether its setting is on, so the package's frames read the round for it; on when unset.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <inheritdoc/>
    public bool Wanted => On();

    /// <summary>A Debug build's log of each round heard; none when null.</summary>
    public Action<string>? Log { get; init; }

    /// <summary>The line for a retry back to <paramref name="turn"/>.</summary>
    public static string Says(int turn) => string.Create(CultureInfo.InvariantCulture, $"Retried to turn {turn}");

    /// <summary>Marks a retry when the flag rises within one package, then says it at the turn it went back to.</summary>
    public void Round(long package, BattleRound round)
    {
        Log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"package=0x{package:x} flags=0x{round.Flags ?? -1:x} turns={round.PlayerTurns?.ToString(CultureInfo.InvariantCulture) ?? "-"}"));
        var now = clock();
        var samePackage = package == this.package;
        this.package = package;
        var wasRetrying = samePackage ? retrying : null;
        if (round.Retrying is { } flag)
        {
            retrying = flag;
        }
        else if (!samePackage)
        {
            retrying = null;
        }
        if (waiting && now - since > WaitMilliseconds)
        {
            waiting = false;
        }
        if (wasRetrying == false && round.Retrying == true)
        {
            waiting = true;
            since = now;
            retriedPackage = package;
            lowest = round.PlayerTurns;
            return;
        }
        if (!waiting || round.PlayerTurns is not { } turns)
        {
            return;
        }
        if (package != retriedPackage)
        {
            // A new package after the retry: its first counted turn is the one the battle went back to.
            if (turns >= 1)
            {
                Say(turns);
            }
            return;
        }
        if (lowest is { } low && turns > low)
        {
            Say(turns);
            return;
        }
        lowest = lowest is { } floor ? Math.Min(floor, turns) : turns;
    }

    private void Say(int turn)
    {
        waiting = false;
        announcer.Announce(new Announcement(Says(turn), Interrupt: false) { Kind = SpeechKind.BattleEvent });
    }
}
