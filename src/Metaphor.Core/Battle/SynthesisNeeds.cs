using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Core.Battle;

/// <summary>What one way of casting a Synthesis asks for (#1104): one partner per entry, each the set of archetype lines
/// (the <c>ATCategoryName_&lt;line&gt;</c> numbers) any one of which the partner's current archetype must be in.</summary>
public sealed class SynthesisNeed : IEquatable<SynthesisNeed>
{
    private readonly int[][] partners;

    /// <summary>A need of one partner per entry of <paramref name="partners"/>, each its lines in ascending order.</summary>
    public SynthesisNeed(IEnumerable<IEnumerable<int>> partners)
    {
        ArgumentNullException.ThrowIfNull(partners);
        this.partners = [.. partners.Select(lines => lines.Order().ToArray())];
    }

    /// <summary>Each partner's lines, in the table's slot order.</summary>
    public IReadOnlyList<IReadOnlyList<int>> Partners => partners;

    /// <inheritdoc/>
    public bool Equals(SynthesisNeed? other) =>
        other is not null && other.partners.Length == partners.Length
        && partners.Zip(other.partners).All(pair => pair.First.SequenceEqual(pair.Second));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as SynthesisNeed);

    /// <inheritdoc/>
    public override int GetHashCode() => ToString().GetHashCode(StringComparison.Ordinal);

    /// <summary>The partners' lines, such as <c>1,2,6 + 4,6,10</c>, for the log and tests.</summary>
    public override string ToString() =>
        string.Join(" + ", partners.Select(lines => string.Join(',', lines.Select(
            line => line.ToString(CultureInfo.InvariantCulture)))));
}

/// <summary>Each Synthesis skill's partner needs (#1104), from <c>Synthesis.TBL</c> in the game's archive, read offline
/// on game build 548ddc95… (Steam build 18330018) (docs/findings/synthesis-partners-from-synthesis-table.md). The table
/// holds <c>0x60</c>-byte records, the Synthesis ID minus 1 the index, with the skill id at <c>u16 +0x0</c> and three
/// 8-byte partner slots from <c>+0x48</c>: a specific archetype at <c>u16 +0x0</c>, or, when that is 0, a mask of
/// archetype lines at <c>u32 +0x4</c>. A record with a specific archetype in any slot is left out, as is the all-royal
/// Synthesis (ID <see cref="AllRoyalId"/>), which the game checks by another rule; so is an empty one.</summary>
public sealed class SynthesisNeeds
{
    /// <summary>Where the game keeps the Synthesis table in its archive.</summary>
    public const string TablePath = "COMMON/battle/table/Synthesis.TBL";

    /// <summary>The size of one record.</summary>
    public const int RecordSize = 0x60;

    /// <summary>The Synthesis the game checks by its partners' royal archetypes rather than its slots.</summary>
    public const int AllRoyalId = 0xbe;

    /// <summary>The largest table read: the game's is 24,480 bytes.</summary>
    public const int MaxSize = 256 * 1024;

    private const int SlotsAt = 0x48;
    private const int SlotSize = 8;
    private const int Slots = 3;
    private const int MaskAt = 4;

    private readonly Dictionary<int, List<SynthesisNeed>> bySkill;

    private SynthesisNeeds(Dictionary<int, List<SynthesisNeed>> bySkill, int records)
    {
        this.bySkill = bySkill;
        Records = records;
    }

    /// <summary>How many records named a skill and were kept.</summary>
    public int Records { get; }

    /// <summary>The distinct needs of skill <paramref name="skillId"/>'s records, in table order; empty for a skill that
    /// isn't a Synthesis.</summary>
    public IReadOnlyList<SynthesisNeed> Of(int skillId) =>
        bySkill.TryGetValue(skillId, out var needs) ? needs : [];

    /// <summary>The needs in <paramref name="table"/>, or null when it isn't a whole number of records or is larger than
    /// <see cref="MaxSize"/>.</summary>
    public static SynthesisNeeds? Parse(ReadOnlySpan<byte> table)
    {
        if (table.Length == 0 || table.Length > MaxSize || table.Length % RecordSize != 0)
        {
            return null;
        }
        Dictionary<int, List<SynthesisNeed>> bySkill = [];
        var kept = 0;
        for (var index = 0; index < table.Length / RecordSize; index++)
        {
            var record = table.Slice(index * RecordSize, RecordSize);
            var skill = BinaryPrimitives.ReadUInt16LittleEndian(record);
            if (skill == 0 || index + 1 == AllRoyalId || Read(record) is not { } need)
            {
                continue;
            }
            kept++;
            var needs = bySkill.TryGetValue(skill, out var held) ? held : bySkill[skill] = [];
            if (!needs.Contains(need))
            {
                needs.Add(need);
            }
        }
        return new SynthesisNeeds(bySkill, kept);
    }

    // The record's partners, or null when a slot names a specific archetype or no slot asks for anyone.
    private static SynthesisNeed? Read(ReadOnlySpan<byte> record)
    {
        List<int[]> partners = [];
        for (var slot = 0; slot < Slots; slot++)
        {
            var at = record.Slice(SlotsAt + slot * SlotSize, SlotSize);
            var archetype = BinaryPrimitives.ReadUInt16LittleEndian(at);
            var mask = BinaryPrimitives.ReadUInt32LittleEndian(at[MaskAt..]);
            if (archetype != 0)
            {
                return null;
            }
            if (mask != 0)
            {
                partners.Add([.. Enumerable.Range(0, 32).Where(line => (mask >> line & 1) != 0)]);
            }
        }
        return partners.Count == 0 ? null : new SynthesisNeed(partners);
    }
}
