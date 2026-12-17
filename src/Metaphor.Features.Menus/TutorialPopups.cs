using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the tutorial window hooks call on <see cref="TutorialPopups"/>: a port the recording decorates
/// (#1872).</summary>
public interface ITutorialPopups
{
    /// <inheritdoc cref="TutorialPopups.WindowUpdated"/>
    void WindowUpdated(long window, int number, long model, int? page, bool ended);
}

/// <summary>Speaks a tutorial pop-up as it opens (#118): "title, n pages", then its first page's text, cutting off what
/// was being said; then each page it turns to, "Page n of m. text". The title and pages are the messages the game's tutorial table names for the pop-up's tutorial
/// number (<see cref="TutorialTable"/>), found by label hash in the files the game compiled. A title that isn't
/// compiled is said as "Tutorial", and so is a pop-up whose number the table hasn't, with no page count. Safe to call
/// from several threads.</summary>
/// <remarks>A pop-up is told apart by its window's own fields: the open writes the tutorial number to the window and
/// builds the object it keeps for it (docs/findings/tutorial-popup-window-static.md). A window whose object is gone or
/// whose state says ended is closed, so the next object it holds is a new pop-up. That those fields mean this is a lead
/// from the exe and one run (#594) <c>[NEEDS VERIFICATION]</c>. The page shown is the object's own field, which
/// stepped 0, 1, 2, 1, 0 with the page turns of a by-ear run (docs/raw-sources/tutorial-page-index-by-ear-2026-11-21.md).
/// The Story list's pop-ups (#1454) are spoken by an instance of their own, behind their own setting.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.Tutorials, MenusFeature.StoryList)]
public sealed class TutorialPopups : ITutorialPopups
{
    /// <summary>What a pop-up is said as when its title can't be found.</summary>
    public const string Untitled = "Tutorial";

    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<int, TutorialEntry?> entries;
    private readonly string untitled;
    // The game has two pop-up windows (#118); more than this many remembered means stale ones, so all are forgotten.
    private const int MaxWindows = 8;

    /// <summary>How long a window that hasn't updated still counts as on screen. A window can stop updating without
    /// saying it ended (the party-join one isn't followed at all), and the per-frame update runs many times inside
    /// this.</summary>
    public const long StaleMilliseconds = 1_000;

    private readonly Lock gate = new();
    private readonly Func<long> clock;
    // Each window's pop-up as last spoken: its number, its object, its page, what was said for it, when it was said
    // and when the window last updated.
    private readonly Dictionary<long, Shown> shown = [];
    private long spoken;
    // Whether the key hint has been said this sitting (#2134): four tutorials in a row said it four times.
    private bool hinted;

    /// <param name="messages">The compiled messages, by label hash.</param>
    /// <param name="announcer">Where the pop-up is spoken.</param>
    /// <param name="cleaner">Turns a message's text into speech.</param>
    /// <param name="table">The tutorial table, or null while it loads or when it couldn't be read.</param>
    /// <param name="clock">Milliseconds, for <see cref="StaleMilliseconds"/>; the system's tick count when null.</param>
    public TutorialPopups(
        IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, Func<TutorialTable?> table, Func<long>? clock = null)
        : this(messages, announcer, cleaner, Lookup(table), Untitled, clock)
    {
    }

    /// <summary>Pop-ups whose entries come from another table, such as the Story list's (#1454, <see cref="StoryPopups"/>),
    /// which open in a window like the tutorials' and are spoken the same way.</summary>
    /// <param name="messages">The compiled messages, by label hash.</param>
    /// <param name="announcer">Where the pop-up is spoken.</param>
    /// <param name="cleaner">Turns a message's text into speech.</param>
    /// <param name="entries">A pop-up's title and pages by its number, or null when they aren't known.</param>
    /// <param name="untitled">What a pop-up is said as when its title can't be found.</param>
    /// <param name="clock">Milliseconds, for <see cref="StaleMilliseconds"/>; the system's tick count when null.</param>
    public TutorialPopups(
        IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, Func<int, TutorialEntry?> entries,
        string untitled, Func<long>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentException.ThrowIfNullOrEmpty(untitled);
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.entries = entries;
        this.untitled = untitled;
        this.clock = clock ?? (() => Environment.TickCount64);
    }

    private static Func<int, TutorialEntry?> Lookup(Func<TutorialTable?> table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return number => table()?.Entry(number);
    }

