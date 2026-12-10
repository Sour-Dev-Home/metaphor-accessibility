using System.Buffers.Binary;
using System.Globalization;
using Metaphor.Core.Battle;

namespace Metaphor.Core.Menus;

/// <summary>An archetype's affinities and the rank each of its study prerequisites needs (#160, #933), by class ID (its
/// position in <c>ClassName.msg</c> from 1).</summary>
public interface IArchetypeTables
{
    /// <summary>Class <paramref name="classId"/>'s 19 affinity entries, or null when unknown.</summary>
    IReadOnlyList<AffinityEntry>? Affinities(int classId);

    /// <summary>The rank of class <paramref name="prerequisite"/> that studying class <paramref name="classId"/>
    /// needs, or null when it isn't one of its prerequisites or unknown.</summary>
    int? NeededRank(int classId, int prerequisite);

    /// <summary>Each archetype studying class <paramref name="classId"/> needs, with its rank, in its record's order;
    /// empty when it needs none or is unknown.</summary>
    IReadOnlyList<ArchetypePrerequisite> Prerequisites(int classId);

    /// <summary>The MAG studying class <paramref name="classId"/> costs, or null when it has no record, its cost is 0
    /// or it is unknown.</summary>
    int? StudyCost(int classId);
}

/// <summary>An archetype a study needs, by class ID, and the rank it needs.</summary>
public readonly record struct ArchetypePrerequisite(int ClassId, int Rank);

/// <summary>The archetype tables from the game's archive, on build 548ddc95… (Steam 18330018)
/// (docs/findings/archetype-affinities-and-study-prerequisites-tables.md): <c>ClassAffinity.TBL</c>, a <c>0x26</c>-byte
/// row of 19 (multiplier, flags) entries per class ID from offset 0; <c>ACADEMIA.bin</c>, an <c>ACADEM</c> magic, a
/// <c>u32</c> count at <c>+0x8</c>, then <c>0x28</c>-byte records from <c>+0x10</c>, each a class ID at <c>+0x0</c>
/// and three <c>u16</c> (class ID, rank) prerequisite pairs from <c>+0x4</c>, and its MAG cost, a <c>u32</c> at
/// <c>+0x10</c>.</summary>
public sealed class ArchetypeTables : IArchetypeTables
{
    /// <summary>The affinity table's path in the archive.</summary>
    public const string AffinityPath = "COMMON/battle/table/ClassAffinity.TBL";

    /// <summary>The study table's path in the archive.</summary>
    public const string StudyPath = "COMMON/growth/source/bin/ACADEMIA.bin";

    /// <summary>The most bytes either file is read to; both are under 4 KB on build 548ddc95.</summary>
    public const int MaxSize = 0x4000;

    /// <summary>An affinity row's length.</summary>
    public const int AffinityRow = 0x26;

    /// <summary>A study record's length.</summary>
    public const int StudyRecord = 0x28;

    private const int Entries = 19;
    private const int StudyCountAt = 0x8;
    private const int StudyRecordsAt = 0x10;
    private const int PrerequisitePairs = 3;
    private const int PrerequisitesAt = 0x4;
    private const int CostAt = 0x10;
    private static readonly byte[] StudyMagic = "ACADEM"u8.ToArray();

    private readonly AffinityEntry[][] affinities;
    private readonly Dictionary<int, ArchetypePrerequisite[]> needs;
    private readonly Dictionary<int, int> costs;

    private ArchetypeTables(AffinityEntry[][] affinities, Dictionary<int, ArchetypePrerequisite[]> needs,
        Dictionary<int, int> costs)
    {
        this.affinities = affinities;
        this.needs = needs;
        this.costs = costs;
    }

    /// <inheritdoc/>
    public IReadOnlyList<AffinityEntry>? Affinities(int classId) =>
        classId >= 1 && classId < affinities.Length ? affinities[classId] : null;

    /// <inheritdoc/>
    public int? NeededRank(int classId, int prerequisite) =>
        Prerequisites(classId).FirstOrDefault(need => need.ClassId == prerequisite) is { ClassId: > 0 } found
            ? found.Rank
            : null;

    /// <inheritdoc/>
    public IReadOnlyList<ArchetypePrerequisite> Prerequisites(int classId) =>
        needs.TryGetValue(classId, out var ranks) ? ranks : [];

    /// <inheritdoc/>
    public int? StudyCost(int classId) => costs.TryGetValue(classId, out var cost) ? cost : null;

    /// <summary>A line for the log: how many rows each table gave.</summary>
    public string Describe() => string.Create(CultureInfo.InvariantCulture,
        $"archetype tables: {affinities.Length} affinity rows, {needs.Count} study records");

    /// <summary>The tables from the two files' bytes, or null when either isn't its layout.</summary>
    public static ArchetypeTables? Parse(ReadOnlySpan<byte> affinityTable, ReadOnlySpan<byte> studyTable)
    {
        if (affinityTable.Length < AffinityRow || !studyTable.StartsWith(StudyMagic)
            || studyTable.Length < StudyRecordsAt)
        {
            return null;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(studyTable[StudyCountAt..]);
        if (count < 0 || StudyRecordsAt + ((long)count * StudyRecord) != studyTable.Length)
        {
            return null;
        }
        var rows = new AffinityEntry[affinityTable.Length / AffinityRow][];
        for (var row = 0; row < rows.Length; row++)
        {
            var bytes = affinityTable.Slice(row * AffinityRow, AffinityRow);
            rows[row] = new AffinityEntry[Entries];
            for (var entry = 0; entry < Entries; entry++)
            {
                rows[row][entry] = new AffinityEntry(bytes[2 * entry], (AffinityFlags)bytes[(2 * entry) + 1]);
            }
        }
        var needs = new Dictionary<int, ArchetypePrerequisite[]>();
        var costs = new Dictionary<int, int>();
        for (var at = 0; at < count; at++)
        {
            var record = studyTable.Slice(StudyRecordsAt + (at * StudyRecord), StudyRecord);
            var classId = BinaryPrimitives.ReadInt32LittleEndian(record);
            if (classId <= 0)
            {
                continue;
            }
            var ranks = new List<ArchetypePrerequisite>(PrerequisitePairs);
            for (var pair = 0; pair < PrerequisitePairs; pair++)
            {
                var prerequisite = BinaryPrimitives.ReadUInt16LittleEndian(record[(PrerequisitesAt + (pair * 4))..]);
                var rank = BinaryPrimitives.ReadUInt16LittleEndian(record[(PrerequisitesAt + (pair * 4) + 2)..]);
                if (prerequisite != 0 && !ranks.Exists(need => need.ClassId == prerequisite))
                {
                    ranks.Add(new ArchetypePrerequisite(prerequisite, rank));
                }
            }
            needs[classId] = [.. ranks];
            var cost = BinaryPrimitives.ReadUInt32LittleEndian(record[CostAt..]);
            if (cost is > 0 and <= int.MaxValue)
            {
                costs[classId] = (int)cost;
            }
        }
        return new ArchetypeTables(rows, needs, costs);
    }
}
