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

    // #2397: the start sets the sneak counter to 2 and registers table numbers 1 and 2; the placement table's row 1 is
    // another field's, row 2 this field's spawn 5; the entry script's Break2 sets 0x2e49 for its enemy.
    [Fact]
    public void AnEntrySectionListsTheEnemiesItsStartRegistersWithTheirSpawnsAndStunFlags()
    {
        var script = Script(
            Fn("pre_fadein_init", ("BitOn", [0x2e62L]), ("CounterSet", [0xebL, 2L]),
                ("DNG_G_EnemySetUp_Sneak", ["Hakken1", "Break1", 1L]), ("DNG_G_EnemySetUp_Sneak", ["Hakken2", "Break2", 2L])),
            Fn("DNG_G_EnemySetUp_Sneak", (StealthSectionScan.Register, [null, null])),
            Fn("DNG_G_D7_5_EN_END", ("BitOff", [0x2e62L]), ("BitOn", [0x3c45L])));
        var entry = Script(Fn("Break2", (StealthSectionEntryScan.Break, [2L, 0x2e49L, 5L])));
        byte[]? Read(string path) => path switch
        {
            Path => script,
            "COMMON/field/source/script/entry/entry_0156_005.cnut" => entry,
            EnemyPlacementTable.Path => Placements((156, 4, 0), (156, 5, 5)),
            _ => null,
        };

        var section = StealthSectionEntryScan.ForField(World(), Read, Source);

        Assert.NotNull(section);
        Assert.Equal(2, section.Count);
        Assert.Equal([new SneakEnemy(1, null, "Break1", null), new SneakEnemy(2, 5, "Break2", 0x2e49)], section.Enemies);
        Assert.Contains("\"count\": 2, \"enemies\": [{\"table\": 1, \"spawn\": null, \"stun\": \"Break1\", \"flag\": null}",
            StealthSectionScan.Write([section]), StringComparison.Ordinal);
    }

    // A placement table of rows from index 1 on, each (field major, minor, spawn), after an empty row 0.
    private static byte[] Placements(params (short Major, short Minor, short Spawn)[] rows)
    {
        var bytes = new byte[0x10 + ((rows.Length + 1) * EnemyPlacementTable.RowSize)];
        "ENMTBL"u8.CopyTo(bytes);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x8), rows.Length + 1);
        for (var i = 0; i < rows.Length; i++)
        {
            var row = bytes.AsSpan(0x10 + ((i + 1) * EnemyPlacementTable.RowSize));
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(row[0x8..], rows[i].Major);
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(row[0xa..], rows[i].Minor);
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(row[0xc..], rows[i].Spawn);
        }
        return bytes;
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
