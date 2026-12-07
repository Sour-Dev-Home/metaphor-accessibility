using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks a Memorandum entry one page at a time (#1087): on opening, its title, "page 1 of N" and that page's
/// text; on each page turn, "page k of N" and page k's text; an entry of one page says its title and text alone. Each
/// line cuts off the last. The entry is the one the Memorandum list's cursor was on (its row's number,
/// <see cref="ScreenEvent.RowId"/>), its title the one <see cref="MemorandumListFocus"/> says for it, its pages the
/// messages of the texts' file labelled with the title's number, and the page shown the entry screen's own
/// (<see cref="ScreenEvent.Shown"/>, 1 when unread). Says nothing while off, or when the entry or its title isn't known.
/// Safe to call from several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the texts' file, compiled as the list opens, labels entry title
/// <c>Memorandum_Message_Title_k</c>'s pages <c>Memorandum_Message_Page_k_01</c> on
/// (docs/findings/quick-menu-story-and-tutorial-lists-static.md); the choice keeps the shown page at <c>+0x3f8</c>
/// (docs/findings/memorandum-entry-page-and-brightness-level.md). That an entry's page count is its labels' count is
/// <c>[NEEDS VERIFICATION]</c>.</remarks>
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
    public static Screen Screen { get; } = new("Memorandum entry", ShownValues.MemorandumEntryClass);

    private const string TitlePrefix = "Memorandum_Message_Title_";
    private const string PagePrefix = "Memorandum_Message_Page_";

    private readonly MessageFilePositions files;
    private readonly Func<MemorandumBookIds?> entries;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Func<bool> on;
    private const int NoEntry = -1;

    // The list's focused entry, and the entry open on the entry screen; each NoEntry when there is none.
    private volatile int focused = NoEntry;
    private volatile int opened = NoEntry;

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

    /// <summary>Keeps the list's focused entry, speaks the entry when its screen opens, and each page it turns to.
    /// </summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen == MemorandumListFocus.Screen && change.Change != ScreenChange.Left)
        {
            focused = change.RowId ?? NoEntry;
            return;
        }
        if (change.Screen != Screen)
        {
            return;
        }
        string? line = null;
        switch (change.Change)
        {
            case ScreenChange.Entered:
                // Spent on this opening: another route into the entry screen never says the list's last entry.
                opened = focused;
                focused = NoEntry;
                line = on() ? Opening(opened, change.Shown ?? 1) : null;
                break;
            case ScreenChange.ValueChanged when change.Shown is { } page:
                line = on() ? Turned(opened, page) : null;
                break;
            case ScreenChange.Left:
                opened = NoEntry;
                break;
        }
        if (line is not null)
        {
            announcer.Announce(new Announcement(line, Interrupt: true));
        }
    }

    // "Title, page k of N. Text", or "Title. Text" for an entry of one page; the title alone with no pages.
    private string? Opening(int entry, int page)
    {
        if (entry == NoEntry || Title(entry) is not { } title)
        {
            return null;
        }
        var pages = Pages(title.Label);
        if (pages.Count == 0)
        {
            return title.Heading;
        }
        if (pages.Count == 1)
        {
            return Joined(title.Heading, pages[0]);
        }
        return page >= 1 && page <= pages.Count ? Joined($"{title.Heading}, page {page} of {pages.Count}", pages[page - 1])
            : title.Heading;
    }

    // "Page k of N. Text", or null when the entry or that page isn't known.
    private string? Turned(int entry, int page)
    {
        if (entry == NoEntry || Title(entry) is not { } title)
        {
            return null;
        }
        var pages = Pages(title.Label);
        return page >= 1 && page <= pages.Count ? Joined($"Page {page} of {pages.Count}", pages[page - 1]) : null;
    }

    private static string Joined(string heading, string? text) => text is null ? heading : $"{heading}. {text}";

    private (string Label, string Heading)? Title(int entry) =>
        entries() is { } table && MemorandumListFocus.TitleOf(files, table, entry) is { } title
            && cleaner.Clean(title.Text) is { Length: > 0 } heading
            ? (title.Label, heading)
            : null;

    // The texts' pages labelled with the title's number, in file order, each its cleaned text or null when empty: at
    // most 381 labels, once per opening or page turn.
    private List<string?> Pages(string titleLabel)
    {
        var pages = new List<string?>();
        if (!titleLabel.StartsWith(TitlePrefix, StringComparison.Ordinal))
        {
            return pages;
        }
        var prefix = PagePrefix + titleLabel[TitlePrefix.Length..] + "_";
        for (var position = 0; position < Steam18330018.Count; position++)
        {
            if (files.Find(TextsFile, position) is not { } message)
            {
                break;
            }
            if (message.Label.StartsWith(prefix, StringComparison.Ordinal))
            {
                pages.Add(cleaner.Clean(message.Text) is { Length: > 0 } text ? text : null);
            }
        }
        return pages;
    }
}
