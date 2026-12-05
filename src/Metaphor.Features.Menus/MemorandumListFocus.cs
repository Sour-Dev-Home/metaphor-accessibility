using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Memorandum list (#1087): on entering it "Memorandum", then each row as its entry's title and
/// position, each cutting off the last. A row's entry is the number its list keeps for it
/// (<see cref="ScreenEvent.RowId"/>, <see cref="MemorandumList"/>), and its title the message at that position in the
/// titles' file the game compiles at start-up. A row whose number or title isn't known, or every row while the feature is
/// off, is said by its position. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the titles' file holds 273 messages, and no hooked call names a
/// title while the list's cursor moves (message log of 2026-12-05). That entry number n is the file's message n, counted
/// from 0, is <c>[NEEDS VERIFICATION]</c> (docs/findings/memorandum-list-entry-numbers-static.md). The tabs aren't said
/// yet: which field holds the shown tab isn't known.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.MemorandumList)]
public sealed class MemorandumListFocus : IScreenObserver
{
    /// <summary>The titles' file, by its path from the <c>message</c> folder on, the key
    /// <see cref="MessageFilePositions"/> uses.</summary>
    public const string TitlesFile = "message/system/Memorandum_Title.msg";

    /// <summary>The titles' file as game build 548ddc95… (Steam build 18330018) compiles it: 273 messages. Another count
    /// is another build's file, whose positions say nothing.</summary>
    public static MessageFileShape Steam18330018 { get; } = new(TitlesFile, 273);

    /// <summary>The list, by its choice's class on build 548ddc95 (message log of 2026-12-05).</summary>
    public static Screen Screen { get; } = new("Memorandum", MemorandumList.ScreenClass);

    private readonly MessageFilePositions files;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<bool> on;

    /// <param name="files">The compiled messages kept by position, the titles' file among them.</param>
    /// <param name="announcer">Where the rows are spoken: the menus' speech, so the positions stay with them.</param>
    /// <param name="cleaner">Turns a title's text into speech.</param>
    /// <param name="on">Whether the titles are said; off, the positions alone.</param>
    public MemorandumListFocus(MessageFilePositions files, IAnnouncer announcer, TextCleaner cleaner, Func<bool> on)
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

    /// <summary>Speaks the focus when the list is entered or its focus moves, a tab change included.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var line = change.Positioned(on() ? Title(change.RowId) : null);
        var heading = change.Change == ScreenChange.Entered ? $"{Screen.Name}, " : "";
        announcer.Announce(new Announcement(heading + line, Interrupt: true));
    }

    private string? Title(int? entry) =>
        entry is { } number && files.Find(TitlesFile, number) is { } message
            && cleaner.Clean(message.Text) is { Length: > 0 } text
            ? text
            : null;
}
