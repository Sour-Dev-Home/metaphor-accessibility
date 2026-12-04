using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says "Ambushed" when a battle opens with the enemy striking first (#626): its start wipe's layout plays
/// <see cref="AmbushAnimation"/>. Other starts say nothing; a player-advantage start isn't told apart from a plain one
/// yet (<c>[NEEDS VERIFICATION]</c>).</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): <c>BattleCutInWipeLayout</c> played 910 at both enemy-first starts
/// in four Debug session logs and 906 at the ten others
/// (docs/findings/battle-turn-side-start-and-end-layouts-logged.md). The word is the mod's own.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleStart)]
public sealed class BattleStartLine(IAnnouncer announcer) : ILayoutAnimationObserver
{
    /// <summary>The battle start wipe's layout class.</summary>
    public const string Layout = "BattleCutInWipeLayout@ui@app";

    /// <summary>The animation it plays when the enemy strikes first.</summary>
    public const int AmbushAnimation = 910;

    private readonly IAnnouncer announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [Layout];

    /// <summary>Says "Ambushed" for <see cref="AmbushAnimation"/>, queued.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == Layout && played.Animation == AmbushAnimation)
        {
            announcer.Announce(new Announcement("Ambushed", Interrupt: false) { Kind = SpeechKind.Urgent });
            AmbushPlayed?.Invoke();
        }
    }

    /// <summary>Told after "Ambushed" is said, so the first enemy turn's line is left to it (#1449,
    /// <see cref="TurnLine.Ambushed"/>). None when null.</summary>
    public Action? AmbushPlayed { get; init; }
}

/// <summary>Says "Battle!" when a battle opens without an ambush (#696, the maintainer's Q32 of 2026-11-22: "Battle!"
/// when a field strike becomes a command battle): its start wipe's layout plays <see cref="FirstAnimation"/> or
/// <see cref="SecondAnimation"/>.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): in the 2026-11-29 to 12-01e Debug logs every non-ambush start played
/// <c>906</c> or <c>907</c> right after the engage press, and the ones checked came after field strikes; <c>910</c> is
/// the ambush (docs/findings/field-kill-rewards-and-strike-battle-start-logged.md). So a start not from a strike may say
/// it too. What tells 906 from 907, and whether a scripted battle plays either, is <c>[NEEDS VERIFICATION]</c>. The
/// word is the maintainer's.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleBegins)]
public sealed class BattleBeginsLine(IAnnouncer announcer) : ILayoutAnimationObserver
{
    /// <summary>What a non-ambush start is said as.</summary>
    public const string Text = "Battle!";

    /// <summary>A non-ambush start wipe's animation; logged after strikes that stunned the enemy (2026-12-01d and e),
    /// but whether stunning is what selects it is <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int FirstAnimation = 906;

    /// <summary>The other non-ambush start wipe's animation; logged once after strikes that didn't stun (2026-12-01e) and
    /// once with no strike seen (2026-12-01c), <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int SecondAnimation = 907;

    private readonly IAnnouncer announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [BattleStartLine.Layout];

    /// <summary>Says "Battle!" for a non-ambush start, queued.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        if (played.Layout == BattleStartLine.Layout &&
            played.Animation is FirstAnimation or SecondAnimation)
        {
            announcer.Announce(new Announcement(Text, Interrupt: false) { Kind = SpeechKind.BattleEvent });
        }
    }
}

/// <summary>Says how a battle ended (#166): "Victory", "Escaped" or "Defeated", as the turn panel's layout plays its
/// closing animation, queued behind the last hit lines. The results screen's numbers are not read yet.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): <c>TurnInfoLayout</c> played 2572 after the last enemy fell (three
/// battles), 2570 after an escape (three) and 2571 after the protagonist fell (two), once each battle, in four Debug
/// session logs (docs/findings/battle-turn-side-start-and-end-layouts-logged.md). The words are the mod's own.
/// </remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleEnd)]
public sealed class BattleEndLine(IAnnouncer announcer) : ILayoutAnimationObserver
{
    /// <summary>The turn panel's layout class.</summary>
    public const string Layout = "TurnInfoLayout@ui@app";

    /// <summary>The animation it plays after an escape.</summary>
    public const int EscapedAnimation = 2570;

    /// <summary>The animation it plays after a loss.</summary>
    public const int DefeatedAnimation = 2571;

    /// <summary>The animation it plays after a win.</summary>
    public const int VictoryAnimation = 2572;

    private readonly IAnnouncer announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [Layout];

    /// <summary>Says the ending for one of the three animations, queued; any other says nothing.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        var said = played.Layout != Layout ? null : played.Animation switch
        {
            VictoryAnimation => "Victory",
            EscapedAnimation => "Escaped",
            DefeatedAnimation => "Defeated",
            _ => null,
        };
        if (said is not null)
        {
            announcer.Announce(new Announcement(said, Interrupt: false) { Kind = SpeechKind.BattleEvent }); // #1385
        }
    }
}
