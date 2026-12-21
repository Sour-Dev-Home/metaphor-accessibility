using System.Text.Json;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field.Tests;

/// <summary>The area description key (#698): P in free roam says the current map's hand-written description from
/// <c>data/fields/area-descriptions.json</c>, or the place's name when the map has none. Made-up text and maps.</summary>
[Trait("Category", "Unit")]
public sealed class AreaDescriptionsTests
{
    private const int KeyP = 0x50;

    private const string OneMap = """
        { "chapters": [ { "chapter": 1, "maps": [
          { "map": 137, "field": "f_0150_001", "place": "Somewhere", "description": "A wide plaza, an inn to the north." },
          { "map": 151, "field": "f_0150_004", "place": "Elsewhere", "description": "" }
        ] } ] }
        """;

    private readonly AreaField field = new();
    private readonly RecordingAnnouncer announcer = new();
    private readonly HashSet<FieldFeature> on = [FieldFeature.AreaDescription];
    private readonly Dictionary<int, string> places = new() { [137] = "Plaza", [151] = "Main Road" };

    private AreaDescriptionControl Control(AreaDescriptions descriptions) =>
        new(field, announcer, on.Contains, () => KeyP, descriptions,
            map => map is { } id && places.TryGetValue(id, out var name) ? name : null);

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void TheKeySaysTheMapsDescriptionAndIsHidden()
    {
        field.Map = 137;
        var control = Control(AreaDescriptions.Parse(OneMap));

        var handed = control.Keys([KeyP]);
        control.Keys([KeyP]);

        Assert.Equal(["A wide plaza, an inn to the north."], Said());
        Assert.Empty(handed);
    }

    // #1787: the field's hold (LB) with View says it too, once per press, View hidden while held; View alone is the
    // game's, and so is the chord outside free roam.
    [Fact]
    public void LbWithViewSaysTheDescriptionAndHidesView()
    {
        const int lb = 0x0400;
        const int view = 0x0001;
        field.Map = 137;
        var control = new AreaDescriptionControl(
            field, announcer, on.Contains, () => KeyP, AreaDescriptions.Parse(OneMap), _ => null)
        {
            Hold = () => FieldBindings.Default.HoldButtons,
            Button = () => FieldBindings.Default.AreaButton,
        };

        Assert.Equal(view, control.Pad(0, view, made: true));
        control.Pad(0, lb, made: true);
        Assert.Equal(lb, control.Pad(0, lb | view, made: true));
        control.Pad(0, lb | view, made: true);

        Assert.Equal(["A wide plaza, an inn to the north."], Said());

        field.Roaming = false;
        control.Pad(0, lb, made: true);
        Assert.Equal(lb | view, control.Pad(0, lb | view, made: true));
        Assert.Single(Said());
    }

    [Fact]
    public void AMapWithAnEmptyDescriptionFallsBackToThePlaceName()
    {
        field.Map = 151;

        Control(AreaDescriptions.Parse(OneMap)).Keys([KeyP]);

        Assert.Equal(["Main Road"], Said());
    }

    [Fact]
    public void AMapNotInTheFileFallsBackToThePlaceName()
    {
        field.Map = 137;

        Control(AreaDescriptions.Empty).Keys([KeyP]);

        Assert.Equal(["Plaza"], Said());
    }

    [Fact]
    public void AnUnknownMapSaysThePlaceIsNotKnown()
    {
        field.Map = 999;

        Control(AreaDescriptions.Parse(OneMap)).Keys([KeyP]);

        Assert.Equal(["Place not known yet"], Said());
    }

    [Fact]
    public void AnUnreadMapSaysThePlaceIsNotKnown()
    {
        field.Map = null;

        Control(AreaDescriptions.Parse(OneMap)).Keys([KeyP]);

        Assert.Equal(["Place not known yet"], Said());
    }

    [Fact]
    public void TheKeyReachesTheGameWithTheSettingOffOrOutsideFreeRoam()
    {
        field.Map = 137;
        var control = Control(AreaDescriptions.Parse(OneMap));
        on.Clear();
        Assert.Equal([KeyP], control.Keys([KeyP]));
        control.Keys([]);

        on.Add(FieldFeature.AreaDescription);
        field.Roaming = false;
        Assert.Equal([KeyP], control.Keys([KeyP]));
        Assert.Empty(Said());
    }

