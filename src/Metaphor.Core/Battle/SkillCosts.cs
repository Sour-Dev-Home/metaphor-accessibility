using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Battle;

/// <summary>What a skill costs to use, as its <c>SkillNormal.TBL</c> record holds it (#692): the cost type
/// (<see cref="Hp"/>, <see cref="Mp"/> or <see cref="Money"/>), a percent and a flat amount, and the turn icons.</summary>
/// <param name="Id">The skill id: the record's index in both tables.</param>
/// <param name="Type">The cost type, <c>+0x5</c>.</param>
/// <param name="Percent">The percent cost, <c>+0x6</c>.</param>
/// <param name="Value">The flat cost, <c>+0x8</c>.</param>
/// <param name="TurnIcons">The turn icon cost, <c>+0xA</c>.</param>
/// <param name="Mode">The record's byte <c>+0x0</c>, whose bit 4 makes an MP cost a percent of max MP.</param>
public sealed record SkillCost(int Id, int Type, int Percent, int Value, int TurnIcons, int Mode = 0)
{
    /// <summary>The refusal code <c>0x3835e0</c> gives a skill whose HP cost the unit can't pay.</summary>
    public const int RefusedHp = 0xff;

    /// <summary>The refusal code <c>0x3835e0</c> gives a skill whose MP cost passes the unit's MP.</summary>
    public const int RefusedMp = 0xfe;

    /// <summary>The refusal code <c>0x3835e0</c> gives a skill whose money cost passes the money held.</summary>
    public const int RefusedMoney = 0xf9;

    private const int PercentOfMaxBit = 0x10;
    private const int QuarteredBit = 0x2000000;
    private const int HalvedBit = 0x4000000;
    private const int FreeBit = 0x1000000;

    /// <summary>What the game's refusal code says, such as "not enough MP", or null for any other code
    /// (docs/findings/skill-usable-outside-battle-static.md, "The cost refusals", build 548ddc95).</summary>
    public static string? RefusalOf(int code) => code switch
    {
        RefusedHp => "not enough HP",
        RefusedMp => "not enough MP",
        RefusedMoney => "not enough money",
        _ => null,
    };

    /// <summary>Whether an MP skill costs more than <paramref name="mp"/>, the unit's MP now, as <c>0x3835e0</c> refuses
    /// it with <see cref="RefusedMp"/> (docs/findings/menu-values-party-unit-static.md, section 3): the cost is
    /// <c>+0x6</c> plus <c>+0x8</c>, halved by unit flag bit 26, quartered by bit 25, 0 for bit 24, and at least 1
    /// otherwise. False for another cost type and for a percent of max MP, whose max isn't known here.</summary>
    public bool OutOfMp(int mp, int unitFlags)
    {
        if (Type != Mp || !Costs || (Mode & PercentOfMaxBit) != 0 || (unitFlags & FreeBit) != 0)
        {
            return false;
        }
        var cost = Percent + Value;
        cost = (unitFlags & HalvedBit) != 0 ? cost / 2 : (unitFlags & QuarteredBit) != 0 ? cost / 4 : cost;
        return mp < Math.Max(cost, 1);
    }

    /// <summary>The cost type of an HP cost.</summary>
    public const int Hp = 1;

    /// <summary>The cost type of an MP cost.</summary>
    public const int Mp = 2;

    /// <summary>The cost type of a money cost.</summary>
    public const int Money = 3;

    /// <summary>Whether the record asks for anything: an HP, MP or money cost of more than 0.</summary>
    public bool Costs => Type is Hp or Mp or Money && (Percent > 0 || Value > 0);
}

/// <summary>Each skill's cost by its name label's hash (#692 (b)), from the battle tables in the game's archive, read
/// offline on game build 548ddc95… (Steam build 18330018) (docs/findings/skill-cost-from-skill-tables.md).
/// <c>Skill.TBL</c> holds <c>0x22</c>-byte records, one per skill id, whose bytes at <c>+0x2</c> are the MD5 of the
/// skill's name label; <c>SkillNormal.TBL</c> holds <c>0x30</c>-byte records at the same ids, with where the skill can
/// be used at <c>+0x2</c> (#159), the cost type at
/// <c>+0x5</c>, the percent (<c>u16</c>) at <c>+0x6</c>, the flat amount at <c>+0x8</c> and the turn icons at
/// <c>+0xA</c> (docs/raw-sources/metaphor-010-templates-tables-2026-11-17.md). Neither has a header. Where several
/// records share a name, the one with a cost wins, and when more than one has a cost and they differ the name has none,
/// rather than a guess. The table's cost is the base cost: what a passive or a halving effect makes of it is
/// <c>[NEEDS VERIFICATION]</c>.</summary>
public sealed class SkillCosts
{
    /// <summary>Where the game keeps the skill table in its archive.</summary>
    public const string SkillTablePath = "COMMON/battle/table/Skill.TBL";

