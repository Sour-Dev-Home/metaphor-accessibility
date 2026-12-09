using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says a new quest's start screen as it opens (#1766): its kind, name, description and deadline, in that order,
/// once. The screen raises no cursor or screen event, so it is known by the batch of fetches it opens with: a quest
/// description with <see cref="DescriptionFlags"/>, which no other screen uses, then the kind, a
/// <c>System_Message.msg</c> label with <see cref="KindFlags"/>, within <see cref="BatchMilliseconds"/>. The name
/// (<see cref="NameFlags"/>) and the deadline-unknown label fetched in the same batch go with it. Said through the menus'
/// speech, so the repeat binding says it again (<see cref="FocusedRowMemory"/>). Not said,
/// <c>[NEEDS VERIFICATION]</c>: the rank (shown as diamonds, fetched as no message) and a known deadline's days (no
/// session has shown one). Safe to call from several threads.</summary>
/// <remarks>Game build 548ddc95… (Steam build 18330018), docs/findings/quest-start-screen-fetches-logged.md.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.QuestStart)]
public sealed class QuestStartScreen : ISerialResolveObserver
{
    /// <summary>The flags the screen fetches the quest's name with (an opened quest's too).</summary>
    public const int NameFlags = 10;

    /// <summary>The flags the screen fetches the quest's description with; an opened quest uses 7.</summary>
    public const int DescriptionFlags = 8;

    /// <summary>The flags the screen fetches the quest's kind with, after its description.</summary>
    public const int KindFlags = 8;

    /// <summary><c>System_QUEST_18</c>'s position in <c>System_Message.msg</c> (serial 1613 on build 548ddc95): the
    /// deadline when the quest shows none.</summary>
    public const int DeadlineUnknownPosition = 471;

    /// <summary>The flags the screen fetches the deadline-unknown label with.</summary>
    public const int DeadlineFlags = 9;

    /// <summary>How far apart the batch's fetches can be: the logged one spanned 86 ms, its last four 1 ms.</summary>
    public const long BatchMilliseconds = 150;

    private const string SystemMessages = "message/system/System_Message.msg";

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<long> millisecondsNow;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private (int Serial, long At)? name;
    private (int Serial, long At)? deadline;
    private (int Serial, long At)? description;

    /// <param name="serials">The game's messages by serial.</param>
    /// <param name="announcer">Where the screen is said: the menus' speech.</param>
    /// <param name="cleaner">Cleans a message's text for speech.</param>
    /// <param name="millisecondsNow">The clock the batch is timed by.</param>
    /// <param name="on">Whether it is on (<see cref="CampMenusFeature.QuestStart"/>).</param>
    public QuestStartScreen(
        MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<long> millisecondsNow, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        ArgumentNullException.ThrowIfNull(on);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.millisecondsNow = millisecondsNow;
        this.on = on;
    }

    /// <summary>Only while on, so it never by itself keeps the serial hook reading.</summary>
    public bool Listening => on();

    /// <summary>Takes the batch's name, deadline and description, and says the screen at its kind.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (!on())
        {
            return;
        }
        int? named;
        int? due;
        int described;
        lock (gate)
        {
            var now = millisecondsNow();
            if (resolve.Flags == NameFlags && serials.InFile(resolve.Serial, MessageSerials.QuestNames))
            {
                name = (resolve.Serial, now);
                return;
            }
            if (resolve.Flags == DeadlineFlags
                && resolve.Serial == serials.SerialAt(SystemMessages, DeadlineUnknownPosition))
            {
                deadline = (resolve.Serial, now);
                return;
            }
            if (resolve.Flags == DescriptionFlags && serials.InFile(resolve.Serial, MessageSerials.QuestTexts))
            {
                description = (resolve.Serial, now);
                return;
            }
            if (resolve.Flags != KindFlags || !serials.InFile(resolve.Serial, SystemMessages)
                || description is not { } text || now - text.At > BatchMilliseconds)
            {
                return;
            }
            described = text.Serial;
            named = Recent(name, now);
            due = Recent(deadline, now);
            (name, deadline, description) = (null, null, null);
        }
        string?[] parts = [Text(resolve.Serial), Text(named), Text(described), Text(due)];
        if (parts.OfType<string>().ToList() is { Count: > 0 } said)
        {
            announcer.Announce(new Announcement(string.Join(" ", said.Select(Sentence)), Interrupt: true));
        }
    }

    private static int? Recent((int Serial, long At)? fetched, long now) =>
        fetched is { } known && now - known.At <= BatchMilliseconds ? known.Serial : null;

    private string? Text(int? serial) => serial is { } known ? serials.TextOf(known, cleaner) : null;

    // Each part ends a sentence before the next.
    private static string Sentence(string text) => text[^1] is '.' or '?' or '!' ? text : text + ".";
}
