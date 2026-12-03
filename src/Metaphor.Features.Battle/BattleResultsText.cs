using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>Says the results screen's text after a won battle (#921): each message in <see cref="Labels"/> the game
/// fetches by serial between the battle's start wipe and <see cref="WaitMilliseconds"/> after "Victory", once each
/// per battle, queued. Those fetched before "Victory" are held and said, in the order fetched, as it plays; later ones
/// as they come. An escape or a defeat drops them. Safe to call from several threads.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): in the 2026-11-24 session the labels resolved about a second
/// before "Victory" and were never said (docs/findings/battle-results-text-labels-logged.md). Whether the screen
/// draws them or only preloads them is <c>[NEEDS VERIFICATION]</c> by ear. The level-up text
/// (<c>System_LVUP_GUIDE</c>) is <c>LevelUpFocus</c>'s, in Menus.</remarks>
[FeatureSetting<BattleFeature>(BattleFeature.BattleResultsText)]
public sealed class BattleResultsText : ILayoutAnimationObserver, ISerialResolveObserver
{
    /// <summary>The <c>System_Message.msg</c> labels said from the results screen's fetches: none. In the 2026-11-24
    /// log the screen fetched <c>System_QUEST_GET</c> ("You have reportable quests"), but by ear on 2026-12-03 the
    /// screen didn't show it (#1410), and nothing tells shown text from loaded text <c>[NEEDS VERIFICATION]</c>, so it
    /// is dropped by its label. The same fetches' <c>Shop_Other_13</c> and <c>Shop_Other_15</c> ("Purification Result", "Required Materials") are
    /// left out: by ear on 2026-11-30 they were said though the screen doesn't show them, and the maintainer's decision
    /// on #1092 is to say neither until the screen they belong to is known <c>[NEEDS VERIFICATION]</c>.</summary>
    public static IReadOnlyList<string> Labels { get; } = [];

    /// <summary>How long after "Victory" the fetches are heard: the purse watch's span.</summary>
    public const long WaitMilliseconds = BattleRewards.WaitMilliseconds;

    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly IAnnouncer announcer;
    private readonly Func<long> millisecondsNow;
    private readonly Lock gate = new();
    private readonly HashSet<string> heard = [];
    private readonly List<string> held = [];
    private bool inBattle;
    private long? wonAt;

    /// <summary>Text from <paramref name="serials"/> cleaned by <paramref name="cleaner"/>, said through
    /// <paramref name="announcer"/>, timed by <paramref name="millisecondsNow"/>.</summary>
    public BattleResultsText(MessageSerials serials, TextCleaner cleaner, IAnnouncer announcer, Func<long> millisecondsNow)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        this.serials = serials;
        this.cleaner = cleaner;
        this.announcer = announcer;
        this.millisecondsNow = millisecondsNow;
    }

    /// <summary>Whether it is on (<see cref="BattleFeature.BattleResultsText"/>); on when unset. Off, the serial hook
    /// skips its reads for it.</summary>
    public Func<bool> On { get; init; } = () => true;

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Layouts { get; } = [BattleStartLine.Layout, BattleEndLine.Layout];

    /// <inheritdoc/>
    public bool Listening
    {
        get
        {
            if (!On())
            {
                return false;
            }
            lock (gate)
            {
                return Watching(millisecondsNow());
            }
        }
    }

    /// <summary>A start wipe opens the watch; "Victory" says what was held; an escape or a defeat closes it.</summary>
    public void Played(LayoutAnimation played)
    {
        ArgumentNullException.ThrowIfNull(played);
        string[] said = [];
        lock (gate)
        {
            if (played.Layout == BattleStartLine.Layout)
            {
                heard.Clear();
                held.Clear();
                inBattle = true;
                wonAt = null;
                return;
            }
            if (played.Layout != BattleEndLine.Layout || !inBattle || wonAt is not null)
            {
                return;
            }
            if (played.Animation == BattleEndLine.VictoryAnimation)
            {
                wonAt = millisecondsNow();
                said = [.. held];
                held.Clear();
            }
            else if (played.Animation is BattleEndLine.EscapedAnimation or BattleEndLine.DefeatedAnimation)
            {
                inBattle = false;
                held.Clear();
            }
        }
        foreach (var text in said)
        {
            announcer.Announce(new Announcement(text, Interrupt: false));
        }
    }

    /// <summary>A results label fetched in the watch is held, or said once "Victory" has played.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (!On() || serials.FindBySerial(resolve.Serial) is not { } message || !Labels.Contains(message.Label))
        {
            return;
        }
        if (serials.TextOf(resolve.Serial, cleaner) is not { } text)
        {
            return;
        }
        lock (gate)
        {
            if (!Watching(millisecondsNow()) || !heard.Add(message.Label))
            {
                return;
            }
            if (wonAt is null)
            {
                held.Add(text);
                return;
            }
        }
        announcer.Announce(new Announcement(text, Interrupt: false));
    }

    private bool Watching(long now)
    {
        if (wonAt is { } won && now - won > WaitMilliseconds)
        {
            inBattle = false;
            wonAt = null;
        }
        return inBattle;
    }
}