    /// <summary>Where the game keeps the skill cost table in its archive.</summary>
    public const string CostTablePath = "COMMON/battle/table/SkillNormal.TBL";

    /// <summary>The size of one <c>Skill.TBL</c> record.</summary>
    public const int SkillRecordSize = 0x22;

    /// <summary>The size of one <c>SkillNormal.TBL</c> record.</summary>
    public const int CostRecordSize = 0x30;

    /// <summary>The largest table read: the game's are 51,000 and 48,000 bytes.</summary>
    public const int MaxSize = 256 * 1024;

    private const int NameHashAt = 0x2;
    private const int HashSize = 16;
    private const int KindAt = 0x1;
    private const int PassiveKind = 1;
    private const int UsableInAt = 0x2;
    private const int OutsideBattleBit = 0x1;
    private const int TypeAt = 0x5;
    private const int PercentAt = 0x6;
    private const int ValueAt = 0x8;
    private const int TurnIconsAt = 0xA;
    private const int TargetCountAt = 0xC;

    private static readonly string EmptyLabel = MessageLibrary.LabelHash("");
    private static readonly string NoHash = new('0', HashSize * 2);

    private readonly Dictionary<string, SkillCost?> byName;
    private readonly string?[] nameById;
    private readonly byte[] targetCounts;
    private readonly byte[] usableIn;
    private readonly bool[] costed;
    private readonly byte[] kinds;

    private SkillCosts(
        Dictionary<string, SkillCost?> byName, string?[] nameById, byte[] targetCounts, byte[] usableIn, bool[] costed,
        byte[] kinds)
    {
        this.kinds = kinds;
        this.byName = byName;
        this.nameById = nameById;
        this.targetCounts = targetCounts;
        this.usableIn = usableIn;
        this.costed = costed;
        Skills = nameById.Length;
        CostRecords = targetCounts.Length;
    }

    /// <summary>The name label hash of skill <paramref name="id"/> (32 hex digits), the one a move banner shows
    /// (#954, docs/findings/battle-affinity-discovery-from-move-banner.md), or null for an id with no name.</summary>
    public string? LabelHashOf(int id) => id >= 0 && id < nameById.Length ? nameById[id] : null;

    /// <summary>Every skill id whose name label hashes to <paramref name="labelHash"/> (any case), in id order.</summary>
    public IEnumerable<int> IdsNamed(string labelHash)
    {
        ArgumentNullException.ThrowIfNull(labelHash);
        var hash = labelHash.ToUpperInvariant();
        return Enumerable.Range(0, nameById.Length).Where(id => nameById[id] == hash);
    }

    /// <summary>Whether the skill whose name label hashes to <paramref name="labelHash"/> takes every target on its side
    /// (#1486): its <c>SkillNormal.TBL</c> <c>+0xC</c> is 1 for every target, 0 for one
    /// (docs/findings/skill-target-count-from-skill-table.md). Null for any other value, a name whose records disagree,
    /// or one with no record.</summary>
    public bool? TargetsAll(string labelHash)
    {
        var counts = IdsNamed(labelHash).Where(id => id < targetCounts.Length).Select(id => targetCounts[id]).Distinct()
            .ToList();
        return counts is [1] ? true : counts is [0] ? false : null;
    }

    /// <summary>Whether the skill whose name label hashes to <paramref name="labelHash"/> can be used outside battle
    /// (#159): bit 0 of its <c>SkillNormal.TBL</c> <c>+0x2</c>, the bit the camp Skill list's row check reads on build
    /// 548ddc95 (docs/findings/skill-usable-outside-battle-static.md). A shared name takes its records with a cost, as
    /// <see cref="CostOf"/> does. Null for a name whose records disagree, or one with no record: a passive's id is past
    /// the table, so a passive, which the game's check also refuses, says nothing rather than "battle only".</summary>
    public bool? UsableOutsideBattle(string labelHash)
    {
        var ids = IdsNamed(labelHash).Where(id => id < usableIn.Length).ToList();
        var withCost = ids.Where(id => costed[id]).ToList();
        var bits = (withCost.Count > 0 ? withCost : ids).Select(id => (usableIn[id] & OutsideBattleBit) != 0).Distinct()
            .ToList();
        return bits is [var usable] ? usable : null;
    }

