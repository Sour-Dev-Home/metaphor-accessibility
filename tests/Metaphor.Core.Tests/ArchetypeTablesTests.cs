using System.Buffers.Binary;
using Metaphor.Core.Battle;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests;

/// <summary><c>ClassAffinity.TBL</c> and <c>ACADEMIA.bin</c> (#160, #933) in the layouts of
/// docs/findings/archetype-affinities-and-study-prerequisites-tables.md; made-up rows.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeTablesTests
{
    // Three affinity rows: 0 plain, 1 weak to Fire and resisting Wind (as the Seeker's row is), 2 plain; one byte more.
    private static byte[] Affinities()
    {
        var bytes = new byte[(3 * ArchetypeTables.AffinityRow) + 1];
        for (var at = 0; at + 1 < bytes.Length; at += 2)
        {
            bytes[at] = 20;
        }
        var seeker = ArchetypeTables.AffinityRow;
        bytes[seeker + (2 * (int)AffinityElement.Fire)] = 30;
        bytes[seeker + (2 * (int)AffinityElement.Fire) + 1] = (byte)AffinityFlags.Weak;
        bytes[seeker + (2 * (int)AffinityElement.Wind) + 1] = (byte)AffinityFlags.Resist;
        return bytes;
    }

    // Record 0 empty, then class 1 with no prerequisite and class 7 needing class 5 at rank 20 and class 31 at 10.
    private static byte[] Study(int? count = null)
    {
        var bytes = new byte[0x10 + (3 * ArchetypeTables.StudyRecord)];
        "ACADEM"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x8), count ?? 3);
        var first = 0x10 + ArchetypeTables.StudyRecord;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(first), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(first + 0x10), 500);
        var warlock = first + ArchetypeTables.StudyRecord;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(warlock), 7);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(warlock + 0x4), 5);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(warlock + 0x6), 20);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(warlock + 0x8), 31);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(warlock + 0xa), 10);
        return bytes;
    }

    [Fact]
    public void AClassIdsRowIsItsAffinities()
    {
        var tables = ArchetypeTables.Parse(Affinities(), Study())!;

        var seeker = tables.Affinities(1)!;
        Assert.Equal(19, seeker.Count);
        Assert.Equal(new AffinityEntry(30, AffinityFlags.Weak), seeker[(int)AffinityElement.Fire]);
        Assert.Equal(AffinityFlags.Resist, seeker[(int)AffinityElement.Wind].Flags);
        Assert.Equal(AffinityFlags.None, tables.Affinities(2)![(int)AffinityElement.Fire].Flags);
    }

    [Fact]
    public void RowZeroAndRowsPastTheTableAreUnknown()
    {
        var tables = ArchetypeTables.Parse(Affinities(), Study())!;

        Assert.Null(tables.Affinities(0));
        Assert.Null(tables.Affinities(3));
    }

    [Fact]
    public void EachPrerequisiteGivesTheRankItNeeds()
    {
        var tables = ArchetypeTables.Parse(Affinities(), Study())!;

        Assert.Equal(20, tables.NeededRank(7, 5));
        Assert.Equal(10, tables.NeededRank(7, 31));
        Assert.Null(tables.NeededRank(7, 1));
        Assert.Null(tables.NeededRank(1, 5));
        Assert.Null(tables.NeededRank(40, 5));
    }

    // #933 by ear: the details named no archetype for Magic Knight (Knight rank 20 and Mage rank 10), since only the
    // ones the tree fetched were said; the record lists them all.
    [Fact]
    public void EachStudyRecordListsEveryArchetypeItNeedsInOrder()
    {
        var tables = ArchetypeTables.Parse(Affinities(), Study())!;

        Assert.Equal([new ArchetypePrerequisite(5, 20), new ArchetypePrerequisite(31, 10)], tables.Prerequisites(7));
        Assert.Empty(tables.Prerequisites(1));
        Assert.Empty(tables.Prerequisites(40));
    }

    // #933: the tree shows the MAG studying an archetype needs; class 7's cost is 0 in the fixture, so unknown.
    [Fact]
    public void EachStudyRecordGivesItsMagCost()
    {
        var tables = ArchetypeTables.Parse(Affinities(), Study())!;

        Assert.Equal(500, tables.StudyCost(1));
        Assert.Null(tables.StudyCost(7));
        Assert.Null(tables.StudyCost(40));
    }

    [Fact]
    public async Task TheSourceReadsBothFilesFromTheArchiveOnce()
    {
        List<string> lines = [];
        var affinities = Affinities();
        var study = Study();
        var source = new ArchetypeTableSource(
            () => CpkArchiveTests.Archive(
                ("COMMON/battle/table", "ClassAffinity.TBL", affinities, affinities.Length),
                ("COMMON/growth/source/bin", "ACADEMIA.bin", study, study.Length)),
            lines.Add);

        Assert.Null(source.Affinities(1));
        Assert.Empty(source.Prerequisites(7));
        await source.Start();

        Assert.Equal(20, source.NeededRank(7, 5));
        Assert.Equal(2, source.Prerequisites(7).Count);
        Assert.Equal(AffinityFlags.Weak, source.Affinities(1)![(int)AffinityElement.Fire].Flags);
        Assert.StartsWith("archetype tables: 3 affinity rows, 2 study records", Assert.Single(lines), StringComparison.Ordinal);
        Assert.True(source.Start().IsCompleted);
    }

    [Fact]
    public async Task AMissingFileLeavesTheSourceEmptyAndSaysWhich()
    {
        List<string> lines = [];
        var affinities = Affinities();
        var source = new ArchetypeTableSource(
            () => CpkArchiveTests.Archive(("COMMON/battle/table", "ClassAffinity.TBL", affinities, affinities.Length)),
            lines.Add);

        await source.Start();

        Assert.Null(source.Affinities(1));
        Assert.Equal("archetype tables: ClassAffinity.TBL Read, ACADEMIA.bin NotFound", Assert.Single(lines));
    }

    [Fact]
    public void AStudyTableWithoutItsMagicOrWholeRecordsIsRefused()
    {
        var noMagic = Study();
        noMagic[0] = (byte)'X';

        Assert.Null(ArchetypeTables.Parse(Affinities(), noMagic));
        Assert.Null(ArchetypeTables.Parse(Affinities(), Study(count: 4)));
        Assert.Null(ArchetypeTables.Parse([], Study()));
    }
}
