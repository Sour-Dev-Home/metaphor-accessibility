using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says "Auto battle on" when Auto Battle starts and "Auto battle off" when it stops (#257), from the battle
/// Gui's Auto Battle byte (<see cref="BattleRound.AutoBattle"/>). Only a change within one battle package is said: a
/// package first seen with Auto Battle on, or a new package, says nothing. Called on the game's battle thread.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018), read statically
/// (docs/findings/battle-auto-battle-and-retry-state-static.md): the Gui's start sets the byte and its stop clears it,
/// and the stop also runs as a battle is won, lost or interrupted. That the byte follows the R key's start and B's stop
/// in play is <c>[NEEDS VERIFICATION]</c> by ear. The start names the party's tactic ("Auto battle on, Let them decide"),
/// read as it starts (<see cref="AutoBattleTactic"/>, docs/findings/battle-auto-battle-tactic-is-a-unit-word-static.md);
/// that the word follows the Tactics list's choice in play is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleAutoBattle)]
public sealed class AutoBattleLine(IAnnouncer announcer) : IBattleRoundObserver
{
    /// <summary>What Auto Battle's start says.</summary>
    public const string OnText = "Auto battle on";

    /// <summary>What Auto Battle's stop says.</summary>
    public const string OffText = "Auto battle off";

    private readonly IAnnouncer announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    private long package;
    private bool? auto;

    /// <summary>The party's tactic by name now, said after the start; null, the default, says the start alone.</summary>
    public Func<string?> Tactic { get; init; } = () => null;

    /// <summary>The party's tactic as <paramref name="party"/> reads it, named by the Tactics list's own serial
    /// (<see cref="AutoBattleTactic.SerialOf"/>) through <paramref name="serials"/>; null when either is unknown.</summary>
    public static Func<string?> TacticOf(IBattleParty party, MessageSerials serials, TextCleaner cleaner)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        return () => party.Tactic() is { } tactic ? serials.TextOf(AutoBattleTactic.SerialOf(tactic), cleaner) : null;
    }

    /// <summary>Whether its setting is on, so the package's frames read the round for it; on when unset.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <inheritdoc/>
    public bool Wanted => On();

    /// <summary>Says a change of Auto Battle within the same package.</summary>
    public void Round(long package, BattleRound round)
    {
        var before = package == this.package ? auto : null;
        this.package = package;
        if (round.AutoBattle is not { } now)
        {
            // An unread byte keeps the last state, so a read that fails for one frame says nothing.
            if (before is null)
            {
                auto = null;
            }
            return;
        }
        auto = now;
        if (before is { } was && was != now)
        {
            var said = now ? Tactic() is { Length: > 0 } tactic ? $"{OnText}, {tactic}" : OnText : OffText;
            announcer.Announce(new Announcement(said, Interrupt: false) { Kind = SpeechKind.BattleEvent });
        }
    }
}