    /// <summary>Whether the skill whose name label hashes to <paramref name="labelHash"/> is a passive (#159): its
    /// <c>Skill.TBL</c> byte <c>+0x1</c>, "active or passive" in the 010 template, is 1
    /// (docs/raw-sources/metaphor-010-templates-tables-2026-11-17.md). The game's row check also refuses a passive, whose
    /// id is past 999 (docs/findings/skill-usable-outside-battle-static.md). That 1 means passive, not 0, was not read
    /// from the shipped table here: <c>[NEEDS VERIFICATION]</c> against its ids 1000 to 1248. Null for a name whose
    /// records disagree or with no record.</summary>
    public bool? Passive(string labelHash)
    {
        var passive = IdsNamed(labelHash).Where(id => id < kinds.Length).Select(id => kinds[id] == PassiveKind).Distinct()
            .ToList();
        return passive is [var only] ? only : null;
    }

    /// <summary>How many records the skill table held.</summary>
    public int Skills { get; }

    /// <summary>How many records the cost table held.</summary>
    public int CostRecords { get; }

    /// <summary>The cost of the skill whose name label hashes to <paramref name="labelHash"/> (32 hex digits, as
    /// <see cref="MessageLibrary.LabelHash"/> gives), or null when it has none or the name is ambiguous.</summary>
    public SkillCost? CostOf(string labelHash)
    {
        ArgumentNullException.ThrowIfNull(labelHash);
        return byName.TryGetValue(labelHash.ToUpperInvariant(), out var cost) ? cost : null;
    }

    /// <summary>What was read, for the log.</summary>
    public string Describe() => string.Create(CultureInfo.InvariantCulture,
        $"skill costs: {Skills} skills, {CostRecords} cost records, {byName.Values.Count(cost => cost is not null)} names with a cost");

    /// <summary>The costs from the two tables, or null when either isn't a whole number of records or is larger than
    /// <see cref="MaxSize"/>.</summary>
    public static SkillCosts? Parse(ReadOnlySpan<byte> skillTable, ReadOnlySpan<byte> costTable)
    {
        if (!Whole(skillTable, SkillRecordSize) || !Whole(costTable, CostRecordSize))
        {
            return null;
        }
        var skills = skillTable.Length / SkillRecordSize;
        var costs = costTable.Length / CostRecordSize;
        Dictionary<string, SkillCost?> byName = [];
        var nameById = new string?[skills];
        // Names whose records with a cost disagree: no cost is said for them.
        HashSet<string> ambiguous = [];
        for (var id = 0; id < skills; id++)
        {
            var hash = Convert.ToHexString(skillTable.Slice(id * SkillRecordSize + NameHashAt, HashSize));
            if (hash == NoHash || hash == EmptyLabel)
            {
                continue;
            }
            nameById[id] = hash;
            var cost = id < costs ? Read(id, costTable.Slice(id * CostRecordSize, CostRecordSize)) : null;
            if (cost is not { Costs: true })
            {
                byName.TryAdd(hash, null);
                continue;
            }
            if (byName.TryGetValue(hash, out var held) && held is not null && !SameCost(held, cost))
            {
                ambiguous.Add(hash);
            }
            else if (held is null)
            {
                byName[hash] = cost;
            }
        }
        foreach (var hash in ambiguous)
        {
            byName[hash] = null;
        }
        var targetCounts = new byte[costs];
        var usableIn = new byte[costs];
        var costed = new bool[costs];
        for (var id = 0; id < costs; id++)
        {
            var record = costTable.Slice(id * CostRecordSize, CostRecordSize);
            targetCounts[id] = record[TargetCountAt];
            usableIn[id] = record[UsableInAt];
            costed[id] = Read(id, record).Costs;
        }
        var kinds = new byte[skills];
        for (var id = 0; id < skills; id++)
        {
            kinds[id] = skillTable[id * SkillRecordSize + KindAt];
        }
        return new SkillCosts(byName, nameById, targetCounts, usableIn, costed, kinds);
    }

    private static bool Whole(ReadOnlySpan<byte> table, int recordSize) =>
        table.Length > 0 && table.Length <= MaxSize && table.Length % recordSize == 0;

    private static SkillCost Read(int id, ReadOnlySpan<byte> record) => new(
        id, record[TypeAt], BinaryPrimitives.ReadUInt16LittleEndian(record[PercentAt..]),
        BinaryPrimitives.ReadUInt16LittleEndian(record[ValueAt..]),
        BinaryPrimitives.ReadUInt16LittleEndian(record[TurnIconsAt..]), record[0]);

    private static bool SameCost(SkillCost one, SkillCost other) =>
        one.Type == other.Type && one.Percent == other.Percent && one.Value == other.Value &&
        one.TurnIcons == other.TurnIcons;
}

