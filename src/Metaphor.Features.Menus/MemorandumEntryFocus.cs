using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks a Memorandum entry as it opens (#1087): its title, then the text of each of its pages, cutting off
/// the last line. The entry is the one the Memorandum list's cursor was on (its row's number,
/// <see cref="ScreenEvent.RowId"/>), its title the one <see cref="MemorandumListFocus"/> says for it, and its pages the
/// messages of the texts' file labelled with the title's number. Says nothing while off, or when the entry or its title
/// isn't known. Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the entry screen has no rows (count 0) and no hooked call names its
/// text; the texts' file, compiled as the list opens, labels entry title <c>Memorandum_Message_Title_k</c>'s pages
/// <c>Memorandum_Message_Page_k_01</c> on (docs/findings/quick-menu-story-and-tutorial-lists-static.md). Whether the
/// screen shows the pages one at a time is <c>[NEEDS VERIFICATION]</c>, so all are said on opening.</remarks>
[FeatureSetting<MenusFeature>(MenusFeature.MemorandumEntries)]
public sealed class MemorandumEntryFocus : IScreenObserver
{
    /// <summary>The texts' file, by its path from the <c>message</c> folder on, the key
    /// <see cref="MessageFilePositions"/> uses.</summary>
    public const string TextsFile = "message/system/Memorandum_Text.msg";

    /// <summary>The texts' file as game build 548ddc95… (Steam build 18330018) compiles it: 381 pages. Another count is
    /// another build's file.</summary>
    public static MessageFileShape Steam18330018 { get; } = new(TextsFile, 381);

    /// <summary>The entry, by its choice's class on build 548ddc95 (message log of 2026-12-05 run 3).</summary>
    public static Screen Screen { get; } = new("Memorandum entry", "GlossaryChoice@ope@ui@app");

    private const string TitlePrefix = "Memorandum_Message_Title_";
    private const string PagePrefix = "Memorandum_Message_Page_";

    private readonly MessageFilePositions files;
    private readonly Func<MemorandumBookIds?> entries;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<bool> on;
    private const int NoEntry = -1;

    private volatile int focused = NoEntry;

    /// <param name="files">The compiled messages kept by position, the titles' and texts' files among them.</param>
    /// <param name="entries">The game's entry table, which names each entry number's title; null until it loads.</param>
    /// <param name="announcer">Where the entry is spoken: the menus' speech.</param>
    /// <param name="cleaner">Turns a title's and a page's text into speech.</param>
    /// <param name="on">Whether an opened entry is said.</param>
    public MemorandumEntryFocus(
        MessageFilePositions files, Func<MemorandumBookIds?> entries, IAnnouncer announcer, TextCleaner cleaner,
        Func<bool> on)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        ArgumentNullException.ThrowIfNull(on);
        this.files = files;
        this.entries = entries;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.on = on;
    }

    /// <summary>Keeps the list's focused entry, and speaks it when the entry screen opens.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen == MemorandumListFocus.Screen && change.Change != ScreenChange.Left)
        {
            focused = change.RowId ?? NoEntry;
            return;
        }
        if (change.Screen != Screen || change.Change != ScreenChange.Entered || !on())
        {
            return;
        }
        // Spent on this opening: another route into the entry screen never says the list's last entry.
        var entry = focused;
        focused = NoEntry;
        if (entry != NoEntry && Line(entry) is { } line)
        {
            announcer.Announce(new Announcement(line, Interrupt: true));
        }
    }

    private string? Line(int entry)
    {
        if (entries() is not { } table || MemorandumListFocus.TitleOf(files, table, entry) is not { } title
            || cleaner.Clean(title.Text) is not { Length: > 0 } heading)
        {
            return null;
        }
        var pages = title.Label.StartsWith(TitlePrefix, StringComparison.Ordinal)
            ? Pages(PagePrefix + title.Label[TitlePrefix.Length..] + "_")
            : [];
        return pages.Count == 0 ? heading : $"{heading}. {string.Join(" ", pages)}";
    }

    // The texts' pages labelled with the title's number, in file order: at most 381 labels, once per opened entry.
    private List<string> Pages(string prefix)
    {
        var pages = new List<string>();
        for (var position = 0; position < Steam18330018.Count; position++)
        {
            if (files.Find(TextsFile, position) is not { } message)
            {
                break;
            }
            if (message.Label.StartsWith(prefix, StringComparison.Ordinal)
                && cleaner.Clean(message.Text) is { Length: > 0 } text)
            {
                pages.Add(text);
            }
        }
        return pages;
    }
}
