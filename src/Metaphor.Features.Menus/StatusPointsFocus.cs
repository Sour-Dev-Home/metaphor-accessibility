using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Status menu's point screen (#1917's census): on entering, "Distribute points", the member and the
/// points to spend, then each row's stat, its value now and, with points put in, the value after them ("Strength, 20 to
/// 22"), and its position; a point put in or taken out says the stat's values and the points left; the details key reads
/// the stat's description. Off (<paramref name="on"/>), the screen's name and positions only. Safe to call from several
/// threads.</summary>
/// <remarks>On build 548ddc95 the screen is <c>StatusDistributionPointChoice</c>, on the same base as the level-up
/// screen (<see cref="LevelUpFocus"/>) with the same fields, but its set-up (<c>0xdbf660</c>) writes only the points put
/// in and the points left, never the shown values, so the value now is the member's base stat from the party
/// (<see cref="BaseStats"/>), the number the level-up screen also starts from
/// (docs/findings/status-point-distribution-choice-static.md). All from static reading, <c>[NEEDS VERIFICATION]</c>
/// live: that the rows are St to Lk in order, that the screen shows the base rather than the stat with equipment, the
/// heading's own text, and that the level-up screen's stat descriptions fit here too.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.StatusPoints)]
public sealed class StatusPointsFocus(MessageSerials serials, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
    : IScreenObserver, IScreenDetails
{
    private readonly Lock gate = new();
    private LevelUpPoints? said;

    /// <summary>The point screen, by its owner's class on build 548ddc95.</summary>
    public static Screen Screen { get; } = new("Distribute points", LevelUpPoints.StatusScreenClass);

    /// <summary>The protagonist's typed name, or null when unknown. None, when not set.</summary>
    public Func<string?>? ProtagonistName { get; init; }

    /// <summary>The name another character goes by, by character ID, or null. None, when not set.</summary>
    public Func<int, string?>? MemberName { get; init; }

    /// <summary>A character's five base stats, St to Lk, by character ID, or null when unread. None, when not set.
    /// </summary>
    public Func<int, IReadOnlyList<int>?>? BaseStats { get; init; }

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
        var points = named ? change.LevelUp : null;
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
        var stat = named && change.Index < LevelUpFocus.Stats.Length ? LevelUpFocus.Stats[change.Index] : null;
        var row = change.Positioned(stat, ValueOf(points, change.Index));
        var opening = change.Change != ScreenChange.Entered ? null : LevelUpFocus.Join(Screen.Name, Opening(points));
        announcer.Announce(new Announcement(opening is null ? row : $"{opening}, {row}", Interrupt: true));
    }

    /// <summary>The focused stat's description, or null on another screen.</summary>
    public string? Details(ScreenEvent focus)
    {
        ArgumentNullException.ThrowIfNull(focus);
        return focus.Screen == Screen && on() && focus.Index >= 0 && focus.Index < LevelUpFocus.Stats.Length
            ? serials.TextOf(LevelUpFocus.FirstDescriptionSerial + focus.Index, cleaner)
            : null;
    }

    // A point put in or taken out: the stat whose points moved, else the focused one, its values and the points left.
    private void SayValueChanged(ScreenEvent change, LevelUpPoints? points, LevelUpPoints? before)
    {
        if (points is null)
        {
            return;
        }
        if (before is not null && before.Member != points.Member)
        {
            before = null;
        }
        var stat = (before is null ? null : points.ChangedStat(before)) ?? change.Index;
        if (stat >= LevelUpFocus.Stats.Length)
        {
            return;
        }
        var line = LevelUpFocus.Join(LevelUpFocus.Stats[stat], ValueOf(points, stat))!;
        announcer.Announce(before is null
            ? new Announcement(LevelUpFocus.Join(Opening(points), line)!, Interrupt: false)
            : new Announcement(LevelUpFocus.Join(line, LevelUpFocus.Left(points.PointsField, "left"))!,
                Interrupt: true));
    }

    // "Hero, 2 points to spend", or as much of it as is known.
    private string? Opening(LevelUpPoints? points) => points is null
        ? null
        : LevelUpFocus.Join(NameOf(points.Member), LevelUpFocus.Left(points.PointsField, "to spend"));

    private string? NameOf(int member) =>
        member == EquipSwapMembers.Protagonist ? ProtagonistName?.Invoke() : MemberName?.Invoke(member);

    // "20", or "20 to 22" with points put in; null when the member's stats aren't read.
    private string? ValueOf(LevelUpPoints? points, int stat)
    {
        if (points is null || stat is < 0 or >= LevelUpPoints.Stats
            || BaseStats?.Invoke(points.Member) is not { Count: LevelUpPoints.Stats } stats)
        {
            return null;
        }
        var now = stats[stat];
        var after = Math.Clamp(now + (points.Added(stat) ?? 0), 1, 99);
        return after == now
            ? now.ToString(CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{now} to {after}");
    }
}
