using System.Buffers.Binary;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests;

/// <summary>The skill tables (#692 (b)) give a skill's cost by its name label's hash, in the layout of
/// docs/findings/skill-cost-from-skill-tables.md. Made-up labels and costs only.</summary>
[Trait("Category", "Unit")]
public sealed class SkillCostsTests
{
    /// <summary>A skill table: each id's name label, null for a record with no name (zeros).</summary>
    public static byte[] Skills(params string?[] labels)
    {
        var bytes = new byte[labels.Length * SkillCosts.SkillRecordSize];
        for (var id = 0; id < labels.Length; id++)
        {
            if (labels[id] is { } label)
            {
                Convert.FromHexString(MessageLibrary.LabelHash(label)).CopyTo(bytes, id * SkillCosts.SkillRecordSize + 2);
            }
        }
        return bytes;
    }

    /// <summary>A cost table: each id's cost type, percent, flat amount and turn icons.</summary>
    public static byte[] Costs(params (int Type, int Percent, int Value, int Icons)[] records)
    {
        var bytes = new byte[records.Length * SkillCosts.CostRecordSize];
        for (var id = 0; id < records.Length; id++)
        {
            var record = bytes.AsSpan(id * SkillCosts.CostRecordSize, SkillCosts.CostRecordSize);
            record[5] = (byte)records[id].Type;
            BinaryPrimitives.WriteUInt16LittleEndian(record[6..], (ushort)records[id].Percent);
            BinaryPrimitives.WriteUInt16LittleEndian(record[8..], (ushort)records[id].Value);
            BinaryPrimitives.WriteUInt16LittleEndian(record[0xA..], (ushort)records[id].Icons);
        }
        return bytes;
    }

    private static string Hash(string label) => MessageLibrary.LabelHash(label);

    [Fact]
    public void AnMpSkillAndAnHpSkillHaveTheirTablesCosts()
    {
        var costs = SkillCosts.Parse(
            Skills(null, "SkillName_Spark_01", "SkillName_Cleave_01"),
            Costs((0, 0, 0, 0), (SkillCost.Mp, 0, 4, 1), (SkillCost.Hp, 15, 0, 2)));

        Assert.NotNull(costs);
        Assert.Equal(new SkillCost(1, SkillCost.Mp, 0, 4, 1), costs.CostOf(Hash("SkillName_Spark_01")));
        Assert.Equal(new SkillCost(2, SkillCost.Hp, 15, 0, 2), costs.CostOf(Hash("SkillName_Cleave_01").ToLowerInvariant()));
        Assert.Null(costs.CostOf(Hash("SkillName_Unknown")));
    }

    [Fact]
    public void ASharedNameTakesTheRecordWithACost()
    {
        // An enemy's copy of the skill, free, before and after the player's.
        var costs = SkillCosts.Parse(
            Skills("SkillName_Gust_01", "SkillName_Gust_01", "SkillName_Gust_01"),
            Costs((0, 0, 0, 0), (SkillCost.Mp, 0, 6, 0), (SkillCost.Mp, 0, 0, 0)));

        Assert.Equal(6, costs!.CostOf(Hash("SkillName_Gust_01"))!.Value);
    }

    [Fact]
    public void ASharedNameWithTwoDifferentCostsHasNone()
    {
        var costs = SkillCosts.Parse(
            Skills("SkillName_Gust_01", "SkillName_Gust_01"),
            Costs((SkillCost.Mp, 0, 6, 0), (SkillCost.Mp, 0, 8, 0)));

        Assert.Null(costs!.CostOf(Hash("SkillName_Gust_01")));
    }

    [Fact]
    public void ASkillPastTheCostTableHasNone()
    {
        var costs = SkillCosts.Parse(Skills("SkillName_Spark_01", "SkillName_Passive_01"), Costs((SkillCost.Mp, 0, 4, 0)));

        Assert.Null(costs!.CostOf(Hash("SkillName_Passive_01")));
        Assert.Equal(2, costs.Skills);
        Assert.Equal(1, costs.CostRecords);
    }

