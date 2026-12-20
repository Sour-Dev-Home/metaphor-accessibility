using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says each battle action as one line once its hits are in (#1449, #855; the maintainer's decisions of
/// 2026-12-03), in place of a line per hit, which speech couldn't keep up with: four hits landed within 0.4 s and only
/// the first was heard. The move's name is said as the action starts (<see cref="Named"/>, #1709), then the numbers in
/// party or enemy order and the exceptions by name: "98, 170, 148, 125. Hulkenberg weak. Basilio Anxiety." A target the
/// start line named is left out of a result on it alone. A party member left under <see cref="LowHpShare"/> of max HP
/// gets their HP last ("Strohl 3 HP."); an enemy whose bar crosses an eighth gets its rough level ("about 3 eighths
/// left"), never its HP. A single hit on one target keeps the line it says on its own. Each line is its own
/// <see cref="SpeechSet"/> and lasting, so no later line replaces it or lets it go stale. Safe to call from several
/// threads.</summary>
/// <remarks>
/// <para>An action ends <see cref="SettleMilliseconds"/> after its latest hit or note (#1679), or sooner at the next
/// signal the battle code already hears: the next move or item banner
/// (<see cref="Next"/>, #1437), a turn starting (<see cref="TurnLine"/>, but see <see cref="TurnStarted"/>), a party
/// member's command panel coming back after the action (<see cref="MemberTurnLine.PanelReturned"/>, #1486: 0.7 to 1.9 s
/// after the action's last hit and before the player's menu,
/// docs/findings/battle-command-panel-returns-after-an-action-logged.md) or showing (<see cref="MemberTurnLine"/>), the turn panel's end animation (<see cref="BattleEndLine"/>, up to 3 s after the
/// last enemy's defeating hit, docs/findings/battle-turn-side-start-and-end-layouts-logged.md) or the battle ending
/// (<see cref="HitLines.BattleOver"/>). In the 2026-12-03 ambush (#1449, game build 548ddc95…, Steam 18330018) each
/// action's hits landed within 0.4 s (Myriad Shots, 1608561 to 1608958 ms), and the next action's hits came seconds
/// later (Raging Edge, 1615483); "Your turn" came about 0.1 s after the last hit line was started (1619901). An action
/// with no banner joins the one before it while that one hasn't settled, as hit sets did (#1437); after the settle it
/// is its own line, with no name.</para>
/// <para>A hit with no number comes as a note from <see cref="HitWords.ResultWord"/> (#1679): "missed", "nulled".</para>
/// </remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleActionLines)]
public sealed partial class ActionLines : ILayoutAnimationObserver
{
    /// <summary>The share of max HP under which a party member's HP is said (the maintainer, 2026-12-03).</summary>
    public const double LowHpShare = 0.25;

    /// <summary>How long after an action's latest hit or note its line is said when nothing has ended it sooner (#1679).
    /// Sized from the logged hit spacing (docs/findings/battle-action-hit-spacing-logged.md): one action's hits came at
    /// most 269 ms apart, the next result at least 467 ms after an action's last hit. The margins are thin, so a hitch
    /// could split an action in two, <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public const int SettleMilliseconds = 400;

    /// <summary>How long after the last hit a hit with no banner and no command may be the guest's attack (#2131).
    /// </summary>
    public const int GuestAfterMilliseconds = 1000;

    // The state, under one gate. The rest of the class is in ActionLines.Input.cs (hits, notes and commands taken in),
    // ActionLines.Turn.cs (the action's start and the turn signals) and ActionLines.End.cs (ending it and composing its line).
    private readonly IAnnouncer announcer;
    private readonly Func<BattleHit, string> label;
    private readonly ActionLineCues sounds;
    private readonly TimeProvider time;
    private ITimer? settle;
    private long settleSerial;
    private readonly Lock gate = new();
    private readonly List<ActionHit> hits = [];
    private readonly List<(BattleHit Hit, string Part)> notes = [];
    private readonly List<Announcement> held = [];
    private string? name;
    private List<string>? aimed;
    private string? startTarget;
    private bool bannerSaid;
    private bool bannered;
    private bool commandPending;
    private long lastHitAt = long.MinValue / 2;
    private bool awaitingHits;
    private long serial;
    private int damageSaid;
    private bool lineHadDamage;

    /// <summary>The first lines that say "damage" in play (#1577); a few, so #1555's short lines stay short.</summary>
    public const int DamageWordLimit = 3;

    /// <summary>How many action lines of a session say "damage" after their number before the short form (#1577: the
    /// bare "Opening Volley: Enemy, 25" left the maintainer unsure what 25 was); <see cref="DamageWordLimit"/> in play.
    /// None when 0, the default.</summary>
    public int DamageWords { get; set; }

    /// <summary>The tip's id in the list of tips heard.</summary>
    public const string TipId = "battle-action-line";

    /// <summary>What the tip after the first damage line says (#1577), once ever through the tip store.</summary>
    public const string TipText =
        "The skill and target are said as a move starts, the damage after its hits. Eighths are the enemy's health left.";

    /// <summary>Told after a line with damage is said, so the one-time tip can follow it (#1577); the tip store says it
    /// once. None when null.</summary>
    public Action? Tip { get; set; }

    /// <summary>Action lines said through <paramref name="announcer"/>, each target named by <paramref name="label"/>
    /// (the hit lines' <see cref="HitLines.Label"/>) as the line is made, so an enemy numbered by a later hit of the
    /// same action is named by that number. The label must not call back into this. The hit sounds before a line
    /// (#636) are spaced by <paramref name="time"/>, the mod's clock (#1872).</summary>
    public ActionLines(IAnnouncer announcer, Func<BattleHit, string> label, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(time);
        this.announcer = announcer;
        this.label = label;
        this.time = time;
        sounds = new ActionLineCues(this.time);
    }

    /// <summary>Whether actions are said as one line (<see cref="BattleFeature.BattleActionLines"/>); off when unset.
    /// Off, every call here takes nothing, so the hits, names and conditions speak as before.</summary>
    public Func<bool> On { get; init; } = () => false;

    /// <summary>An enemy's name for the exceptions, such as the target cursor's (<see cref="EnemyNames"/>): "Spear weak"
    /// (#855's decision of 2026-12-03). Null keeps the hit lines' label ("Third enemy"). None when unset. The numbers'
    /// order stays <see cref="ActionHit.Order"/>, left to right with the screen order on (#1447).</summary>
    public Func<BattleHit, string?> EnemyName { get; set; } = _ => null;

    /// <summary>A target by its place, never its name, for a bar (#1555: by position, no names), such as
    /// <see cref="HitLines.Place"/>; the label given to the constructor when unset.</summary>
    public Func<BattleHit, string>? Place { get; set; }

    /// <summary>The one party member who could be acting with no command panel this turn, such as a guest, by name; null
    /// when none or more than one (<see cref="MemberTurnLine.Unpanelled"/>). None when unset.</summary>
    public Func<string?> Unpanelled { get; set; } = () => null;

    /// <summary>How the line gives its hits' results (#2284, <see cref="BattleChoices.HitResult"/>): words, as when
    /// unset; sounds, the most notable result as <see cref="ResultCue"/> after the hit sounds and its words left out
    /// where the sound says them all; or both.</summary>
    public Func<HitResultLevel> ResultLevel { get; set; } = () => HitResultLevel.Words;

    /// <summary>Plays an action's hit result sound (#2284, <see cref="HitResultCue"/>); none when null.</summary>
    public Action<HitResult>? ResultCue { get; set; }

    /// <summary>Whether a result's sound would be heard now (its cue on and above 0); a result whose sound wouldn't
    /// keeps its words in sounds. Every one is heard when unset.</summary>
    public Func<HitResult, bool> ResultHeard { get; set; } = _ => true;

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [BattleEndLine.Layout];
}