    /// <summary>What was last said for the pop-up on screen, for the repeat binding to say again (by-ear finding,
    /// 2026-11-21): the open's "title, n pages. text" or the last page turned to. Null while no window holding a
    /// pop-up has updated within <see cref="StaleMilliseconds"/>. With two up, the one spoken last.</summary>
    public string? OnScreen
    {
        get
        {
            var now = clock();
            lock (gate)
            {
                string? said = null;
                var latest = long.MinValue;
                foreach (var popUp in shown.Values)
                {
                    if (popUp.Said is not null && now - popUp.Updated < StaleMilliseconds && popUp.Spoken > latest)
                    {
                        said = popUp.Said;
                        latest = popUp.Spoken;
                    }
                }
                return said;
            }
        }
    }

    /// <summary>The pop-up window <paramref name="window"/> after one of its updates or opens: the tutorial number it holds, the
    /// object it keeps for that tutorial (0 for none) and whether its state says it has ended. A window holding a new
    /// object, or a new number, is a pop-up that just opened, and is spoken once with the page it shows. The same pop-up
    /// on another <paramref name="page"/> (counted from 0; null when it couldn't be read) has turned a page, which is
    /// spoken as "Page n of m. text".</summary>
    public void WindowUpdated(long window, int number, long model, int? page, bool ended)
    {
        string? said;
        lock (gate)
        {
            if (ended || model == 0)
            {
                shown.Remove(window);
                return;
            }
            var now = clock();
            var known = shown.TryGetValue(window, out var last) && last.Number == number && last.Model == model;
            if (known && (page is null || page == last.Page))
            {
                shown[window] = last with { Updated = now };
                return;
            }
            if (!known && shown.Count >= MaxWindows)
            {
                shown.Clear();
            }
            var entry = entries(number);
            said = !known
                ? Opened(number, entry, page ?? 0)
                : entry is not null && page is { } turned && turned >= 0 && turned < entry.PageHashes.Count
                    ? Turned(number, entry, turned)
                    : null;
            shown[window] = said is null
                ? last with { Page = page, Updated = now }
                : new Shown(number, model, page, said, ++spoken, now);
        }
        // Spoken outside the lock: the announcer may take its time.
        if (said is not null)
        {
            announcer.Announce(new Announcement(said, Interrupt: true));
        }
    }

    private readonly record struct Shown(int Number, long Model, int? Page, string? Said, long Spoken, long Updated);

    /// <summary>The help key's bindings, said after a pop-up's last page (#806), since a tutorial may ask for a button
    /// the mod takes or a menu the player needs the mod's keys for; null, the default, says nothing. Said on the first
    /// last page of a sitting only (#2134).</summary>
    public Func<string?> KeyHint { get; init; } = () => null;

    /// <summary>The mod's own guidance for a tutorial number, said after its last page and before the key hint
    /// (#1030), such as what the mod says on that screen; null, the default, says nothing.</summary>
    public Func<int, string?> Guidance { get; init; } = _ => null;

    private string Opened(int number, TutorialEntry? entry, int page)
    {
        if (entry is null)
        {
            return untitled;
        }
        var title = Text(entry.TitleHash) ?? untitled;
        var pages = entry.PageHashes.Count;
        var said = string.Create(CultureInfo.InvariantCulture, $"{title}, {pages} {(pages == 1 ? "page" : "pages")}");
        return page >= 0 && page < pages && Text(entry.PageHashes[page]) is { } shown
            ? WithHint($"{said}. {shown}", number, entry, page)
            : said;
    }

    private string Turned(int number, TutorialEntry entry, int page)
    {
        var said = string.Create(CultureInfo.InvariantCulture, $"Page {page + 1} of {entry.PageHashes.Count}");
        return WithHint(Text(entry.PageHashes[page]) is { } shown ? $"{said}. {shown}" : said, number, entry, page);
    }

    // The last page ends with the mod's guidance, then the hint, when there are any: "From the mod: ... For the mod's
    // keys here, press F1, or ...". The hint only until it has been said once; called inside the lock.
    private string WithHint(string said, int number, TutorialEntry entry, int page)
    {
        if (page != entry.PageHashes.Count - 1)
        {
            return said;
        }
        if (Guidance(number) is { Length: > 0 } guidance)
        {
            said = $"{said}{Stop(said)} From the mod: {guidance}";
        }
        if (hinted || KeyHint() is not { Length: > 0 } keys)
        {
            return said;
        }
        hinted = true;
        return $"{said}{Stop(said)} For the mod's keys here, press {keys}.";
    }

    private static string Stop(string said) =>
        said.EndsWith('.') || said.EndsWith('!') || said.EndsWith('?') ? "" : ".";

    private string? Text(string labelHash) =>
        messages.FindByLabelHash(labelHash) is { } message && cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;
}
