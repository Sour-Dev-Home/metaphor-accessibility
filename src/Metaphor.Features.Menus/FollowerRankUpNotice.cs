using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says a follower's rank-up splash as it opens (#199): "New bond" at rank 1, else "Rank up", the follower and
/// rank, then each new ability's name and description. The splash raises no cursor, screen or layout event, so it is
/// known by the batch of fetches it opens with: the abilities' names from <see cref="MessageSerials.AbilityNames"/> with
/// <see cref="AbilityNameFlags"/>, each followed by its description from
/// <see cref="MessageSerials.AbilityDescriptions"/> with <see cref="AbilityTextFlags"/>. The follower and rank are the
/// ability label's (<c>Abilityname_&lt;follower&gt;_&lt;rank&gt;_&lt;n&gt;</c>); the name is the follower's name fetched
/// with <see cref="NameFlags"/> just before, when its label is that follower's (<see cref="FollowerRanks"/>). Each fetch
/// says the whole splash so far, interrupting the last, so the batch, fetched in one millisecond, is heard once, whole,
/// and the repeat binding says it again through the menus' speech (<see cref="FocusedRowMemory"/>). Safe to call from
/// several threads.</summary>
/// <remarks>Game build 548ddc95… (Steam build 18330018), docs/findings/follower-rank-up-splash-fetches-logged.md. A
/// rank-up that brings no ability fetches nothing from these files and is not said, and the header the game shows above
/// rank 1 is not fetched as text: both <c>[NEEDS VERIFICATION]</c>.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.FollowerRankUp)]
public sealed class FollowerRankUpNotice : ISerialResolveObserver
{
    /// <summary>The flags the splash fetches the follower's name with.</summary>
    public const int NameFlags = 8;

    /// <summary>The flags the splash fetches an ability's name with.</summary>
    public const int AbilityNameFlags = 9;

    /// <summary>The flags the splash fetches an ability's description with.</summary>
    public const int AbilityTextFlags = 7;

    /// <summary>How far apart the batch's fetches can be: the logged one was fetched in one millisecond.</summary>
    public const long BatchMilliseconds = 150;

    /// <summary>How long the splash waits after its latest fetch before it is said (#2019): the game's own log showed
    /// the name's line and the whole line 1 to 5 ms apart, so the first started and the second cut it. Short enough
    /// that the player hears no wait.</summary>
    public const int SettleMilliseconds = 30;

    private readonly MessageSerials serials;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<long> millisecondsNow;
    private readonly TimeProvider time;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private (int Serial, int Follower, long At)? name;
    private Splash? splash;
    private ITimer? settle;
    private long settleSerial;
    private string? pendingLine;

    /// <param name="serials">The game's messages by serial.</param>
    /// <param name="announcer">Where the splash is said: the menus' speech.</param>
    /// <param name="cleaner">Cleans a message's text for speech.</param>
    /// <param name="millisecondsNow">The clock the batch is timed by.</param>
    /// <param name="time">Where the settle timer runs (<see cref="SettleMilliseconds"/>).</param>
    /// <param name="on">Whether it is on (<see cref="CampMenusFeature.FollowerRankUp"/>).</param>
    public FollowerRankUpNotice(
        MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<long> millisecondsNow, TimeProvider time,
        Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(on);
        this.serials = serials;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.millisecondsNow = millisecondsNow;
        this.time = time;
        this.on = on;
    }

    /// <summary>Only while on, so it never by itself keeps the serial hook reading.</summary>
    public bool Listening => on();

