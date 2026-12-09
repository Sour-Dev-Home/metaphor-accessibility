using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the story window hook calls on <see cref="StoryPopups"/>: a port the recording decorates (#1872).
/// </summary>
public interface IStoryPopups
{
    /// <inheritdoc cref="StoryPopups.WindowUpdated"/>
    void WindowUpdated(long window, int id, int page, bool shown);
}

/// <summary>Speaks a System &gt; Story entry's pop-up (#1454) as it opens, "title, n pages. first page", and each page it
/// turns to, "Page n of m. text", the way <see cref="TutorialPopups"/> speaks a tutorial's: the pop-up looks like a
/// tutorial's but is its own window, <c>UUIC_Common_Story</c> (docs/findings/story-popup-window-static.md). The title
/// and pages are the messages the story table names for the window's id, found by label hash in
/// <c>System_Story_1.msg</c> and <c>_2.msg</c>, which the game compiles as the list opens. A pop-up whose id the table
/// hasn't is said as "Story". Safe to call from several threads.</summary>
[FeatureSetting<MenusFeature>(MenusFeature.StoryList)]
public sealed class StoryPopups : IStoryPopups
{
    /// <summary>What a pop-up is said as when its title can't be found.</summary>
    public const string Untitled = "Story";

    private readonly TutorialPopups popups;

    /// <param name="messages">The compiled messages, by label hash.</param>
    /// <param name="announcer">Where the pop-up is spoken.</param>
    /// <param name="cleaner">Turns a message's text into speech.</param>
    /// <param name="table">The story table, or null while it loads or when it couldn't be read.</param>
    /// <param name="clock">Milliseconds, for <see cref="TutorialPopups.StaleMilliseconds"/>; the system's tick count
    /// when null.</param>
    public StoryPopups(
        IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, Func<StoryTable?> table, Func<long>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        popups = new(messages, announcer, cleaner, id => table()?.Entry(id), Untitled, clock);
    }

    /// <summary>What was last said for the pop-up on screen, for the repeat binding; null while none is up.</summary>
    public string? OnScreen => popups.OnScreen;

    /// <summary>The story window <paramref name="window"/> after one of its updates: the entry id it holds, the page it
    /// shows (from 0) and whether it is showing. A window that isn't showing, before its open is done or after it has
    /// closed, is forgotten, so the next time it shows is a new pop-up.</summary>
    public void WindowUpdated(long window, int id, int page, bool shown) =>
        popups.WindowUpdated(window, id, model: window, page, ended: !shown);
}