/// <summary>The skill costs, and the Synthesis partner needs (#1104), once they have loaded (#692 (b)), read from the
/// player's own archive off the game's thread,
/// so a skill list row never waits on it. Empty until then, and when they couldn't be read.</summary>
public sealed class SkillCostSource
{
    private readonly Func<Stream> open;
    private readonly Action<string> log;
    // Where the read runs; the thread pool when null.
    private readonly TaskScheduler? background;
    private volatile SkillCosts? costs;
    private volatile SynthesisNeeds? synthesis;
    private int started;

    /// <summary>Reads from the archive <paramref name="open"/> opens, read-only, once <see cref="Start"/> is called,
    /// telling <paramref name="log"/> what came of it: a line naming no folder.</summary>
    public SkillCostSource(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        this.open = open;
        this.log = log;
        this.background = background;
    }

    /// <summary>The cost of the skill whose name label hashes to <paramref name="labelHash"/>, or null while the
    /// tables load, when they couldn't be read, or when it has none.</summary>
    public SkillCost? CostOf(string labelHash) => costs?.CostOf(labelHash);

    /// <summary>Skill <paramref name="id"/>'s name label hash, or null while not loaded
    /// (<see cref="SkillCosts.LabelHashOf"/>).</summary>
    public string? LabelHashOf(int id) => costs?.LabelHashOf(id);

    /// <summary>Whether the skill named by <paramref name="labelHash"/> takes every target, or null while not loaded or
    /// unknown (<see cref="SkillCosts.TargetsAll"/>).</summary>
    public bool? TargetsAll(string labelHash) => costs?.TargetsAll(labelHash);

    /// <summary>Whether the skill named by <paramref name="labelHash"/> can be used outside battle (#159), or null while
    /// not loaded or unknown (<see cref="SkillCosts.UsableOutsideBattle"/>).</summary>
    public bool? UsableOutsideBattle(string labelHash) => costs?.UsableOutsideBattle(labelHash);

    /// <summary>Whether the skill named by <paramref name="labelHash"/> is a passive (#159), or null while not loaded or
    /// unknown (<see cref="SkillCosts.Passive"/>).</summary>
    public bool? Passive(string labelHash) => costs?.Passive(labelHash);

    /// <summary>The partner needs of the Synthesis whose name label hashes to <paramref name="labelHash"/> (#1104),
    /// across every skill id of that name; empty while the tables load, when <c>Synthesis.TBL</c> couldn't be read, or
    /// for a skill that isn't a Synthesis.</summary>
    public IReadOnlyList<SynthesisNeed> NeedsOf(string labelHash) =>
        costs is { } read && synthesis is { } table
            ? [.. read.IdsNamed(labelHash).SelectMany(table.Of).Distinct()]
            : [];

    /// <summary>Whether the tables have loaded.</summary>
    public bool Loaded => costs is not null;

    /// <summary>Starts the read on the thread pool, the first time only; returns it, or a finished task after.</summary>
    public Task Start() =>
        Interlocked.Exchange(ref started, 1) == 0 ? BackgroundLoad.Run(background, Load) : Task.CompletedTask;

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the costs empty; it must not reach the game.")]
    private void Load()
    {
        var timer = StepTimer.Start();
        try
        {
            using var archive = open();
            var files = CpkArchive.LookupMany(
                archive, [SkillCosts.SkillTablePath, SkillCosts.CostTablePath, SynthesisNeeds.TablePath],
                SkillCosts.MaxSize);
            var skills = files[SkillCosts.SkillTablePath];
            var table = files[SkillCosts.CostTablePath];
            if (skills.Bytes is null || table.Bytes is null)
            {
                log($"skill costs: Skill.TBL {skills.Status}, SkillNormal.TBL {table.Status}");
                return;
            }
            if (SkillCosts.Parse(skills.Bytes, table.Bytes) is not { } read)
            {
                log(string.Create(CultureInfo.InvariantCulture,
                    $"skill costs: tables of {skills.Bytes.Length} and {table.Bytes.Length} bytes aren't whole records"));
                return;
            }
            // The Synthesis table (#1104) is read beside them; without it a Synthesis has no needs, and costs still load.
            var syntheses = files[SynthesisNeeds.TablePath];
            synthesis = syntheses.Bytes is { } bytes ? SynthesisNeeds.Parse(bytes) : null;
            costs = read;
            var needs = synthesis is { } parsed
                ? string.Create(CultureInfo.InvariantCulture, $"{parsed.Records} syntheses")
                : $"Synthesis.TBL {(syntheses.Bytes is null ? syntheses.Status.ToString() : "not whole records")}";
            log($"{read.Describe()}, {needs} {StepTimer.Took(timer)}");
        }
        catch (Exception e)
        {
            log($"skill costs: can't read the archive: {e.GetType().Name}");
        }
    }
}