    // #1486: +0xC is 1 for a skill on every target, 0 for one on a single target
    // (docs/findings/skill-target-count-from-skill-table.md); other values, or a shared name whose records disagree, are
    // unknown.
    [Fact]
    public void ASkillsTargetCountSaysWhetherItTakesEveryTarget()
    {
        var table = Costs((0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0), (0, 0, 0, 0));
        byte[] counts = [1, 0, 3, 1, 0, 1];
        for (var id = 0; id < counts.Length; id++)
        {
            table[id * SkillCosts.CostRecordSize + 0xC] = counts[id];
        }
        var costs = SkillCosts.Parse(
            Skills("SkillName_Slam_02", "SkillName_Fist_01", "SkillName_Odd_01", "SkillName_Pair_01",
                "SkillName_Pair_01", "SkillName_Twin_01", "SkillName_Past_01"),
            table);

        Assert.True(costs!.TargetsAll(Hash("SkillName_Slam_02")));
        Assert.False(costs.TargetsAll(Hash("SkillName_Fist_01").ToLowerInvariant()));
        Assert.Null(costs.TargetsAll(Hash("SkillName_Odd_01")));
        Assert.Null(costs.TargetsAll(Hash("SkillName_Pair_01")));
        Assert.True(costs.TargetsAll(Hash("SkillName_Twin_01")));
        Assert.Null(costs.TargetsAll(Hash("SkillName_Past_01")));
        Assert.Null(costs.TargetsAll(Hash("SkillName_Unknown")));
    }

    // #159: +0x2 bit 0 is "usable outside battle", the bit the camp Skill list's row check 0xf31f80 reads
    // (docs/findings/skill-usable-outside-battle-static.md). A shared name takes its records with a cost, as the cost
    // does; records that still disagree, or none, are unknown.
    [Fact]
    public void ASkillsUsableInByteSaysWhetherItCanBeUsedOutsideBattle()
    {
        var table = Costs((SkillCost.Mp, 0, 4, 0), (SkillCost.Mp, 0, 3, 0), (SkillCost.Mp, 0, 5, 0), (0, 0, 0, 0),
            (SkillCost.Mp, 0, 6, 0), (SkillCost.Mp, 0, 7, 0));
        byte[] usableIn = [0x2, 0x3, 0x3, 0x2, 0x1, 0x2];
        for (var id = 0; id < usableIn.Length; id++)
        {
            table[id * SkillCosts.CostRecordSize + 0x2] = usableIn[id];
        }
        var costs = SkillCosts.Parse(
            Skills("SkillName_Spark_01", "SkillName_Mend_01", "SkillName_Mend_02", "SkillName_Mend_02",
                "SkillName_Pair_01", "SkillName_Pair_01", "SkillName_Past_01"),
            table);

        Assert.False(costs!.UsableOutsideBattle(Hash("SkillName_Spark_01")));
        Assert.True(costs.UsableOutsideBattle(Hash("SkillName_Mend_01").ToLowerInvariant()));
        // The free enemy copy's 0x2 loses to the player's record with a cost.
        Assert.True(costs.UsableOutsideBattle(Hash("SkillName_Mend_02")));
        Assert.Null(costs.UsableOutsideBattle(Hash("SkillName_Pair_01")));
        Assert.Null(costs.UsableOutsideBattle(Hash("SkillName_Past_01")));
        Assert.Null(costs.UsableOutsideBattle(Hash("SkillName_Unknown")));
    }

    // #159: Skill.TBL's byte +0x1 is 1 for a passive.
    [Fact]
    public void ASkillWhoseKindByteIsOneIsAPassive()
    {
        var skills = Skills("SkillName_Spark_01", "SkillName_Passive_01", "SkillName_Pair_01", "SkillName_Pair_01");
        skills[1 * SkillCosts.SkillRecordSize + 1] = 1;
        skills[3 * SkillCosts.SkillRecordSize + 1] = 1;
        var costs = SkillCosts.Parse(skills, Costs((0, 0, 0, 0), (0, 0, 0, 0)));

        Assert.False(costs!.Passive(Hash("SkillName_Spark_01")));
        Assert.True(costs.Passive(Hash("SkillName_Passive_01").ToLowerInvariant()));
        Assert.Null(costs.Passive(Hash("SkillName_Pair_01")));
        Assert.Null(costs.Passive(Hash("SkillName_Unknown")));
    }

    // #159: 0x3835e0 refuses an MP skill whose cost passes the unit's MP, with 0xfe.
    [Theory]
    [InlineData(8, 8, 0, false)]
    [InlineData(8, 7, 0, true)]
    [InlineData(8, 4, 0x4000000, false)]
    [InlineData(8, 3, 0x4000000, true)]
    [InlineData(8, 2, 0x2000000, false)]
    [InlineData(8, 1, 0x2000000, true)]
    [InlineData(8, 0, 0x1000000, false)]
    [InlineData(1, 0, 0x2000000, true)]
    public void AnMpSkillIsOutOfMpWhenItsCostPassesTheMpNow(int cost, int mp, int unitFlags, bool refused)
    {
        Assert.Equal(refused, new SkillCost(1, SkillCost.Mp, 0, cost, 0).OutOfMp(mp, unitFlags));
    }

