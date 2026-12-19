using Metaphor.Core;

namespace Metaphor.Features.Field.Tests;

/// <summary>Where a Follower or a quest's giver is now (#2246): their spots' gates against the date and the story
/// flags, named by the map's own name, a Follower's line marked unconfirmed, and nothing said when a gate can't be read.
/// Made-up groups, maps, flags, quests and names only.</summary>
[Trait("Category", "Unit")]
public sealed class WhereNowTests
{
    private const int Morning = 1;
    private const int Night = 5;
    private const int TownMap = 20;
    private const int InnMap = 21;

    private readonly HashSet<int> set = [0x1170];
    private readonly Dictionary<int, string> mapNames = new() { [TownMap] = "Town", [InnMap] = "Inn" };
    private readonly List<string> followers = [];
    private readonly List<string> quests = [];
    private GameDate? date = GameDate.From(10, 0, Morning);
    private bool flagsRead = true;
    private readonly HashSet<int> flagsUnread = [];

    private static string DaySlots => "[\"asa\", \"gozen\", \"hiru\", \"yugata\"]";

    private static string NightSlots => "[\"yoake\", \"yoru\", \"shinya\"]";

    // A Follower's follower-layout record of group `group` on map `map`, placed while flag `from` is on and `until` off.
    private void Follower(int group, int map, string slots, string from = "0x1170", string until = "0x1171") =>
        followers.Add($$"""
            {"group": {{group}}, "index": 0, "npc": 1900, "map": {{map}}, "field": "f_0011_001", "name": "npc_test",
             "script": "-", "function": "-", "at": [1.0, 0.0, 2.0], "area": 0, "from": ["{{from}}"],
             "until": ["{{until}}"], "chapters": null, "slots": {{slots}}, "weekdays": "11111", "extra": "00",
             "unread": "", "proven": ["map", "at"], "guessed": ["from", "until", "slots"]}
            """);

    // Quest `id`'s giver, a person on map `map`, or the follower `follower`.
    private void Quest(int id, int map = TownMap, string slots = "[\"asa\"]", string weekdays = "11111",
        string weather = "1111", int? follower = null, string appears = "null") =>
        quests.Add(follower is { } f
            ? $$$"""{"id": {{{id}}}, "giver": {"npc": null, "follower": {{{f}}}, "people": []}}"""
            : $$$"""
                {"id": {{{id}}}, "opens": {"appears": {{{appears}}}, "leaves": null}, "giver": {"npc": 7, "follower": null, "people": [{"map": {{{map}}}, "field": "f_0011_001",
                 "name": "npc_test", "script": "-", "talks": [], "at": [[1.0, 0.0, 2.0]], "slots": {{{slots}}},
                 "weekdays": "{{{weekdays}}}", "weather": "{{{weather}}}"}]}}
                """);

    private WhereNow Where() => new(
        () => PeoplePlacements.Parse($$"""
            {"format": 1, "build": "test", "source": "test", "people": [], "followers": [{{string.Join(",", followers)}}]}
            """),
        () => QuestGivers.Parse($$"""{"format": 1, "quests": [{{string.Join(",", quests)}}]}"""),
        () => date, flag => flagsRead && !flagsUnread.Contains(flag) ? set.Contains(flag) : null,
        map => mapNames.TryGetValue(map, out var name) ? name : null);

    [Fact]
    public void AFollowerPlacedNowIsInTheirMapUnconfirmed()
    {
        Follower(3, TownMap, DaySlots);

        Assert.Equal("In Town now, unconfirmed.", Where().Follower(3));
    }

    [Fact]
    public void AFollowerPlacedAtAnotherTimeSaysWhenAndWhere()
    {
        Follower(3, InnMap, NightSlots);

        Assert.Equal("Not around now; in Inn at night, unconfirmed.", Where().Follower(3));
    }

    [Fact]
    public void AFollowerAtNightIsHereAtNight()
    {
        Follower(3, InnMap, NightSlots);
        date = GameDate.From(10, 0, Night);

        Assert.Equal("In Inn now, unconfirmed.", Where().Follower(3));
    }