    [Fact]
    public void ADescriptionOverTheCapIsRefused()
    {
        var atCap = new string('a', AreaDescriptions.MaxLength);
        var overCap = atCap + "a";

        Assert.Equal(atCap, AreaDescriptions.Parse(WithDescription(atCap)).Of(137));
        var refused = Assert.Throws<FormatException>(() => AreaDescriptions.Parse(WithDescription(overCap)));
        Assert.Contains("137", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "chapters": [ { "chapter": 1, "maps": [ { "map": 1, "description": "a" }, { "map": 1, "description": "b" } ] } ] }""")]
    [InlineData("""{ "chapters": [ { "chapter": 1, "maps": [ { "map": 1, "description": 5 } ] } ] }""")]
    [InlineData("""{ "chapters": [ { "chapter": 1, "maps": [ { "map": -1, "description": "a" } ] } ] }""")]
    [InlineData("""{ "chapters": [ { "chapter": 1, "maps": [ { "map": 1, "description": "a", "extra": 1 } ] } ] }""")]
    [InlineData("""{ "chapters": [ { "maps": [] } ] }""")]
    [InlineData("""{ "chapters": [ { "chapter": 1, "maps": [] }, { "chapter": 1, "maps": [] } ] }""")]
    [InlineData("""{ "maps": [] }""")]
    [InlineData("""{ "chapters": [ { "chapter": 1, "maps": [ { "map": 1, "description": "a", "draft": "yes" } ] } ] }""")]
    public void AFileBreakingTheSchemaIsRefused(string json) =>
        Assert.Throws<FormatException>(() => AreaDescriptions.Parse(json));

    // A row marked draft was written from the map data, not from play, and waits for a correction by ear; P says it
    // the same way, and a row without the mark isn't a draft.
    [Fact]
    public void ADraftRowIsMarkedAndStillSaid()
    {
        var descriptions = AreaDescriptions.Parse("""
            { "chapters": [ { "chapter": 1, "maps": [
              { "map": 137, "description": "A wide desert.", "draft": true },
              { "map": 151, "description": "A long road.", "draft": false },
              { "map": 1, "description": "A street." }
            ] } ] }
            """);

        Assert.True(descriptions.IsDraft(137));
        Assert.False(descriptions.IsDraft(151));
        Assert.False(descriptions.IsDraft(1));
        Assert.False(descriptions.IsDraft(999));
        Assert.Equal("A wide desert.", descriptions.Of(137));
    }

    // Side content (side dungeons, the ferry) belongs to no chapter: the "side" list is read like a chapter's rows, so
    // "where am I" finds them, and its map ids count with the chapters' for the once-only rule.
    [Fact]
    public void ASideRowIsReadLikeAChapterRow()
    {
        var descriptions = AreaDescriptions.Parse("""
            { "chapters": [ { "chapter": 1, "maps": [ { "map": 137, "description": "A wide desert." } ] } ],
              "side": [ { "map": 245, "description": "A small clearing.", "draft": true } ] }
            """);

        Assert.Equal("A small clearing.", descriptions.Of(245));
        Assert.True(descriptions.IsDraft(245));
        Assert.Equal("A wide desert.", descriptions.Of(137));
        Assert.Equal([137, 245], descriptions.Maps);
    }

    [Theory]
    [InlineData("""{ "chapters": [ { "chapter": 1, "maps": [ { "map": 1, "description": "a" } ] } ], "side": [ { "map": 1, "description": "b" } ] }""")]
    [InlineData("""{ "chapters": [], "side": [ { "map": 1, "description": 5 } ] }""")]
    [InlineData("""{ "chapters": [], "side": { "maps": [] } }""")]
    [InlineData("""{ "chapters": [], "side": [ { "map": 1, "description": "a", "extra": 1 } ] }""")]
    public void ABadSideListIsRefused(string json) =>
        Assert.Throws<FormatException>(() => AreaDescriptions.Parse(json));

    [Fact]
    public void ASideMapIsInNoChapter()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "fields", "area-descriptions.json")));
        var inChapters = file.RootElement.GetProperty("chapters").EnumerateArray()
            .SelectMany(c => c.GetProperty("maps").EnumerateArray()).Select(m => m.GetProperty("map").GetInt32()).ToHashSet();
        var side = file.RootElement.GetProperty("side").EnumerateArray().Select(m => m.GetProperty("map").GetInt32()).ToList();

        Assert.Equal(49, side.Count);
        Assert.DoesNotContain(side, inChapters.Contains);
        Assert.DoesNotContain(file.RootElement.GetProperty("chapters").EnumerateArray(),
            c => c.GetProperty("chapter").GetInt32() == 12);
    }

    // Chapter 1's maps with a description: the ten up to the first boss (#698), then the camp, the trail, the mine
    // (maps 139 to 147) and the rest area (#546). The first boss's roads, 148 and 149 and the shops are not described.
    private static readonly int[] ChapterOneMaps =
        [1, 2, 3, 26, 58, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 150, 151, 374, 389, 499];

    // Chapter 3's new maps (#2229, docs/findings/chapter3-story-steps-static.md): the second town's square, market and
    // gate, its tavern and guest room, and the runner's corridor and deck.
    private static readonly int[] ChapterThreeMaps = [5, 6, 29, 114, 118, 152, 452];

    // Chapter 4's new maps (#2230, docs/findings/chapter4-story-steps-static.md): the road to the waterway, the
    // sandworm's floors on its path and the waterway's first two.
    private static readonly int[] ChapterFourMaps = [7, 177, 181, 182, 183, 184, 192, 193];

    // Chapter 5's new maps (#2231, docs/findings/chapter5-story-steps-static.md): the waterway's floors past map 184,
    // with map 186, the Old Waterway's second floor that no read script loads, so its report lines count in chapter 5.
    private static readonly int[] ChapterFiveMaps = [185, 186, 187, 188, 189];

    // Chapter 6's new maps (#2232, docs/findings/chapter6-story-steps-static.md): Brilhaven's Seabreeze Street, Merchants'
    // Bazaar and Angler's Inn Square, the Spider's Den, and the warship's harbour and first hallway.
    private static readonly int[] ChapterSixMaps = [8, 9, 10, 34, 211, 225];

    // Chapter 7's new maps (#2233, docs/findings/chapter7-story-steps-static.md): the warship's floors past its first
    // hallway, Brilhaven's tavern and the village the runner reaches. Map 224, a second hull no read script loads, stays
    // out; so does map 203, the next dungeon's entrance, whose floors are chapter 8's.
    private static readonly int[] ChapterSevenMaps = [12, 35, 212, 213, 214, 215, 216, 217, 218, 219, 220, 221, 222, 223, 232];

    // Chapter 8's new maps (#2234, docs/findings/chapter8-story-steps-static.md): the temple's entrance and its floors on
    // the chapter's path, the village's two inns, the mountain town's four maps and its tavern, and the theatre's three
    // floors. Map 196, a temple floor with no arrival that no read script loads, stays out.
    private static readonly int[] ChapterEightMaps = [14, 15, 16, 17, 43, 44, 49, 50, 194, 197, 198, 199, 200, 203, 204, 205,
        206, 207, 208, 209, 210];

    // Chapter 9's new maps (#2235, docs/findings/chapter9-story-steps-static.md): the forest's six maps, from its trail
    // to the hall at its end.
    private static readonly int[] ChapterNineMaps = [18, 19, 226, 227, 228, 229];

    // Chapter 10's new maps (#2236, docs/findings/chapter10-story-steps-static.md): the capital's dungeon,
    // f_0161_001 to _008 and _010.
    private static readonly int[] ChapterTenMaps = [565, 566, 567, 568, 569, 570, 571, 572, 574];

    // Chapter 11's new maps (#2237, docs/findings/chapter11-story-steps-static.md): the last dungeon, f_0162_001 to _010.
    private static readonly int[] ChapterElevenMaps = [577, 578, 579, 580, 581, 582, 583, 584, 585, 586];

    // The 47 released side-dungeon maps (#2423, docs/findings/optional-side-dungeons-static.md): the 17 entrances, the 12
    // floors with a boss door and the floors without one, and the end rooms. Map ids only.
    private static readonly int[] SideDungeonMaps =
    [
        245, 246, 248, 254, 255, 269, 270, 272, 273, 284, 285, 286, 293, 294, 295, 302, 303, 304, 308, 309, 310, 311, 312,
        313, 314, 315, 316, 317, 318, 319, 329, 330, 331, 332, 333, 334, 344, 345, 346, 359, 360, 361, 362, 363, 371, 372,
        373,
    ];

    // The two maps the ferry's ride reaches (#2440), released with it and not side dungeons.
    private static readonly int[] FerryMaps = [11, 42];

    [Fact]
    public void EverySideDungeonMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.Equal(47, SideDungeonMaps.Distinct().Count());
        Assert.All(SideDungeonMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryFerryMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(FerryMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterElevenMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterElevenMaps,
            map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterTenMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterTenMaps,
            map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterNineMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterNineMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterEightMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterEightMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterSevenMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterSevenMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterSixMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterSixMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterFiveMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterFiveMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterFourMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterFourMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterThreeMapListedHasADraftDescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterThreeMaps, map => Assert.True(!string.IsNullOrWhiteSpace(shipped.Of(map)) && shipped.IsDraft(map)));
    }

    [Fact]
    public void EveryChapterOneMapListedHasADescription()
    {
        var shipped = AreaDescriptions.Shipped(_ => { });

        Assert.All(ChapterOneMaps, map => Assert.False(string.IsNullOrWhiteSpace(shipped.Of(map))));
    }

    [Fact]
    public void TheShippedFileLoadsWithinTheCapAndListsTheChaptersMaps()
    {
        var problems = new List<string>();

        var shipped = AreaDescriptions.Shipped(problems.Add);

        Assert.Empty(problems);
        Assert.Equal(ChapterOneMaps.Concat(ChapterThreeMaps).Concat(ChapterFourMaps).Concat(ChapterFiveMaps).Concat(ChapterSixMaps)
            .Concat(ChapterSevenMaps).Concat(ChapterEightMaps).Concat(ChapterNineMaps).Concat(ChapterTenMaps)
            .Concat(ChapterElevenMaps).Concat(SideDungeonMaps).Concat(FerryMaps).Order(),
            shipped.Maps.Order());
    }

    private static string WithDescription(string text) =>
        $$"""{ "chapters": [ { "chapter": 1, "maps": [ { "map": 137, "description": "{{text}}" } ] } ] }""";

    private sealed class AreaField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public int? Map { get; set; }

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => Map;

        public FieldPose? ReadPose() => null;
    }
}