    [Fact]
    public void OnlyAFlatMpCostCanBeOutOfMp()
    {
        Assert.False(new SkillCost(1, SkillCost.Hp, 0, 8, 0).OutOfMp(0, 0));
        Assert.False(new SkillCost(1, SkillCost.Mp, 0, 0, 0).OutOfMp(0, 0));
        // Bit 4 of the record's byte +0x0 makes the cost a percent of max MP, which isn't known here.
        Assert.False(new SkillCost(1, SkillCost.Mp, 10, 0, 0, Mode: 0x10).OutOfMp(0, 0));
        Assert.True(new SkillCost(1, SkillCost.Mp, 5, 3, 0).OutOfMp(7, 0));
    }

    [Fact]
    public void ARefusalCodeSaysItsReason()
    {
        Assert.Equal("not enough HP", SkillCost.RefusalOf(SkillCost.RefusedHp));
        Assert.Equal("not enough MP", SkillCost.RefusalOf(SkillCost.RefusedMp));
        Assert.Equal("not enough money", SkillCost.RefusalOf(SkillCost.RefusedMoney));
        Assert.Null(SkillCost.RefusalOf(0xfa));
    }

    [Fact]
    public void TheCostRecordKeepsItsModeByte()
    {
        var table = Costs((SkillCost.Mp, 10, 0, 0));
        table[0] = 0x10;
        var costs = SkillCosts.Parse(Skills("SkillName_Spark_01"), table);

        Assert.Equal(0x10, costs!.CostOf(Hash("SkillName_Spark_01"))!.Mode);
    }

    // #954: a move banner names its skill by id, and the record's name hash finds the name.
    [Fact]
    public void EachSkillIdGivesItsNameLabelsHash()
    {
        var costs = SkillCosts.Parse(Skills("SkillName_Spark_01", "SkillName_Passive_01"), Costs((SkillCost.Mp, 0, 4, 0)));

        Assert.Equal(Hash("SkillName_Passive_01"), costs!.LabelHashOf(1), ignoreCase: true);
        Assert.Null(costs.LabelHashOf(2));
        Assert.Null(costs.LabelHashOf(-1));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    public void ADamagedTableGivesNoCosts(int skillExtra, int costExtra)
    {
        var skills = Skills("SkillName_Spark_01");
        var table = Costs((SkillCost.Mp, 0, 4, 0));

        Assert.Null(SkillCosts.Parse(
            skills.AsSpan(0, skills.Length).ToArray().Concat(new byte[skillExtra]).ToArray(),
            costExtra < 0 ? [] : table.Concat(new byte[costExtra]).ToArray()));
    }

    [Fact]
    public async Task TheSourceReadsBothTablesFromTheArchiveWhenStarted()
    {
        List<string> lines = [];
        var skills = Skills(null, "SkillName_Spark_01");
        var table = Costs((0, 0, 0, 0), (SkillCost.Mp, 0, 4, 1));
        var source = new SkillCostSource(
            () => CpkArchiveTests.Archive(
                ("COMMON/battle/table", "Skill.TBL", skills, skills.Length),
                ("COMMON/battle/table", "SkillNormal.TBL", table, table.Length)),
            lines.Add);

        Assert.Null(source.CostOf(Hash("SkillName_Spark_01")));
        await source.Start();

        Assert.True(source.Loaded);
        Assert.Equal(4, source.CostOf(Hash("SkillName_Spark_01"))!.Value);
        Assert.StartsWith("skill costs: 2 skills, 2 cost records, 1 names with a cost", Assert.Single(lines),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSourceSaysWhenATableIsMissing()
    {
        List<string> lines = [];
        var skills = Skills("SkillName_Spark_01");
        var source = new SkillCostSource(
            () => CpkArchiveTests.Archive(("COMMON/battle/table", "Skill.TBL", skills, skills.Length)), lines.Add);

        await source.Start();

        Assert.False(source.Loaded);
        Assert.Equal("skill costs: Skill.TBL Read, SkillNormal.TBL NotFound", Assert.Single(lines));
        Assert.True(source.Start().IsCompleted);
    }
}
