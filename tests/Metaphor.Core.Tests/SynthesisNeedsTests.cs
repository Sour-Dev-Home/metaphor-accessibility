using System.Buffers.Binary;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests;

/// <summary>The Synthesis table (#1104) gives each Synthesis skill's partner needs by archetype line, in the layout of
/// docs/findings/synthesis-partners-from-synthesis-table.md. Made-up skills and lines only.</summary>
[Trait("Category", "Unit")]
public sealed class SynthesisNeedsTests
{
    /// <summary>A Synthesis table: each record's skill id and its three slots' specific archetype and line mask.</summary>
    public static byte[] Table(params (int Skill, (int Archetype, uint Lines)[] Slots)[] records)
    {
        var bytes = new byte[records.Length * SynthesisNeeds.RecordSize];
        for (var index = 0; index < records.Length; index++)
        {
            var record = bytes.AsSpan(index * SynthesisNeeds.RecordSize, SynthesisNeeds.RecordSize);
            BinaryPrimitives.WriteUInt16LittleEndian(record, (ushort)records[index].Skill);
            for (var slot = 0; slot < records[index].Slots.Length; slot++)
            {
                var (archetype, lines) = records[index].Slots[slot];
                BinaryPrimitives.WriteUInt16LittleEndian(record[(0x48 + slot * 8)..], (ushort)archetype);
                BinaryPrimitives.WriteUInt32LittleEndian(record[(0x4c + slot * 8)..], lines);
            }
        }
        return bytes;
    }

    private static uint Lines(params int[] lines) => lines.Aggregate(0u, (mask, line) => mask | 1u << line);

    [Fact]
    public void EachSlotIsAPartnerFromItsLines()
    {
        var needs = SynthesisNeeds.Parse(Table(
            (20, [(0, Lines(1, 2, 6))]),
            (21, [(0, Lines(4, 6, 10)), (0, Lines(2, 13, 15))])))!;

        Assert.Equal("1,2,6", Assert.Single(needs.Of(20)).ToString());
        Assert.Equal("4,6,10 + 2,13,15", Assert.Single(needs.Of(21)).ToString());
        Assert.Empty(needs.Of(22));
        Assert.Equal(2, needs.Records);
    }

    [Fact]
    public void ASkillsRecordsGiveEachDistinctNeedOnceInTableOrder()
    {
        var needs = SynthesisNeeds.Parse(Table(
            (30, [(0, Lines(3, 8)), (0, Lines(5))]),
            (30, [(0, Lines(3, 8)), (0, Lines(5))]),
            (30, [(0, Lines(3, 8))])))!;

        Assert.Equal(["3,8 + 5", "3,8"], needs.Of(30).Select(need => need.ToString()));
    }

    [Fact]
    public void ASpecificArchetypeTheAllRoyalSynthesisAndEmptyRecordsAreLeftOut()
    {
        var records = Enumerable.Range(0, SynthesisNeeds.AllRoyalId)
            .Select(index => (Skill: 0, Slots: Array.Empty<(int, uint)>())).ToArray();
        records[0] = (40, [(12, 0), (0, Lines(1))]);
        records[1] = (41, []);
        records[SynthesisNeeds.AllRoyalId - 1] = (42, [(0, Lines(2))]);

        var needs = SynthesisNeeds.Parse(Table(records))!;

        Assert.Empty(needs.Of(40));
        Assert.Empty(needs.Of(41));
        Assert.Empty(needs.Of(42));
        Assert.Equal(0, needs.Records);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ATableThatIsntWholeRecordsGivesNone(int extra) =>
        Assert.Null(SynthesisNeeds.Parse(new byte[extra == 0 ? 0 : SynthesisNeeds.RecordSize + extra]));

    [Fact]
    public async Task TheSkillSourceReadsTheSynthesisTableBesideTheCostsAndFindsItByName()
    {
        List<string> lines = [];
        var skills = SkillCostsTests.Skills(null, "SkillName_Pair_01", "SkillName_Pair_01");
        var costs = SkillCostsTests.Costs((0, 0, 0, 0), (SkillCost.Hp, 10, 0, 2), (0, 0, 0, 0));
        var table = Table((1, [(0, Lines(1, 2))]), (2, [(0, Lines(4))]));
        var source = new SkillCostSource(
            () => CpkArchiveTests.Archive(
                ("COMMON/battle/table", "Skill.TBL", skills, skills.Length),
                ("COMMON/battle/table", "SkillNormal.TBL", costs, costs.Length),
                ("COMMON/battle/table", "Synthesis.TBL", table, table.Length)),
            lines.Add);

        Assert.Empty(source.NeedsOf(MessageLibrary.LabelHash("SkillName_Pair_01")));
        await source.Start();

        Assert.Equal(["1,2", "4"],
            source.NeedsOf(MessageLibrary.LabelHash("SkillName_Pair_01")).Select(need => need.ToString()));
        Assert.Empty(source.NeedsOf(MessageLibrary.LabelHash("SkillName_Other_01")));
        Assert.Contains(", 2 syntheses ", Assert.Single(lines), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutTheSynthesisTableTheCostsStillLoad()
    {
        List<string> lines = [];
        var skills = SkillCostsTests.Skills("SkillName_Pair_01");
        var costs = SkillCostsTests.Costs((SkillCost.Mp, 0, 4, 1));
        var source = new SkillCostSource(
            () => CpkArchiveTests.Archive(
                ("COMMON/battle/table", "Skill.TBL", skills, skills.Length),
                ("COMMON/battle/table", "SkillNormal.TBL", costs, costs.Length)),
            lines.Add);

        await source.Start();

        Assert.True(source.Loaded);
        Assert.Empty(source.NeedsOf(MessageLibrary.LabelHash("SkillName_Pair_01")));
        Assert.Contains(", Synthesis.TBL NotFound ", Assert.Single(lines), StringComparison.Ordinal);
    }
}
