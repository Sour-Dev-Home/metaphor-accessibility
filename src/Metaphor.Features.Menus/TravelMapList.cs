using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the travel map hook calls on <see cref="TravelMapList"/>: a port the recording decorates (#1872).
/// </summary>
public interface ITravelMapList
{
    /// <inheritdoc cref="TravelMapList.Frame"/>
    void Frame(ITravelMapView view);
}

/// <summary>The travel map's destination list (#1579, the maintainer's design of 2026-12-04): the next- and
/// previous-place keys (<see cref="Step"/>) jump the pin to the places it can rest on, nearest first from where the
/// map opened, wrapping with "First" or "Last"; each step says the place's name, its quests and its position in the
/// list. On opening it says, the first time, where you are, how many places and the keys, and after that only
/// "Travel map, 4 places". Moving the pin by hand is left to the panel's speech (<see cref="TravelMapDestination"/>),
/// and a step continues from whatever place the pin is on.</summary>
/// <remarks>The map's frames come from the hook layer on the game's own thread (<see cref="Frame"/>); the keys on the
/// input thread only leave a request, which the next frame carries out, so every read of the map and the jump happen
/// on the game's thread. Where you are is the place the pin is on when the map opens, which the game likely puts there
/// ([NEEDS VERIFICATION] by ear: docs/findings/travel-map-pin-jump-static.md). An opening is a frame after
/// <see cref="OpenGapMilliseconds"/> without one; whether a long question or animation on the map also stops the frames
/// that long is [NEEDS VERIFICATION]. Days per place and routes aren't read yet (same note). The game's own objective
/// place isn't read either: the objective key (<see cref="ToObjective()"/>, #1593) uses our field-to-place links
/// through <see cref="Objective"/>.</remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.TravelMapList)]
public sealed class TravelMapList : ISteppedList, ITravelMapList
{
    /// <summary>How long without a frame starts a new opening: the map's frames stop while it's closed.</summary>
    public const long OpenGapMilliseconds = 3000;

    /// <summary>How long after its last frame the map counts as up, for the keys.</summary>
    public const long UpMilliseconds = 1000;

    /// <summary>How long after the map's last frame a key the list can't take is noted for the report log (#1579):
    /// later, the key is the field's or another screen's.</summary>
    public const long NoteMilliseconds = 10_000;

    /// <summary>The id <see cref="FirstOpen"/> says the long opening line under.</summary>
    public const string TipId = "travel-map-list";

    private readonly IMessageByReference messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<long> clock;
    private readonly Func<bool> on;
    private readonly Lock gate = new();
    private long lastFrame = long.MinValue / 2;
    private long lastShown = long.MinValue / 2;
    private bool pinOnPlace;
    private int pending;
    private bool announced;
    private int region;
    private (float X, float Y)? home;
    private int unavailable;
    private (int Kind, int Id)? rested;

    // The pending step that asks for the objective's place rather than a next or previous one.
    private const int ObjectiveStep = 2;

    /// <param name="messages">The message files, for the places' names.</param>
    /// <param name="announcer">Where the list speaks.</param>
    /// <param name="cleaner">Cleans a name's markup.</param>
    /// <param name="clock">Milliseconds, for the openings.</param>
    /// <param name="on">Whether the list is on; off, frames and keys do nothing.</param>
    public TravelMapList(
        IMessageByReference messages, IAnnouncer announcer, TextCleaner cleaner, Func<long> clock, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(on);
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.clock = clock;
        this.on = on;
    }

    /// <summary>Says the long opening line once ever, as a tip; false when it was already heard, so the short line is
    /// said instead. Unset, the short line is always said.</summary>
    public Func<string, bool>? FirstOpen { get; init; }

    /// <summary>The keys the long opening line names: next place, then the place before; null for one unbound.</summary>
    public Func<(string? Next, string? Previous)>? KeyNames { get; init; }

    /// <summary>Called with the name of the place the pin jumps to, so the panel doesn't say it a second time.</summary>
    public Action<MessageReference?>? Jumped { get; init; }

    /// <summary>A place's quests by state (#2242, <see cref="TravelMapQuestLine"/>) from its name and the game's
    /// count; null, or a null answer, for the count alone.</summary>
    public Func<MessageReference?, int, string?>? QuestLine { get; init; }

    /// <summary>The objective's places for the objective key (#1593), asked on the frame after a press; unset, the key
    /// says <see cref="NoObjectiveText"/>.</summary>
    public Func<ObjectivePlaceAnswer>? Objective { get; init; }

    /// <summary>Told each place the pin comes to rest on, for the trail's map-to-place links (#1593).</summary>
    public Action<TravelPlace>? PinMoved { get; init; }

    /// <summary>Called once the opening line is said, so the place line the panel says next queues behind it rather
    /// than cutting it (#1579, by ear 2026-12-05: cut after 23 ms).</summary>
    public Action? Opened { get; init; }

    /// <summary>Told why a key the list was pressed for did nothing (#1579): no map frame, or no input taken.</summary>
    public Action<string>? Note { get; init; }

    /// <summary>Said by the objective key when no objective place can be asked for.</summary>
    public const string NoObjectiveText = "No objective place known";

    /// <summary>Said by the objective key when the objective's places aren't ones the pin can rest on yet.</summary>
    public const string NotAvailableText = "The objective's place isn't available yet";

    /// <summary>Whether the map drew within <see cref="UpMilliseconds"/>, the list on or off, read without the lock: for a
    /// tip held back (<see cref="Metaphor.Core.Announcements.TipLine.Fits"/>).</summary>
    internal bool Showing => clock() - Volatile.Read(ref lastShown) < UpMilliseconds;

    /// <summary>Whether the map has shown a frame in the last <see cref="UpMilliseconds"/>.</summary>
    public bool IsUp
    {
        get
        {
            var now = clock();
            lock (gate)
            {
                return now - lastFrame < UpMilliseconds;
            }
        }
    }

    /// <summary>Whether the map is on screen now, the list on or off, for the repeat binding (#1761): a frame in the last
    /// <see cref="CursorEvents.QuietMilliseconds"/>, after which a screen counts as closed.</summary>
    public bool IsShown
    {
        get
        {
            var now = clock();
            lock (gate)
            {
                return now - lastShown < CursorEvents.QuietMilliseconds;
            }
        }
    }

    /// <summary>Whether the pin was on a place in the map's last frame.</summary>
    public bool PinOnPlace
    {
        get
        {
            lock (gate)
            {
                return pinOnPlace;
            }
        }
    }

    /// <summary>For the help key: how many more places aren't available yet, while the map is up; otherwise null.
    /// </summary>
    public string? HelpLine()
    {
        if (!on() || !IsUp)
        {
            return null;
        }
        lock (gate)
        {
            return unavailable == 0 ? null : $"Travel map: {Count(unavailable, "more place")} not available yet.";
        }
    }

    /// <summary>A next-place (<paramref name="direction"/> 1) or previous-place (-1) press. Returns whether the map is
    /// up, so the key is the list's; the next frame jumps.</summary>
    public bool Step(int direction)
    {
        if (!on() || direction == 0)
        {
            return false;
        }
        return Ask(Math.Sign(direction));
    }

    bool ISteppedList.StepBy(int direction) => Step(direction);

    // Sets the step the next frame takes while the map is up; otherwise notes the key soon after the map's frames stop.
    private bool Ask(int step)
    {
        var now = clock();
        long gap;
        lock (gate)
        {
            gap = now - lastFrame;
            if (gap < UpMilliseconds)
            {
                pending = step;
                return true;
            }
        }
        if (gap < NoteMilliseconds)
        {
            Note?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"travel map: {KeyName(step)} key with no map frame for {gap} ms"));
        }
        return false;
    }

    private static string KeyName(int step) => step switch
    {
        ObjectiveStep => "objective",
        > 0 => "next",
        _ => "previous",
    };

    /// <summary>An objective-key press (#1593): the next frame jumps the pin to the objective's place, by the look-ahead
    /// rule when the objective has no map of its own. Returns whether the map is up, so the key is the list's.</summary>
    public bool ToObjective()
    {
        return on() && Ask(ObjectiveStep);
    }

    /// <summary>One frame of the map, on the game's thread: the opening line once the pin's place is known, and any
    /// step asked for since the last frame.</summary>
    public void Frame(ITravelMapView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        var now = clock();
        var pin = view.Pin is { Kind: >= 0 and < 5 } shown ? shown : ((int Kind, int Id)?)null;
        lock (gate)
        {
            lastShown = now;
            pinOnPlace = pin is not null;
        }
        if (!on())
        {
            return;
        }
        int step;
        lock (gate)
        {
            if (now - lastFrame >= OpenGapMilliseconds)
            {
                announced = false;
                home = null;
                rested = null;
                pending = 0;
            }
            lastFrame = now;
            step = pending;
            pending = 0;
        }
        if (!announced && pin is { } at)
        {
            Open(view, at);
        }
        Rested(pin);
        if (step != 0 && !view.TakesInput)
        {
            Note?.Invoke($"travel map: {KeyName(step)} key dropped: {view.InputNote}");
        }
        else if (step == ObjectiveStep)
        {
            JumpToObjective(view);
        }
        else if (step != 0)
        {
            Move(view, pin, step);
        }
    }

    // Tells PinMoved of a new resting place, once per change.
    private void Rested((int Kind, int Id)? pin)
    {
        if (PinMoved is not { } moved || pin is not { } at)
        {
            return;
        }
        lock (gate)
        {
            if (rested == at)
            {
                return;
            }
            rested = at;
        }
        moved(new TravelPlace(at.Kind, at.Id));
    }

    private void JumpToObjective(ITravelMapView view)
    {
        if (Objective?.Invoke() is not { } answer)
        {
            announcer.Announce(new Announcement(NoObjectiveText, Interrupt: true));
            return;
        }
        if (answer.Places.Count == 0)
        {
            announcer.Announce(new Announcement(answer.Text ?? NoObjectiveText, Interrupt: true));
            return;
        }
        var target = answer.Places
            .Select(place => view.Places(place.Region).FirstOrDefault(shown => shown.Id == place.Place && shown.Pickable))
            .FirstOrDefault(shown => shown is not null);
        if (target is null)
        {
            announcer.Announce(new Announcement(NotAvailableText, Interrupt: true));
            return;
        }
        view.Jump(target);
        Jumped?.Invoke(target.Name);
        var line = string.Create(CultureInfo.InvariantCulture,
            $"{NameOf(target) ?? "Unnamed place"}, {(answer.Ahead ? "next objective" : "objective")}, {QuestsOf(target)}");
        announcer.Announce(new Announcement(line, Interrupt: true));
    }

    private void Open(ITravelMapView view, (int Kind, int Id) at)
    {
        var all = view.Places(at.Kind);
        var here = all.FirstOrDefault(place => place.Id == at.Id);
        var pickable = all.Count(place => place.Pickable);
        lock (gate)
        {
            announced = true;
            region = at.Kind;
            home = here is null ? null : (here.X, here.Y);
            unavailable = all.Count - pickable;
        }
        var places = Count(pickable, "place");
        var keys = KeyNames?.Invoke();
        var keyLine = keys is { Next: { } next, Previous: { } previous }
            ? $" {next} for the next place, {previous} for the one before."
            : "";
        var where = here is not null && NameOf(here) is { } name ? $" You're at {name}." : "";
        var later = unavailable == 0 ? "" : $", {Count(unavailable, "more")} not available yet";
        var full = $"Travel map.{where} {places}, nearest first{later}.{keyLine}";
        if (FirstOpen?.Invoke(full) != true)
        {
            announcer.Announce(new Announcement($"Travel map, {places}", Interrupt: false));
        }
        Opened?.Invoke();
    }

    private void Move(ITravelMapView view, (int Kind, int Id)? pin, int step)
    {
        int kind;
        (float X, float Y)? from;
        lock (gate)
        {
            kind = pin?.Kind ?? region;
            from = home;
        }
        var places = Ordered(view.Places(kind), from);
        if (places.Count == 0)
        {
            announcer.Announce(new Announcement("No places to pick", Interrupt: true));
            return;
        }
        var at = pin is { } current
            ? places.FindIndex(place => place.Kind == current.Kind && place.Id == current.Id)
            : -1;
        int index;
        string? edge = null;
        if (at < 0)
        {
            index = step > 0 ? 0 : places.Count - 1;
        }
        else
        {
            index = at + step;
            if (index >= places.Count)
            {
                (index, edge) = (0, "First");
            }
            else if (index < 0)
            {
                (index, edge) = (places.Count - 1, "Last");
            }
        }
        var target = places[index];
        view.Jump(target);
        Jumped?.Invoke(target.Name);
        var line = string.Create(CultureInfo.InvariantCulture,
            $"{NameOf(target) ?? "Unnamed place"}, {QuestsOf(target)}, {index + 1} of {places.Count}");
        announcer.Announce(new Announcement(edge is null ? line : $"{edge}. {line}", Interrupt: true));
    }

    /// <summary>The places the pin can rest on, nearest first from <paramref name="from"/> (ties and an unknown start
    /// by the layout's order).</summary>
    public static List<TravelMapPlace> Ordered(IReadOnlyList<TravelMapPlace> places, (float X, float Y)? from)
    {
        ArgumentNullException.ThrowIfNull(places);
        var pickable = places.Where(place => place.Pickable);
        return from is { } start
            ? [.. pickable.OrderBy(place => Distance(place, start))]
            : [.. pickable];
    }

    private static float Distance(TravelMapPlace place, (float X, float Y) from) =>
        ((place.X - from.X) * (place.X - from.X)) + ((place.Y - from.Y) * (place.Y - from.Y));

    private string QuestsOf(TravelMapPlace place) =>
        QuestLine?.Invoke(place.Name, place.Quests) ?? Quests(place.Quests);

    private static string Quests(int count) => count switch
    {
        <= 0 => "no quests",
        1 => "1 quest",
        _ => string.Create(CultureInfo.InvariantCulture, $"{count} quests"),
    };

    private static string Count(int count, string noun) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 || noun == "more" ? "" : "s")}");

    private string? NameOf(TravelMapPlace place) =>
        place.Name is { } name && messages.Find(name) is { } message &&
        cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;
}
