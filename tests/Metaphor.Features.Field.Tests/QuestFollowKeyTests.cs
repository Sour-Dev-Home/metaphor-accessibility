using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The follow key on the quest list (#2240): P, or LB with X, follows the highlighted quest and says so, and is
/// kept from the game only while the list names one. Made-up quests and names only.</summary>
[Trait("Category", "Unit")]
public sealed class QuestFollowKeyTests
{
    private const int P = 0x50;
    private const int Lb = 0x0400;
    private const int X = 0x8000;

    private readonly List<Announcement> said = [];
    private readonly FollowedQuest follow = new(() => FollowedQuestTests.Routes, _ => 1, () => true);
    private FocusedQuest? focused = new(1, "Made-up Quest");

    private sealed class Focus(Func<FocusedQuest?> focused) : IQuestListFocus
    {
        public FocusedQuest? Focused() => focused();
    }

    private sealed class Recording(List<Announcement> said) : IAnnouncer
    {
        public void Announce(Announcement announcement) => said.Add(announcement);
    }

    private QuestFollowKey Key() =>
        new(() => new Focus(() => focused), follow, () => ModSettings.Defaults, new Recording(said));

    [Fact]
    public void PressingPFollowsTheHighlightedQuestAndKeepsTheKeyFromTheGame()
    {
        var key = Key();

        var handed = key.Keys([P]);

        Assert.Empty(handed);
        Assert.Equal(1, follow.Followed);
        Assert.Equal("Following Made-up Quest. Next: talk to the giver", Assert.Single(said).Text);
    }

    [Fact]
    public void HoldingTheKeyActsOnce()
    {
        var key = Key();

        key.Keys([P]);
        key.Keys([P]);

        Assert.Single(said);
        Assert.Equal(1, follow.Followed);
    }

    [Fact]
    public void OffTheQuestListTheKeyReachesTheGameAndDoesNothing()
    {
        focused = null;
        var key = Key();

        Assert.Equal([P], key.Keys([P]));
        Assert.Null(follow.Followed);
        Assert.Empty(said);
    }

    [Fact]
    public void LbWithXFollowsAndXIsKeptFromTheGame()
    {
        var key = Key();

        var handed = key.Pad(0, Lb | X, made: true);

        Assert.Equal(Lb, handed);
        Assert.Equal(1, follow.Followed);
    }

    [Fact]
    public void XAloneReachesTheGame()
    {
        var key = Key();

        Assert.Equal(X, key.Pad(0, X, made: true));
        Assert.Null(follow.Followed);
    }

    [Fact]
    public void LbIsHeldBackOnlyWhileTheListNamesAQuest()
    {
        var key = Key();

        Assert.Equal(Lb, key.HeldButtons());
        focused = null;
        Assert.Equal(0, key.HeldButtons());
    }

    [Fact]
    public void TheKeyAndChordAreListedForTheMenus()
    {
        var entry = Assert.Single(FieldKeys.All, entry => entry.Feature.Equals(FieldFeature.FollowQuest));

        Assert.Equal(KeyPlaces.Menu, entry.Places);
        Assert.Equal(P, entry.Key.Key!.Default);
        Assert.Equal(X, entry.Key.Button!.Default);
        Assert.Equal(Lb, entry.Key.Hold!.Default);
    }
}
