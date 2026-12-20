namespace Metaphor.Features.Field.Tests;

/// <summary>The stealth sections (#2144, docs/findings/stealth-section-discover-script-static.md): a map's section is
/// under way while its start flags are set and its end flags aren't; the shipped file holds the mine's sneak-past and
/// dungeon 7's three (#2384).</summary>
[Trait("Category", "Unit")]
public sealed class StealthSectionsTests
{
    private const string Json = """
        {"format": 1, "sections": [
          {"field": "f_0151_007", "maps": [145], "starts": "e_1", "ends": ["e_2"], "on": ["0x2a16", "0x3c13"], "off": ["0x2a04", "0x3c14"]}
        ]}
        """;

    private static Func<int, bool?> Set(params int[] flags) => flag => flags.Contains(flag);

    [Fact]
    public void ASectionIsLiveBetweenItsStartAndEndFlagsOnItsOwnMapOnly()
    {
        var sections = StealthSections.Parse(Json);

        Assert.False(sections.Live(145, Set()), "before the start volume");
        Assert.False(sections.Live(145, Set(0x2a16)), "only one start flag");
        Assert.True(sections.Live(145, Set(0x2a16, 0x3c13)));
        Assert.False(sections.Live(145, Set(0x2a16, 0x3c13, 0x3c14)), "past the end volume");
        Assert.False(sections.Live(144, Set(0x2a16, 0x3c13)), "another map");
    }

    [Fact]
    public void AFlagThatCantBeReadDoesntSilenceTheSectionsMap()
    {
        var sections = StealthSections.Parse(Json);

        Assert.True(sections.Live(145, _ => null));
        Assert.False(sections.Live(144, _ => null));
    }

    [Theory]
    [InlineData("""{"sections": [{"maps": [145], "on": ["2a16"], "off": ["0x2a04"]}]}""")]
    [InlineData("""{"sections": [{"maps": [145], "on": [], "off": ["0x2a04"]}]}""")]
    [InlineData("""{"sections": [{"maps": [145], "on": ["0x2a16"]}]}""")]
    [InlineData("""not json""")]
    public void AFileThatBreaksTheSchemaIsRefused(string json) =>
        Assert.Throws<FormatException>(() => StealthSections.Parse(json));

    // The shipped file is the generator's: the mine's sneak-past on map 145 from e_1's flags to e_2's, and nothing on
    // map 144, where the by-ear session placed it.
    [Fact]
    public void TheShippedFileHoldsTheMinesSneakPastOnMap145()
    {
        var problems = new List<string>();
        var sections = StealthSections.Shipped(problems.Add);

        Assert.Empty(problems);
        Assert.True(sections.Live(145, Set(0x2a16, 0x3c13)));
        Assert.False(sections.Live(145, Set(0x2a16, 0x3c13, 0x2a04, 0x3c14)));
        Assert.False(sections.Live(144, Set(0x2a16, 0x3c13)));
    }

    // Dungeon 7 (f_0156) registers its sections on entry or from a talk (#2384): each map's runs while 0x2e62 is set,
    // until its own end flags are; 0x2e62 alone says nothing on the dungeon's other maps.
    [Theory]
    [InlineData(212, 0x2e15, 0x3c42)]
    [InlineData(215, 0x2e3e, 0x3c45)]
    [InlineData(217, 0x2e3d, 0x3c46)]
    public void TheShippedFileHoldsDungeon7sSneakSections(int map, int end, int quest)
    {
        var sections = StealthSections.Shipped(_ => { });

        Assert.False(sections.Live(map, Set()), "before the section starts");
        Assert.True(sections.Live(map, Set(0x2e62)));
        Assert.False(sections.Live(map, Set(0x2e62, end)), "past its end");
        Assert.False(sections.Live(map, Set(0x2e62, quest)), "past its end");
        Assert.False(sections.Live(216, Set(0x2e62)), "a map between them");
    }

    // An area description that calls a map a sneak-past names one of these sections' maps (#2384): map 144's draft
    // said so, but the section is map 145's. Map ids run under 1000.
    [Fact]
    public void OnlyAStealthSectionsMapIsDescribedAsASneakPast()
    {
        var sections = StealthSections.Shipped(_ => { });
        var descriptions = AreaDescriptions.Shipped(_ => { });

        var sneakPasts = Enumerable.Range(0, 1000)
            .Where(map => descriptions.Of(map)?.Contains("sneak-past", StringComparison.OrdinalIgnoreCase) == true)
            .ToList();

        Assert.Contains(145, sneakPasts);
        Assert.All(sneakPasts, map => Assert.True(sections.Live(map, _ => null), $"map {map} has no stealth section"));
    }
}
