using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the System &gt; Story list (#1454) and the quick menu's (#1702): on entering one "Story", then
/// each row as its entry's title and position ("Death of a King, 1 of 42": the titles' file's first message; that it
/// is row 1 is <c>[NEEDS VERIFICATION]</c>), each cutting off the last. Row n's title is message n of the story titles' file, which
/// the game compiles as the list opens. A row whose title isn't known, or every row while the feature is
/// off, is said by its position. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the game's story table, <c>COMMON/ui/story/StoryID.bin</c>, lists
/// 46 entries whose title labels are the titles' file's 46 messages in file order
/// (docs/findings/story-list-titles-static.md). That the list's rows are the table's first entries, in its order, is
/// <c>[NEEDS VERIFICATION]</c>: one Debug run saw count 42 and no row numbers. The entry's pop-up isn't spoken yet.
/// </remarks>
[FeatureSetting<MenusFeature>(MenusFeature.StoryList)]
public sealed class StoryListFocus : IScreenObserver
{
    /// <summary>The titles' file, by its path from the <c>message</c> folder on, the key
    /// <see cref="MessageFilePositions"/> uses.</summary>
    public const string TitlesFile = "message/system/System_Story_1.msg";

    /// <summary>The titles' file as game build 548ddc95… (Steam build 18330018) compiles it: 46 messages, one per entry
    /// of the story table. Another count is another build's file, whose positions say nothing.</summary>
    public static MessageFileShape Steam18330018 { get; } = new(TitlesFile, 46);

    /// <summary>The list, by its choice's class on build 548ddc95 (message log of 2026-12-03, mod c793b913).</summary>
    public static Screen Screen { get; } = new("Story", "SystemStoryChoice@ope@ui@app");

    /// <summary>The quick menu's list (#1702), which compiles the same titles' file as it opens, and whose row 2 opened
    /// story entry 1 (message log of 2026-12-05 run 3, docs/findings/quick-menu-story-and-tutorial-lists-static.md).
    /// </summary>
    public static Screen QuickScreen { get; } = new("Story", "InstantStoryChoice@ope@ui@app");

    private readonly MessageFilePositions files;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<bool> on;

    /// <param name="files">The compiled messages kept by position, the titles' file among them.</param>
    /// <param name="announcer">Where the rows are spoken: the menus' speech, so the positions stay with them.</param>
    /// <param name="cleaner">Turns a title's text into speech.</param>
    /// <param name="on">Whether the titles are said; off, the positions alone.</param>
    public StoryListFocus(MessageFilePositions files, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(on);
        this.files = files;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.on = on;
    }

    /// <summary>Speaks the focus when the list is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if ((change.Screen != Screen && change.Screen != QuickScreen) || change.Change == ScreenChange.Left
            || change.Index < 0)
        {
            return;
        }
        var line = change.Positioned(on() ? Title(change.Index) : null);
        var heading = change.Change == ScreenChange.Entered ? $"{change.Screen.Name}, " : "";
        announcer.Announce(new Announcement(heading + line, Interrupt: true));
    }

    private string? Title(int row) =>
        files.Find(TitlesFile, row) is { } message && cleaner.Clean(message.Text) is { Length: > 0 } text ? text : null;
}
