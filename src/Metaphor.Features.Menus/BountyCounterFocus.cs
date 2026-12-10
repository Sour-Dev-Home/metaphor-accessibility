using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the barracks' bounty counter: "Bounty counter" on opening, then each row's position, and while
/// <see cref="CampMenusFeature.BountyCounter"/> is on, its quest name and money reward before it ("Wolf Hunt, reward
/// 10000 money, 1 of 2"). Off, or a row whose name the game didn't fetch, says the position alone. Safe to call from
/// several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) each row of <c>BountyCounterChoice</c> is a quest widget handed the
/// bounty's quest number (<c>0xe5ecd0</c>), and its quest's name is <c>QuestName_&lt;number&gt;</c> in
/// <see cref="MessageSerials.QuestNames"/>; the reward is that quest's in <see cref="QuestRewardTable"/>
/// (docs/findings/bounty-counter-rows-and-tables-static.md). That the rows fetch their names by serial, as the quest list
/// does (<see cref="FetchedRows"/>), is <c>[NEEDS VERIFICATION]</c>: no session has opened the counter yet. Not said,
/// also <c>[NEEDS VERIFICATION]</c>: a bounty's state (new, accepted, cleared) and its detail text, which no static read
/// has tied to data.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.BountyCounter)]
public sealed class BountyCounterFocus : IScreenObserver, ISerialResolveObserver, ICursorObserver
{
    private const string NamePrefix = "QuestName_";

    /// <summary>The bounty counter, by its owner's class on build 548ddc95 (docs/contributors/reference/screen-census.md).
    /// </summary>
    public static Screen Screen { get; } = new("Bounty counter", CursorScreens.BountyCounterClass);

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<bool> on;
    private readonly FetchedRows rows = new(Screen.ScreenClass);

    /// <param name="serials">The game's messages by serial.</param>
    /// <param name="announcer">Where the lines are said: the menus' speech.</param>
    /// <param name="cleaner">Cleans a message's text for speech.</param>
    /// <param name="on">Whether names and rewards are said, read at each line.</param>
    public BountyCounterFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(on);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.on = on;
    }

    /// <summary>The quest reward table, or null while it loads; no reward is said without it.</summary>
    public Func<QuestRewardTable?> Rewards { get; init; } = () => null;

    /// <summary>Speaks the focused row on entering the counter or moving its focus.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        string? name = null;
        string? reward = null;
        if (on() && rows.SerialAt(change.Index) is { } serial)
        {
            name = serials.TextOf(serial, cleaner);
            reward = QuestOf(serial) is { } quest && Rewards()?.Reward(quest) is { } money
                ? string.Create(CultureInfo.InvariantCulture, $"reward {money} money")
                : null;
        }
        var row = change.Positioned(name, reward);
        announcer.Announce(new Announcement(
            change.Change == ScreenChange.Entered ? ListFocus.Headed(Screen.Name, row) : row, Interrupt: true)
        {
            Kind = SpeechKind.Navigation,
        });
    }

    /// <summary>Takes the quest names the rows fetch, with any flags.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (serials.InFile(resolve.Serial, MessageSerials.QuestNames) && QuestOf(resolve.Serial) is not null)
        {
            rows.Fetched(resolve.Serial);
        }
    }

    /// <summary>Takes the counter's view from each settled cursor input, before the menu screens tell it.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        rows.Cursor(input);
    }

    // The quest number a name's label carries ("QuestName_012" is quest 12), or null for another label, such as
    // QuestName_None.
    private int? QuestOf(int serial) =>
        serials.FindBySerial(serial)?.Label is { } label && label.StartsWith(NamePrefix, StringComparison.Ordinal)
        && int.TryParse(label.AsSpan(NamePrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var quest)
            ? quest
            : null;
}
