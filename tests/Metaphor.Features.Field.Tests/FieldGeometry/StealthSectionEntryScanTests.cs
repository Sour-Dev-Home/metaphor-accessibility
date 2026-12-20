using System.Text.Json;
using Metaphor.FieldGeometry;
using static Metaphor.Features.Field.Tests.FieldGeometry.DungeonMechanismsTests;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The stealth sections registered on entry or from a talk (#2384,
/// docs/findings/stealth-section-discover-script-static.md): the start must still reach the registration through the
/// shared helpers; the flag it sets and the end clears opens the window, and the flags only the end sets close it.
/// Made-up scripts and world model entries only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class StealthSectionEntryScanTests
{
    private const string Path = "COMMON/field/source/script/init/fini_0156_005.cnut";

    private static readonly StealthEntrySource[] Source =
        [new("f_0156_005", "init/fini_0156_005", "pre_fadein_init", "DNG_G_D7_5_EN_END")];

    private static JsonElement World(string field = "f_0156_005") =>
        JsonDocument.Parse($"{{\"field\": \"{field}\", \"maps\": [215], \"volumes\": []}}").RootElement;

    // Map 215's shape: the entry scene sets 0x2e62 and registers through DNG_G_EnemySetUp_Sneak; the end clears
    // 0x2e62 and sets its own two flags and 0x2906, which the script's init sets too.
    private static byte[] Dungeon7(bool registers = true) => Script(
        Fn("pre_fadein_init", ("BitOn", [0x2e62L]), ("DNG_G_EnemySetUp_Sneak", ["Hakken1", "Break1", 0x528L])),
        Fn("DNG_G_EnemySetUp_Sneak", (registers ? StealthSectionScan.Register : "FldEnemySetTargetActive", [null, null])),
        Fn("init", ("BitOn", [0x2906L])),
        Fn("DNG_G_D7_5_EN_END", ("BitOff", [0x2e62L]), ("BitOn", [0x2906L]), ("BitOn", [0x2e3eL]), ("BitOn", [0x3c45L])));

    [Fact]
    public void AnEntrySectionRunsFromTheFlagItsStartSetsToTheFlagsOnlyItsEndSets()
    {
        var section = StealthSectionEntryScan.ForField(World(), p => p == Path ? Dungeon7() : null, Source);

        Assert.NotNull(section);
        Assert.Equal([215], section.Maps);
        Assert.Equal("init/fini_0156_005 pre_fadein_init", section.Starts);
        Assert.Equal(["DNG_G_D7_5_EN_END"], section.Ends);
        Assert.Equal([0x2e62], section.On);
        Assert.Equal([0x2e3e, 0x3c45], section.Off);
    }

    [Fact]
    public void AStartThatNoLongerRegistersGivesNoSection() =>
        Assert.Null(StealthSectionEntryScan.ForField(World(), p => p == Path ? Dungeon7(registers: false) : null, Source));

    [Fact]
    public void AFieldWithoutASourceHasNoEntrySection() =>
        Assert.Null(StealthSectionEntryScan.ForField(World("f_0156_004"), _ => Dungeon7(), Source));

    // Map 212's start is an NPC's talk, two calls above the registration; of the flags it sets, only the one the end
    // clears opens the window.
    [Fact]
    public void TheStartMayReachTheRegistrationTwoCallsDown()
    {
        var script = Script(
            Fn("talk01", ("DNG_G_D7_NPC_TALKEDEVENT", [0x2e43L])),
            Fn("DNG_G_D7_NPC_TALKEDEVENT", ("BitOn", [0x2e43L]), ("BitOn", [0x3c41L]), ("BitOn", [0x2e62L]), ("DNG_G_EnemySetUp_Sneak", ["Hakken1", "Break1", 0x521L])),
            Fn("DNG_G_EnemySetUp_Sneak", (StealthSectionScan.Register, [null, null])),
            Fn("DNG_G_D7_2_EN_END", ("BitOff", [0x2e62L]), ("BitOn", [0x2e15L])));
        StealthEntrySource[] source = [new("f_0156_002", "npc/npc_D07_02_01_2", "talk01", "DNG_G_D7_2_EN_END")];

        var section = StealthSectionEntryScan.ForField(World("f_0156_002"), _ => script, source);

        Assert.NotNull(section);
        Assert.Equal([0x2e62], section.On);
        Assert.Equal([0x2e15], section.Off);
    }

    // Before #2384 the generator read trigger volumes only, so dungeon 7's sections were missing.
    [Fact]
    public void TheGeneratorAddsDungeon7sSectionsToTheVolumeOnes()
    {
        var sources = StealthSectionEntryScan.Sources.Select(s => s.Field).ToList();

        Assert.Equal(["f_0156_002", "f_0156_005", "f_0156_007"], sources);
        var built = StealthSectionScan.Build(
            [World()], p => p == "COMMON/field/source/script/init/fini_0156_005.cnut" ? Dungeon7() : null);
        Assert.Equal("f_0156_005", Assert.Single(built).Field);
    }
}
