using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the level-up point screen (#624): on entering, the game's heading ("Stats increased." while it
/// only shows the stats, as it opens for each member, "Distribute Remaining Points" once there are points to put in,
/// #2101), the member and the points to spend, then each row's stat, value and position, each cutting off the last; a point put
/// in or taken out says the stat's new value and the points left; the details key reads the stat's description. Off
/// (<paramref name="on"/>), "Level up" and positions only. The member, values and points are the choice's fields
/// (<see cref="LevelUpPoints"/>), from static reading only, <c>[NEEDS VERIFICATION]</c> live
/// (docs/findings/level-up-point-distribution-choice-static.md); dev mode logs them for the next session. Safe to
/// call from several threads.</summary>
/// <remarks>On build 548ddc95 the screen is <c>ResultDistributionPointChoice</c>, five rows; as it opens the game
/// fetches <c>System_LVUP_GUIDE</c> (serial 1747) and <c>System_LVUP_GUIDE_02</c> (1882), of which it draws the second
/// while the mode byte is clear and the first once it is set (docs/findings/level-up-point-distribution-choice-static.md,
/// "The headings and keys"), the five stats' short names <c>System_General_05</c> to <c>_09</c> and
/// their descriptions <c>System_LVUP_POW</c> to <c>_LUK</c> (serials 1752 to 1756), in the stats' order (#624's by-ear
/// session of 2026-11-22). That the rows are in that order is the finding's lead, <c>[NEEDS VERIFICATION]</c> by ear. The
/// short names are abbreviations a screen reader says badly, so the rows use the stats' full names.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.LevelUpPoints)]
public sealed class LevelUpFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
    : IScreenObserver, IScreenDetails
{
    private const int HeadingSerial = 1747;
    private const int StatsShownSerial = 1882;
    internal const int FirstDescriptionSerial = 1752;

    // The stats in the order of System_General_05 to _09: St, Ma, En, Ag, Lk.
    internal static readonly string[] Stats = ["Strength", "Magic", "Endurance", "Agility", "Luck"];

    private readonly Lock gate = new();
    private LevelUpPoints? said;

    /// <summary>The point screen, by its owner's class on build 548ddc95. It follows a battle's results, where the menus
    /// may read closed, so it is told then too <c>[NEEDS VERIFICATION]</c>.</summary>
    public static Screen Screen { get; } = new("Level up", LevelUpPoints.ScreenClass, OutsideMenus: true);

    /// <summary>The protagonist's typed name, or null when unknown. None, when not set.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>The name another character goes by, by character ID, or null. None, when not set.</summary>
    public Func<int, string?>? MemberName { get; init; }

    /// <summary>Speaks the row on entering the screen or moving its focus, and the stat on a point put in or taken out.
    /// </summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var named = on();
        // This choice writes its shown values on each refresh, so a read without them isn't its fields.
        var points = named && change.LevelUp is { ValuesShown: true } read ? read : null;
        LevelUpPoints? before;
        lock (gate)
        {
            before = said;
            said = change.Change == ScreenChange.Entered ? points : points ?? said;
        }
        if (change.Change == ScreenChange.ValueChanged)
        {
            SayValueChanged(change, points, before);
            return;
        }
        var stat = named && change.Index < Stats.Length ? Stats[change.Index] : null;
        var row = change.Positioned(stat, ValueOf(points, change.Index));
        var heading = change.Change != ScreenChange.Entered ? null
            : (named ? Heading(points) : null) ?? Screen.Name;
        var line = heading is null ? row : SpeechJoin.Parts([heading, Opening(points), row]);
        announcer.Announce(new Announcement(line, Interrupt: true));
    }

    /// <summary>The focused stat's description, or null on another screen.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        return focus.Screen == Screen && on() && focus.Index >= 0 && focus.Index < Stats.Length
            ? serials.TextOf(FirstDescriptionSerial + focus.Index, cleaner)
            : null;
    }

    // A point put in or taken out: the stat whose value moved, else the focused one, its new value and the points left.
    // Fields first read after the screen was entered say the member and points, after what entering said.
    private void SayValueChanged(ScreenEvent change, LevelUpPoints? points, LevelUpPoints? before)
    {
        if (points is null)
        {
            return;
        }
        // The stats shown, then points to put in: the game draws its other heading.
        var heading = before is not null && before.Distributing != points.Distributing
            ? Heading(points) : null;
        // Another member or mode on the same choice is told as the fields' first read: who, and the points.
        if (before is not null && (before.Member != points.Member || before.Distributing != points.Distributing))
        {
            before = null;
        }
        var stat = (before is null ? null : points.ChangedStat(before)) ?? change.Index;
        if (stat >= Stats.Length)
        {
            return;
        }
        var line = $"{Stats[stat]}, {ValueOf(points, stat)}";
        announcer.Announce(before is null
            ? new Announcement(SpeechJoin.Parts([heading, Opening(points), line]), Interrupt: false)
            : new Announcement(Join(line, Left(points.PointsLeft, "left")) ?? line, Interrupt: true));
    }

    // The game's heading for what the screen is doing; the points' when its fields weren't read.
    private string? Heading(LevelUpPoints? points) =>
        serials.TextOf(points is { Distributing: false } ? StatsShownSerial : HeadingSerial, cleaner);

    // "Hero, 2 points to spend", or as much of it as is known.
    private string? Opening(LevelUpPoints? points) =>
        points is null ? null : Join(NameOf(points.Member), Left(points.PointsLeft, "to spend"));

    private string? NameOf(int member) =>
        member == EquipSwapMembers.Protagonist ? ProtagonistName?.Invoke() : MemberName?.Invoke(member);

    private static string? ValueOf(LevelUpPoints? points, int stat) => points?.Value(stat)?.ToString(
        System.Globalization.CultureInfo.InvariantCulture);

    internal static string? Left(int? points, string what) => points switch
    {
        null => null,
        1 => $"1 point {what}",
        { } many => $"{many} points {what}",
    };

    internal static string? Join(params string?[] parts) =>
        parts.OfType<string>().ToList() is { Count: > 0 } known ? string.Join(", ", known) : null;
}