    [Fact]
    public void AFollowerWhoseFlagWindowHasPassedIsNotAround()
    {
        Follower(3, TownMap, DaySlots);
        set.Add(0x1171);

        Assert.Equal("Not around now, unconfirmed.", Where().Follower(3));
    }

    [Fact]
    public void TheRecordWhoseFlagsPassIsTheOneSaid()
    {
        Follower(3, TownMap, DaySlots, from: "0x1160", until: "0x1161");
        Follower(3, InnMap, DaySlots);

        Assert.Equal("In Inn now, unconfirmed.", Where().Follower(3));
    }

    [Fact]
    public void UnreadFlagsOrDateSayNothing()
    {
        Follower(3, TownMap, DaySlots);
        flagsRead = false;

        Assert.Null(Where().Follower(3));

        flagsRead = true;
        date = null;

        Assert.Null(Where().Follower(3));
    }

    [Fact]
    public void PlacedOnTwoMapsAtOnceOrOnAnUnnamedMapSaysNothing()
    {
        Follower(3, TownMap, DaySlots);
        Follower(3, InnMap, DaySlots);
        Follower(4, 99, DaySlots);

        Assert.Null(Where().Follower(3));
        Assert.Null(Where().Follower(4));
    }

    [Fact]
    public void AFollowerTheDataDoesNotListSaysNothing() => Assert.Null(Where().Follower(9));

    [Fact]
    public void AQuestGiverIsSaidWithoutUnconfirmed()
    {
        Quest(5);

        Assert.Equal("Giver in Town now.", Where().QuestGiver(5));
    }

    [Fact]
    public void AQuestGiverOnAnotherWeekdaySaysSo()
    {
        Quest(5, map: InnMap, weekdays: "01111");

        Assert.Equal("Giver not around now; in Inn on another day.", Where().QuestGiver(5));
    }

    [Fact]
    public void AGiverWithAnAppearFlagIsUnconfirmed()
    {
        Quest(5, appears: "\"0x19e\"");

        Assert.Equal("Giver in Town now, unconfirmed.", Where().QuestGiver(5));
    }

    [Fact]
    public void ASpotThatCannotBeToldBesideOnePlacedNowSaysNothing()
    {
        Follower(3, TownMap, DaySlots);
        Follower(3, InnMap, DaySlots, from: "0x1172");
        flagsUnread.Add(0x1172);

        Assert.Null(Where().Follower(3));
    }

    [Fact]
    public void LaterSpotsOnMapsOfDifferentNamesSayOnlyWhen()
    {
        Follower(3, TownMap, NightSlots);
        Follower(3, InnMap, NightSlots);

        Assert.Equal("Not around now, only at night, unconfirmed.", Where().Follower(3));
    }

    [Fact]
    public void LaterSpotsAtDifferentTimesSayAnotherTime()
    {
        Follower(3, InnMap, NightSlots);
        Follower(3, InnMap, "[\"yugata\"]");

        Assert.Equal("Not around now; in Inn at another time, unconfirmed.", Where().Follower(3));
    }

    [Fact]
    public void AQuestAFollowerGivesSaysThatFollowersLine()
    {
        Follower(3, TownMap, DaySlots);
        Quest(6, follower: 3);

        Assert.Equal("Giver in Town now, unconfirmed.", Where().QuestGiver(6));
    }

    [Fact]
    public void AGiverWithAnEmptyListOrAWeatherGateSaysNothing()
    {
        Quest(7, slots: "[]");
        Quest(8, weather: "1110");

        Assert.Null(Where().QuestGiver(7));
        Assert.Null(Where().QuestGiver(8));
        Assert.Null(Where().QuestGiver(99));
    }

    [Fact]
    public void TheShippedQuestFileParses()
    {
        var problems = new List<string>();

        var givers = QuestGivers.Shipped(problems.Add);

        Assert.Empty(problems);
        Assert.NotNull(givers.Of(1));
    }
}
