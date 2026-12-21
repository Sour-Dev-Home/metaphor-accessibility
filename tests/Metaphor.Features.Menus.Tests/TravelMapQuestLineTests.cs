using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The words for a destination's quests (#2242), and where the panel says them. Made-up names only.</summary>
[Trait("Category", "Unit")]
public sealed class TravelMapQuestLineTests
{
    private const int Places = 4;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageFilesById files = new();
    private readonly FakeQuests quests = new();
    private bool on = true;

    public TravelMapQuestLineTests() =>
        files.Observe(new MessageFileCompiled("EN/message/Test_Places.msg", Places,
            "@Test_Place_000\n{\nHarbour\n}"));

    private TravelMapQuestLine Line() =>
        new(() => on, files, () => quests, id => id < 10 ? $"Errand {id}" : null);

    private static MessageReference Name => new(Places, 0);

    [Fact]
    public void OneQuestIsSaidByItsStateAndName()
    {
        quests.Found = [new(1, TravelQuestState.HandIn)];

        Assert.Equal("quest to hand in: Errand 1", Line().Line(Name));
        Assert.Equal("Test_Place_000", quests.Asked);
    }

    [Fact]
    public void StatesAreSaidHandInFirstAndMoreThanTwoOnlyCounted()
    {
        quests.Found =
        [
            new(1, TravelQuestState.Take), new(2, TravelQuestState.Take), new(3, TravelQuestState.Take),
            new(4, TravelQuestState.InProgress), new(5, TravelQuestState.InProgress),
            new(6, TravelQuestState.HandIn),
        ];

        Assert.Equal(
            "quest to hand in: Errand 6; 2 quests in progress: Errand 4, Errand 5; 3 quests to take",
            Line().Line(Name));
    }

    [Fact]
    public void AQuestWithNoKnownNameIsCountedAlone()
    {
        quests.Found = [new(12, TravelQuestState.InProgress)];

        Assert.Equal("quest in progress", Line().Line(Name));
    }

    [Fact]
    public void QuestsTheGameListsBeyondOursAreCountedAsOthers()
    {
        quests.Found = [new(1, TravelQuestState.Take)];

        Assert.Equal("quest to take: Errand 1; 2 other quests", Line().Line(Name, gameCount: 3));
    }

    [Fact]
    public void NothingIsSaidOffWithNoQuestsOrNoName()
    {
        Assert.Null(Line().Line(Name));
        quests.Found = [new(1, TravelQuestState.Take)];
        Assert.Null(Line().Line(null));
        Assert.Null(Line().Line(new MessageReference(Places, 7)));
        on = false;
        Assert.Null(Line().Line(Name));
    }

    [Fact]
    public void ThePanelSaysTheQuestsRightAfterTheName()
    {
        quests.Found = [new(1, TravelQuestState.HandIn)];
        var line = Line();
        var destination = new TravelMapDestination(files, announcer, new TextCleaner(TextCleanerRules.None), () => 0)
        {
            Quests = name => line.Line(name),
        };

        destination.Shown(Name, Name);

        Assert.Equal("Harbour. quest to hand in: Errand 1. Harbour", Assert.Single(announcer.Said).Text);
    }

    private sealed class FakeQuests : ITravelQuests
    {
        public IReadOnlyList<TravelQuest> Found { get; set; } = [];

        public string? Asked { get; private set; }

        public IReadOnlyList<TravelQuest> At(string nameLabel)
        {
            Asked = nameLabel;
            return Found;
        }
    }
}
