using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Says that the area map opened from the field is up (#2025): "Map", the area it shows and the button that
/// closes it, such as "Map. Sunlumeo Street. Press B to close.", then the row the cursor is on, and each row it moves to:
/// "Sunlumeo Street, 2 of 6" (#2525). The player can't move while it is up, so silence felt
/// like a hang. Said once per opening; closing says nothing. The line goes through the menus' remembered row, for the
/// repeat binding. A name that isn't known and a binding that can't be read are each left out. Safe to call from
/// several threads.</summary>
/// <remarks>On build 548ddc95… (Steam build 18330018) the map is known by the field's scene alone
/// (<see cref="IAreaMap"/>), never by its cursor, which names no screen. The area is the <c>MapName.msg</c> message the
/// game fetches with flags 6 for the map's heading, 39 to 65 ms after the scene begins; it isn't always the place the
/// player is in (docs/findings/area-map-is-field-scene-large-map.md). With no such fetch in
/// <see cref="NameWaitMilliseconds"/> the line goes without it. The rows are the shared cursor's while the map is up,
/// named by <see cref="AreaMapRows"/> (docs/findings/area-map-rows-follow-the-cursor.md); one whose name isn't known says
/// its place alone. That the game's Cancel closes the map on a keyboard, and
/// whether a dungeon's map uses the same scene, are <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.AreaMap)]
public sealed class AreaMapScreen : IInputControls, IMessageFileObserver, ISerialResolveObserver, ICursorObserver
{
    /// <summary>How long after the map opens its heading's name is waited for.</summary>
    public const int NameWaitMilliseconds = 500;

    /// <summary>The flags the game fetches the map's heading with; its rows' names are fetched with
    /// <see cref="RowFlags"/>.</summary>
    public const int HeadingFlags = 6;

    /// <summary>The flags the game fetches the map's row names with.</summary>
    public const int RowFlags = 14;

    /// <summary>The place names' serials (docs/findings/area-map-is-field-scene-large-map.md).</summary>
    public static SerialRange MapNames { get; } = new("message/MapName.msg", 543, 539);

    // Its own table: the shared one leaves this file out, and other features read every serial that one knows.
    private readonly MessageSerials names = new([MapNames]);
    private readonly IAreaMap map;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<string?> closeButton;
    private readonly Func<long> millisecondsNow;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private long? openedAt;
    private bool said;
    private readonly AreaMapRows rows = new();
    private int? row;
    // The first cursor seen since the map opened: the list's. Another over it, as a question's, is not its rows.
    private long? list;

    /// <param name="map">Whether the map is up.</param>
    /// <param name="announcer">Where the line is said.</param>
    /// <param name="cleaner">Takes the game's tags out of a name.</param>
    /// <param name="closeButton">The button that closes the map as the player has it bound, or null when unread.</param>
    /// <param name="millisecondsNow">The mod's clock.</param>
    /// <param name="on">Whether the feature is on.</param>
    public AreaMapScreen(
        IAreaMap map, IAnnouncer announcer, TextCleaner cleaner, Func<string?> closeButton, Func<long> millisecondsNow,
        Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(closeButton);
        ArgumentNullException.ThrowIfNull(millisecondsNow);
        ArgumentNullException.ThrowIfNull(on);
        this.map = map;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.closeButton = closeButton;
        this.millisecondsNow = millisecondsNow;
        this.on = on;
    }

    /// <summary>Whether a row's place is said after its name, given whether the map was just opened; always when not set.
    /// </summary>
    public Func<bool, bool> SayPositions { get; init; } = _ => true;

    public bool Listening => on();

    public void Observe(MessageFileCompiled file) => names.Observe(file);

    public void Observe(SerialResolved resolve)
    {
        if (resolve.Flags == HeadingFlags && names.InFile(resolve.Serial, MapNames.File) && on())
        {
            Check(resolve.Serial);
        }
        else if (resolve.Flags == RowFlags && names.InFile(resolve.Serial, MapNames.File) && on() && map.Open())
        {
            lock (gate)
            {
                rows.Fetched(resolve.Serial);
            }
        }
    }

    /// <summary>Says the row the map's cursor settled on, after the opening's line and cutting off the row before.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.ScreenClass is not null || input.ClassRva != SkillGetScreens.SharedCursorClass || input.IsMove ||
            input.Count is not > 0 || input.Index < 0 || input.Index >= input.Count || !on() || !map.Open())
        {
            return;
        }
        bool opening;
        int? name;
        lock (gate)
        {
            if ((list ??= input.Manager) != input.Manager)
            {
                return;
            }
            rows.Settled(input.Row, input.Count.Value);
            if (row == input.Index)
            {
                return;
            }
            opening = row is null;
            row = input.Index;
            name = rows.SerialAt(input.Index);
        }
        if (opening)
        {
            // A map whose heading was never fetched still says its line first.
            Check(heading: null, waited: true);
        }
        var place = $"{input.Index + 1} of {input.Count}";
        var text = (name is { } serial ? names.TextOf(serial, cleaner) : null) is { Length: > 0 } called
            ? SayPositions(opening) ? $"{called}, {place}" : called
            : place;
        announcer.Announce(new Announcement(text, Interrupt: !opening) { Kind = SpeechKind.Navigation });
    }

    public int Pad(int pad, int buttons, bool made)
    {
        Check(heading: null);
        return buttons;
    }

    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Check(heading: null);
        return keys;
    }

    // An input read, or the heading's fetch while the map may be up: says the line once it has the name or has waited.
    private void Check(int? heading, bool waited = false)
    {
        lock (gate)
        {
            if (!map.Open())
            {
                (openedAt, said, row, list) = (null, false, null, null);
                rows.Clear();
                return;
            }
            if (said)
            {
                return;
            }
            var now = millisecondsNow();
            openedAt ??= now;
            if (heading is null && !waited && now - openedAt < NameWaitMilliseconds)
            {
                return;
            }
            said = true;
        }
        announcer.Announce(new Announcement(Line(heading), Interrupt: true) { Kind = SpeechKind.Navigation });
    }

    private string Line(int? heading)
    {
        var area = heading is { } serial ? names.TextOf(serial, cleaner) : null;
        var close = closeButton();
        return "Map." + (area is null ? "" : $" {area}.") + (close is null ? "" : $" Press {close} to close.");
    }
}
