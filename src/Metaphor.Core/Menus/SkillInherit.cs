using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Core.Menus;

/// <summary>Where the Akademeia's skill inheritance keeps its rows (#2124): who inherits, which slot, which skill. Our
/// reading of game build 548ddc95… (Steam build 18330018) in Ghidra 12.2, 2026-12-16
/// (docs/findings/fourteen-unnamed-screens-static.md). No session has logged the three screens, so every offset here is
/// <c>[NEEDS VERIFICATION]</c> live; the speech is a testing setting and says the position alone when a value doesn't
/// fit.</summary>
public static class SkillInherit
{
    /// <summary>Who inherits, <c>AcademiaCustomSkillCharaSel</c>: its character IDs in a
    /// <c>StaticArray&lt;datCharacterID,19&gt;</c> at <c>+0x440</c>, count <c>+0x448</c>; element base <c>+0x450</c> as on
    /// the Equipment swap.</summary>
    public static ChoiceIdRows Characters { get; } = new("AcademiaCustomSkillCharaSel@ope@ui@app", 0x448, 0x450, 19);

    /// <summary>The slot pick, by its run-time type name.</summary>
    public const string SlotClass = "AcademiaSelectCustomSlot@ope@ui@app";

    /// <summary>The slot pick's <c>StaticArray&lt;SkillListInfo,17&gt;</c>'s count; the array is at <c>+0x510</c>.</summary>
    public const int SlotCountOffset = 0x518;

    private const int SlotsOffset = 0x520;
    private const int SlotSize = 0x10;
    private const int MaxSlotRows = 17;

    /// <summary>How many of the slot pick's rows are the archetype's own skills, before the slots: <c>0xe41850</c> pads
    /// them to 13, and <c>0xe44580</c> opens the cursor on 13 plus the first free slot.</summary>
    public const int OwnSkillRows = 13;

    /// <summary>The skill pick, by its run-time type name.</summary>
    public const string SkillClass = "AcademiaCustomSkillChoice@ope@ui@app";

    /// <summary>The skill pick's row count; the array is at <c>+0x61c8</c>, its 8-byte rows from <c>+0x61d8</c>: whether
    /// the archetype has the skill (<c>int</c>, 1 or 0), then the skill ID.</summary>
    public const int SkillCountOffset = 0x61d0;

    private const int SkillsOffset = 0x61d8;
    private const int SkillSize = 8;
    private const int SkillIdAt = 4;
    private const int MaxSkillRows = 400;

    /// <summary>The slot pick's row's skill ID: <see cref="NoSkill"/> in an empty one (<c>0xe41850</c>'s padding).</summary>
    public static RowIntRead SlotSkill { get; } = new(SlotCountOffset, (row, count) => At(row, count, MaxSlotRows, SlotsOffset, SlotSize));

    /// <summary>The skill pick's row's skill ID.</summary>
    public static RowIntRead SkillId { get; } =
        new(SkillCountOffset, (row, count) => At(row, count, MaxSkillRows, SkillsOffset + SkillIdAt, SkillSize));

    /// <summary>Whether the archetype has the skill pick's row's skill already: 1 or 0.</summary>
    public static RowIntRead SkillHeld { get; } =
        new(SkillCountOffset, (row, count) => At(row, count, MaxSkillRows, SkillsOffset, SkillSize));

    /// <summary>The skill ID of no skill.</summary>
    public const int NoSkill = 0xffff;

    private static int? At(int row, int? count, int most, int first, int size) =>
        count is { } rows && rows > 0 && rows <= most && row >= 0 && row < rows ? first + row * size : null;
}

/// <summary>What inheriting each skill costs in MAG, from the game's <c>KEISYO.bin</c> (<i>keishō</i>, inheritance;
/// #2124). On build 548ddc95… it is the 8-byte name <c>KEISYO</c>, a record count, then from <c>+0x10</c> that many
/// 8-byte records of skill ID and cost (docs/findings/fourteen-unnamed-screens-static.md). That the game charges this
/// cost is <c>[NEEDS VERIFICATION]</c>.</summary>
public sealed class SkillInheritCosts
{
    /// <summary>The table's path in <c>base.cpk</c>.</summary>
    public const string ArchivePath = "COMMON/init/data/KEISYO.bin";

    /// <summary>More than the file holds (2240 bytes on build 548ddc95).</summary>
    public const int MaxSize = 0x4000;

    private const int Start = 0x10;
    private const int RecordSize = 8;

    private readonly Dictionary<int, int> costs;

    private SkillInheritCosts(Dictionary<int, int> costs) => this.costs = costs;

    /// <summary>The table, or null when the bytes aren't its name, count and that many records.</summary>
    public static SkillInheritCosts? Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length <= Start || !bytes.AsSpan().StartsWith("KEISYO\0\0"u8)
            || BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8)) != (bytes.Length - Start) / RecordSize
            || (bytes.Length - Start) % RecordSize != 0)
        {
            return null;
        }
        var read = new Dictionary<int, int>();
        for (var at = Start; at < bytes.Length; at += RecordSize)
        {
            var skill = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));
            var cost = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at + 4));
            // The game takes the first record of a skill (0x897cb0); record 0 is no skill.
            if (skill > 0 && cost >= 0)
            {
                read.TryAdd(skill, cost);
            }
        }
        return new SkillInheritCosts(read);
    }

    /// <summary>The MAG <paramref name="skill"/> costs to inherit, or null when it can't be inherited.</summary>
    public int? CostOf(int skill) => costs.TryGetValue(skill, out var cost) ? cost : null;

    /// <summary>What was read, for the log.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{costs.Count} skills");
}
