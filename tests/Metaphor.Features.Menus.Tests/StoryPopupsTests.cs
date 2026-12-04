using System.Buffers.Binary;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>A Story entry's pop-up (#1454) is spoken as it opens, "title, n pages. first page", and each page it turns
/// to, from the messages the story table names for the window's id. Window updates in, announcements out; made-up
/// labels and text only.</summary>
[Trait("Category", "Unit")]
public sealed class StoryPopupsTests
{
    private const string Titles = "@Made_Story_Title_2\n{\nA Made Title\n<WAIT>\n}\n\n@Made_Story_Title_1\n{\nFirst\n<WAIT>\n}";
    private const string Pages =
        "@Made_Story_Page_7\n{\nThe first page.\n<WAIT>\n}\n\n@Made_Story_Page_3\n{\nThe second page.\n<WAIT>\n}";
    private const long Window = 0x7000;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageLibrary library = new();
    private readonly StoryPopups popups;

    public StoryPopupsTests()
    {
        var table = StoryTable.Parse(TableBytes(
            (0x1165, "Made_Story_Title_1", ["Made_Story_Page_3"]),
            (0x1167, "Made_Story_Title_2", ["Made_Story_Page_7", "Made_Story_Page_3"]),
            (0x1169, "Missing_Title", ["Made_Story_Page_7"])));
        popups = new(library, announcer, new TextCleaner(TextCleanerRules.None), () => table, () => 1_000);
        library.Observe(new MessageFileCompiled("EN/message/system/System_Story_1.msg", 135, Titles));
        library.Observe(new MessageFileCompiled("EN/message/system/System_Story_2.msg", 136, Pages));
    }

    // The table's layout (docs/findings/story-list-titles-static.md), unused slots as the empty label's hash.
    private static byte[] TableBytes(params (uint Field, string Title, string[] Pages)[] entries)
    {
        var bytes = new byte[0x10 + entries.Length * 0x60];
        "STORY"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), entries.Length);
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = bytes.AsSpan(0x10 + i * 0x60);
            BinaryPrimitives.WriteUInt32LittleEndian(entry, entries[i].Field);
            Convert.FromHexString(MessageLibrary.LabelHash(entries[i].Title)).CopyTo(entry[8..]);
            for (var slot = 0; slot < 4; slot++)
            {
                var label = slot < entries[i].Pages.Length ? entries[i].Pages[slot] : "";
                Convert.FromHexString(MessageLibrary.LabelHash(label)).CopyTo(entry[(0x18 + slot * 0x12)..]);
            }
        }
        return bytes;
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void AnOpenedEntryIsSpokenAsItsTitlePageCountAndFirstPage()
    {
        popups.WindowUpdated(Window, id: 1, page: 0, shown: true);

        Assert.Equal(["A Made Title, 2 pages. The first page."], Said());
        Assert.True(announcer.Said.Single().Interrupt);
        Assert.Equal("A Made Title, 2 pages. The first page.", popups.OnScreen);
    }

    [Fact]
    public void EachPageTurnedToIsSpokenOnce()
    {
        popups.WindowUpdated(Window, 1, page: 0, shown: true);
        popups.WindowUpdated(Window, 1, page: 1, shown: true);
        popups.WindowUpdated(Window, 1, page: 1, shown: true);
        popups.WindowUpdated(Window, 1, page: 0, shown: true);

        Assert.Equal(
            ["A Made Title, 2 pages. The first page.", "Page 2 of 2. The second page.", "Page 1 of 2. The first page."],
            Said());
    }

    [Fact]
    public void AWindowNotYetShowingSaysNothingUntilItShows()
    {
        popups.WindowUpdated(Window, 0, page: 0, shown: false);
        popups.WindowUpdated(Window, 1, page: 0, shown: false);
        popups.WindowUpdated(Window, 1, page: 0, shown: true);

        Assert.Equal(["A Made Title, 2 pages. The first page."], Said());
    }

    [Fact]
    public void TheSameEntryOpenedAgainAfterItClosedIsSpokenAgain()
    {
        popups.WindowUpdated(Window, 0, page: 0, shown: true);
        popups.WindowUpdated(Window, 0, page: 0, shown: false);
        popups.WindowUpdated(Window, 0, page: 0, shown: true);

        Assert.Equal(["First, 1 page. The second page.", "First, 1 page. The second page."], Said());
    }

    [Fact]
    public void TheIdMayBeTheEntrysFieldAndAnUnknownIdIsSaidAsStory()
    {
        popups.WindowUpdated(Window, 0x1167, page: 0, shown: true);
        popups.WindowUpdated(Window + 8, 99, page: 0, shown: true);
        popups.WindowUpdated(Window + 16, 2, page: 0, shown: true);

        Assert.Equal(["A Made Title, 2 pages. The first page.", "Story", "Story, 1 page. The first page."], Said());
    }
}