    /// <summary>Takes the follower's name, and says the splash at each ability and description.</summary>
    public void Observe(SerialResolved resolve)
    {
        if (!on())
        {
            return;
        }
        lock (gate)
        {
            var now = millisecondsNow();
            if (resolve.Flags == NameFlags && serials.InFile(resolve.Serial, MessageSerials.CharacterNames))
            {
                if (FollowerRanks.FollowerOf(serials.FindBySerial(resolve.Serial)?.Label) is { } follower)
                {
                    name = (resolve.Serial, follower, now);
                }
                return;
            }
            if (resolve.Flags == AbilityNameFlags && Ability(resolve.Serial, MessageSerials.AbilityNames, AbilityName)
                is { } ability)
            {
                if (splash is not { } open || now - open.At > BatchMilliseconds
                    || (open.Follower, open.Rank) != (ability.Follower, ability.Rank))
                {
                    var named = name is { } known && known.Follower == ability.Follower && now - known.At <= BatchMilliseconds
                        ? known.Serial
                        : (int?)null;
                    splash = open = new Splash(ability.Follower, ability.Rank, named);
                }
                open.Abilities.Add((ability.Number, resolve.Serial, null));
                open.At = now;
                Settle(open.Line(this));
            }
            else if (resolve.Flags == AbilityTextFlags
                && Ability(resolve.Serial, MessageSerials.AbilityDescriptions, AbilityText) is { } text
                && splash is { } current && now - current.At <= BatchMilliseconds
                && (current.Follower, current.Rank) == (text.Follower, text.Rank)
                && current.Abilities.FindIndex(listed => listed.Number == text.Number && listed.Text is null) is var at
                && at >= 0)
            {
                current.Abilities[at] = current.Abilities[at] with { Text = resolve.Serial };
                current.At = now;
                Settle(current.Line(this));
            }
            else
            {
                return;
            }
        }
    }

    // Under the gate: the splash so far is said SettleMilliseconds after the latest fetch, so a batch is heard once,
    // whole, and a later fetch within that time replaces the line not yet said.
    private void Settle(string line)
    {
        pendingLine = line;
        settle?.Dispose();
        var armed = ++settleSerial;
        settle = time.CreateTimer(
            _ => Settled(armed), null, TimeSpan.FromMilliseconds(SettleMilliseconds), Timeout.InfiniteTimeSpan);
    }

    private void Settled(long armed)
    {
        string? line;
        lock (gate)
        {
            if (armed != settleSerial)
            {
                return;
            }
            line = pendingLine;
            pendingLine = null;
        }
        if (line is not null && on())
        {
            announcer.Announce(new Announcement(line, Interrupt: true));
        }
    }

    // The follower, rank and number of the ability message at this serial in this file, from its label.
    private (int Follower, int Rank, int Number)? Ability(int serial, string file, string prefix)
    {
        if (!serials.InFile(serial, file) || serials.FindBySerial(serial)?.Label is not { } known
            || !known.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var parts = known[prefix.Length..].Split('_');
        return parts.Length == 3 && Number(parts[0]) is { } follower && Number(parts[1]) is { } rank
            && Number(parts[2]) is { } number
            ? (follower, rank, number)
            : null;
    }

    private static int? Number(string text) =>
        text.Length is > 0 and <= 3 && text.All(char.IsAsciiDigit)
            ? int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture)
            : null;

    // The ability names start with a follower icon beside the name, which says nothing the name doesn't.
    private string? Text(int? serial) =>
        serial is { } known && serials.FindBySerial(known)?.Text is { } raw
            && cleaner.Clean(raw.Replace(FollowerIcon, "", StringComparison.Ordinal)) is { Length: > 0 } text
            ? text
            : null;

    // Each part ends a sentence before the next.
    private static string Sentence(string text) => text[^1] is '.' or '?' or '!' ? text : text + ".";

    private const string AbilityName = "Abilityname_";

    private const string AbilityText = "Abilitytext_";

    // The icon as every ability name in the file writes it: bare, with no arguments.
    private const string FollowerIcon = "<FOLLOWER_ICON>";

    private sealed class Splash(int follower, int rank, int? name)
    {
        public int Follower { get; } = follower;

        public int Rank { get; } = rank;

        public long At { get; set; }

        public List<(int Number, int Name, int? Text)> Abilities { get; } = [];

        public string Line(FollowerRankUpNotice notice)
        {
            var header = Rank == 1 ? "New bond" : "Rank up";
            var who = notice.Text(name) is { } named ? $"{named}, rank {Rank}" : $"Rank {Rank}";
            // An initializer, not a collection expression, which compiles to CollectionsMarshal (the raw-memory rule).
            var parts = new List<string> { header, who, "New ability" };
            foreach (var (_, abilityName, text) in Abilities)
            {
                parts.AddRange(new[] { notice.Text(abilityName), notice.Text(text) }.OfType<string>());
            }
            return string.Join(" ", parts.Select(Sentence));
        }
    }
}
