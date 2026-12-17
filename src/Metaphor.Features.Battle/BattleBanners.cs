using System.Globalization;
using System.Text.RegularExpressions;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>What the banner hook calls on <see cref="BattleBanners"/>: a port the recording decorates (#1872).</summary>
public interface IBattleBanners
{
    /// <inheritdoc cref="BattleBanners.Shown"/>
    string? Shown(int kind, int id, BannerName? subject = null);
}

/// <summary>Says the battle's in-turn situation banner (#692): boss warnings, stat changes, waiting and fleeing, "Not
/// enough MP!", turn icons gained or lost. A banner of <see cref="SituationKind"/> is the message at its id's position
/// in <see cref="SituationFile"/>; it is said queued, after the hit lines already waiting, and the same banner shown
/// again within <see cref="RepeatMilliseconds"/> for the same subject is not said again. Other kinds say nothing. The
/// subject's name the banner fills in (<c>&lt;V 0&gt;</c>, #739) is said when <see cref="NamesOn"/> and the hook read
/// it from message variable slot 0, as a serial <see cref="SerialName"/> knows or as text; otherwise it is left out, as
/// is any other <c>&lt;V n&gt;</c>. Safe to call from several threads.</summary>
/// <remarks>
/// <para>On build 548ddc95… (Steam build 18330018) the banner component's two show functions map kind 2 to message-file
/// table entry 9, <c>message/system/jyokyo_help_Message.msg</c>, at position id
/// (docs/findings/battle-situation-banner-text-static.md).</para>
/// <para>The idea of reading the in-turn banner comes from Arcana, the Persona 3 Reload accessibility mod
/// (<c>ChipsAhoiMcCoy/arcana</c>, Zlib licence, release v0.5.0 at <c>eae8dbd</c>, <c>main</c> at <c>ed3b005f</c>,
/// <c>CHANGELOG.md</c> "0.5.0 / Battle", <c>src/screens/battle.cpp</c>). No code is copied.</para>
/// </remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleBanners)]
public sealed partial class BattleBanners : IBattleBanners
{
    /// <summary>The banner kind that names a situation message by its position.</summary>
    public const int SituationKind = 2;

    /// <summary>The file the situation messages are in, by its path from the <c>message</c> folder on, the key
    /// <see cref="MessageFilePositions"/> uses.</summary>
    public const string SituationFile = "message/system/jyokyo_help_Message.msg";

    /// <summary>The situation file as game build 548ddc95… (Steam build 18330018) compiles it: 259 messages in the
    /// mod's message log of 2026-11-21 (docs/findings/battle-situation-banner-text-static.md). Another count is another
    /// build's file, whose positions say nothing.</summary>
    public static MessageFileShape Steam18330018 { get; } = new(SituationFile, 259);

    /// <summary>How long the same banner stays unsaid after it was last shown.</summary>
    public const long RepeatMilliseconds = 1000;

    // The shared cleaner would say "value" for <V n> (#739), so each is named or dropped before cleaning. Only <V 0> is
    // known to be the subject's name (docs/findings/battle-banner-name-variable-static.md).
    [GeneratedRegex(@"<V(?: [^>]*)?>")]
    private static partial Regex NameTag();

    [GeneratedRegex(@"<V 0>")]
    private static partial Regex SubjectTag();

    /// <summary>The banner kind that names a move: its id is the skill's <c>Skill.TBL</c> id, 0 for a basic attack
    /// (docs/findings/battle-affinity-discovery-from-move-banner.md).</summary>
    public const int MoveKind = 0;

    /// <summary>Told each move banner's skill id (#164); none when null.</summary>
    public Action<int>? Moved { get; init; }

    /// <summary>Told each item banner's item ID (#1272); none when null.</summary>
    public Action<int>? Item { get; init; }

    /// <summary>Told as each move or item banner shows, an action starting (#1385); the same banner again within
    /// <see cref="RepeatMilliseconds"/> is the same action. None when null. Each ally action shows a move banner, and
    /// enemy actions can (docs/findings/battle-turn-side-start-and-end-layouts-logged.md); one enemy skill's banner came
    /// before its hits (docs/findings/battle-condition-bits-on-hits-logged.md). That every action, ally or enemy, shows
    /// one before its hits is <c>[NEEDS VERIFICATION]</c>. Banners and hits are taken to arrive in order.</summary>
    /// <remarks>Told true for a basic attack's move banner (<see cref="BasicAttackSkill"/>, #2146), which names no move.
    /// </remarks>
    public Action<bool>? ActionStarted { get; init; }

    /// <summary>The skill id of a basic attack's move banner: on 2026-12-17 (main 416221a8, game build 548ddc95…) each
    /// party basic attack in the mine boss fight showed a kind 0 banner of id 0, through the banner request
    /// (<c>BattleMessageRequestShow</c>, 922020 and 930488 ms), about 30 ms after its command ran and 0.9 s before its
    /// hit; the skill record getter keeps a fixed record for id 0
    /// (docs/findings/battle-affinity-discovery-from-move-banner.md). Whether every basic attack shows it is
    /// <c>[NEEDS VERIFICATION]</c>: the guest's in #2131's fight showed none. The log lines are excerpted on
    /// #2146.</summary>
    public const int BasicAttackSkill = 0;

    /// <summary>Told each situation banner's subject serial (#164); none when null.</summary>
    public Action<int>? Subject { get; init; }

    /// <summary>The label of "&lt;V 0&gt; cannot move due to Stun!", shown when a stunned unit's turn is skipped, in the
    /// message log of the 2026-11-21 session (<c>@jyokyo_helpText_KIZETSU</c>, build 548ddc95…). The game's line is too
    /// long for the animation (#772, by ear 2026-12-01c).</summary>
    public const string StunSkipLabel = "jyokyo_helpText_KIZETSU";

    /// <summary>What a stun-skip banner says for the enemy whose name serial is given, in place of the game's line
    /// ("Second enemy is stunned"); null when the serial isn't an enemy's, which keeps the game's line. None when not
    /// set.</summary>
    public Func<int, string?> StunLine { get; init; } = _ => null;

    /// <summary>A name serial's text, or null when it isn't a name the mod knows. None, when not set.</summary>
    public Func<int, string?> SerialName { get; init; } = _ => null;

    /// <summary>Offered each situation banner's label and line before it is said (#164, <see cref="WearOffLines.Banner"/>):
    /// true takes it, and the banner says nothing. None take it, when not set.</summary>
    public Func<string, string, bool> WearOff { get; init; } = (_, _) => false;

    /// <summary>Offered each situation banner's label and line as <see cref="WearOff"/> is (#1971,
    /// <see cref="StatChangeLines.Banner"/>): true takes it, to be said with who it landed on. None take it, when not set.
    /// </summary>
    public Func<string, string, bool> StatChange { get; init; } = (_, _) => false;

    /// <summary>The label of the stance banners a row move shows, "...TAIRETSU_FRONT" and "...TAIRETSU_BACK" (#2145,
    /// docs/findings/battle-formation-press-and-stance-banner-logged.md, build 548ddc95…).</summary>
    public const string StanceLabelPrefix = "jyokyo_helpText_TAIRETSU_";

    /// <summary>Whether a row line was just said (<see cref="FormationWatch.RowSaidRecently"/>): a stance banner then says
    /// nothing, as it names no one and the row line said who moved where (#2145). Set while wiring, as the watch comes
    /// later; never, when not set.</summary>
    public Func<bool> RowSaid { get; set; } = () => false;

    /// <summary>Whether the subject's name is said (#739, testing). Off, when not set.</summary>
    public Func<bool> NamesOn { get; init; } = () => false;

    private readonly MessageFilePositions messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<long> clock;
    private readonly Func<bool> enabled;
    private readonly Lock gate = new();
    private (int Kind, int Id, string? Name)? last;
    private long lastAt;
    private (int Kind, int Id)? lastAction;
    private long lastActionAt;
    private long situations;

    /// <summary>Banners said through <paramref name="announcer"/> while <paramref name="enabled"/> (always, when not
    /// given) is true.</summary>
    public BattleBanners(
        MessageFilePositions messages, IAnnouncer announcer, TextCleaner cleaner, Func<long> clock, Func<bool>? enabled = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(clock);
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.clock = clock;
        this.enabled = enabled ?? (() => true);
    }

    // Whether a move or item banner starts an action: not the same one shown again within RepeatMilliseconds, as an
    // item use shows its banner twice (ItemBanners, the 2026-11-22 log).
    private bool NewAction(int kind, int id)
    {
        var now = clock();
        lock (gate)
        {
            var repeat = lastAction == (kind, id) && now - lastActionAt < RepeatMilliseconds;
            lastAction = (kind, id);
            lastActionAt = now;
            return !repeat;
        }
    }

    /// <summary>The banner component showed a banner of <paramref name="kind"/> and <paramref name="id"/>, with
    /// <paramref name="subject"/> in message variable slot 0 when the hook read one. Returns what was said, or null.
    /// </summary>
    public string? Shown(int kind, int id, BannerName? subject = null)
    {
        // Heard whether or not banners speak: the move banner's skill id and the subject's serial (#164).
        if (kind is MoveKind or ItemBanners.ItemKind && NewAction(kind, id))
        {
            ActionStarted?.Invoke(kind == MoveKind && id == BasicAttackSkill);
        }
        if (kind == MoveKind)
        {
            Moved?.Invoke(id);
        }
        else if (kind == ItemBanners.ItemKind)
        {
            Item?.Invoke(id);
        }
        else if (kind == SituationKind && subject?.Serial is { } named)
        {
            Subject?.Invoke(named);
        }
        if (kind != SituationKind || !enabled())
        {
            return null;
        }
        var name = subject is { } read && NamesOn()
            ? read.Text ?? (read.Serial is { } serial ? SerialName(serial) : null)
            : null;
        var now = clock();
        lock (gate)
        {
            var repeat = last == (kind, id, name) && now - lastAt < RepeatMilliseconds;
            last = (kind, id, name);
            lastAt = now;
            if (repeat)
            {
                return null;
            }
        }
        if (messages.Find(SituationFile, id) is not { } message)
        {
            return null;
        }
        if (message.Label == StunSkipLabel && subject?.Serial is { } stunned && StunLine(stunned) is { } line)
        {
            announcer.Announce(Situation(line));
            SituationSaid?.Invoke();
            return line;
        }
        var text = name is null
            ? message.Text
            : SubjectTag().Replace(message.Text, name.Replace("$", "$$", StringComparison.Ordinal));
        if (cleaner.Clean(NameTag().Replace(text, "")).Trim() is not { Length: > 0 } said)
        {
            return null;
        }
        if (WearOff(message.Label, said)
            || (message.Label.StartsWith(StanceLabelPrefix, StringComparison.Ordinal) && RowSaid()))
        {
            return null;
        }
        if (StatChange(message.Label, said))
        {
            // Its line comes in the banner's place, so the action has said what it did.
            SituationSaid?.Invoke();
            return null;
        }
        announcer.Announce(Situation(said));
        SituationSaid?.Invoke();
        return said;
    }

    /// <summary>Told after each situation line is said, such as "…is powering up!" after a Charge (#1449,
    /// <see cref="ActionLines.BannerSaid"/>). None when null.</summary>
    public Action? SituationSaid { get; init; }

    // A battle event (#1459's reviewer): with no kind the speech policy passed it on ahead of the action lines waiting.
    // A set of its own, so no later line takes its place while it waits.
    private Announcement Situation(string text) => new(text, Interrupt: false)
    {
        Kind = SpeechKind.BattleEvent,
        Set = new SpeechSet(
            string.Create(CultureInfo.InvariantCulture, $"situation {Interlocked.Increment(ref situations)}")),
    };
}
