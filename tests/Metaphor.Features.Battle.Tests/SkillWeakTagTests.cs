using System.Buffers.Binary;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle.Tests;

/// <summary>A battle skill row's Weak tag (#165): "Weak" when the skill's element is a found weakness of the enemy the
/// last target name fetch named. Made-up tables only.</summary>
[Trait("Category", "Unit")]
public sealed class SkillWeakTagTests
{
    private const long Bone = 0xA0;
    private const long Slime = 0xB0;
    private const int BoneSerial = 500;
    private const int SlimeSerial = 501;
    private const int FireRow = 900;
    private const int IceRow = 901;
    private const int Fire = 1;
    private const int Ice = 2;
    private const int BoneId = 1;
    private const int SlimeId = 3;

    private readonly ManualTime time = new();
    private readonly HitLines hits;
    private readonly Units units = new();
    private readonly HashSet<int> storyFlags = [];
    private readonly SkillWeakTag tag;
    private bool foundOnly = true;
    private bool inBattle = true;

    public SkillWeakTagTests()
    {
        hits = new HitLines(new SilentAnnouncer(), time, _ => null) { ListOn = () => true };
        var tables = Tables();
        string? Label(int serial) => serial switch
        {
            BoneSerial => "EnemyName_Bone",
            SlimeSerial => "EnemyName_Slime",
            _ => null,
        };
        var affinities = new EnemyAffinities(
            () => tables, () => hits.Battle, () => time.GetUtcNow().ToUnixTimeMilliseconds(), Label)
        {
            On = () => true,
            FoundOnly = () => foundOnly,
            Units = units,
            StoryFlag = flag => storyFlags.Contains(flag),
        };
        tag = new SkillWeakTag(
            Label, () => inBattle, () => hits.Battle, () => tables, affinities,
            serial => serial switch { FireRow => Fire, IceRow => Ice, _ => null })
        {
            On = () => true,
        };
        units.Ids[Bone] = BoneId;
        units.Ids[Slime] = SlimeId;
        hits.Enemies(0x5000, [Bone, Slime]);
    }

    // Bone (id 1) and id 2 share a name; Bone is weak to Fire and resists Ice. Slime (id 3) is weak to Ice, and its
    // Enemy.TBL flags keep it out of the Analyse-all ability.
    private static EnemyTables Tables()
    {
        int[] maxHp = [110, 1440, 1320, 900];
        var enemy = new byte[maxHp.Length * EnemyTables.EnemyRowSize];
        for (var id = 0; id < maxHp.Length; id++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(enemy.AsSpan(id * EnemyTables.EnemyRowSize + 0x8), (uint)maxHp[id]);
        }
        enemy[SlimeId * EnemyTables.EnemyRowSize] = (byte)KnownAffinities.ExceptedFlag;
        var affinity = new byte[maxHp.Length * EnemyTables.AffinityRowSize];
        affinity[BoneId * EnemyTables.AffinityRowSize + (int)AffinityElement.Fire * 2 + 1] = (byte)AffinityFlags.Weak;
        affinity[BoneId * EnemyTables.AffinityRowSize + (int)AffinityElement.Ice * 2 + 1] = (byte)AffinityFlags.Resist;
        affinity[SlimeId * EnemyTables.AffinityRowSize + (int)AffinityElement.Ice * 2 + 1] = (byte)AffinityFlags.Weak;
        string?[] labels = [null, "EnemyName_Bone", "EnemyName_Bone", "EnemyName_Slime"];
        var ids = new byte[EnemyTables.IdHeaderSize + labels.Length * EnemyTables.IdRowSize];
        "ENEMY\0\0\0"u8.CopyTo(ids);
        BinaryPrimitives.WriteUInt32LittleEndian(ids.AsSpan(8), (uint)labels.Length);
        for (var id = 0; id < labels.Length; id++)
        {
            Convert.FromHexString(MessageLibrary.LabelHash(labels[id] ?? ""))
                .CopyTo(ids, EnemyTables.IdHeaderSize + id * EnemyTables.IdRowSize);
        }
        var skills = new byte[3 * 0x22];
        skills[Fire * 0x22] = (byte)AffinityElement.Fire;
        skills[Ice * 0x22] = (byte)AffinityElement.Ice;
        return EnemyTables.Parse(enemy, affinity, ids, skills)!;
    }

    private void Target(int serial) => tag.Observe(new SerialResolved(serial, TargetNames.NameFlags));

    private string? Row(int rowSerial) => tag.WeakOf(rowSerial, hits.AllEnemies());

    private static int Bit(AffinityElement element) => 1 << (int)element;

    [Fact]
    public void AFoundWeaknessOfTheTargetSaysWeak()
    {
        units.Known[BoneId] = Bit(AffinityElement.Fire) | Bit(AffinityElement.Ice);
        Target(BoneSerial);

        Assert.Equal(SkillWeakTag.Weak, Row(FireRow));
        Assert.Null(Row(IceRow));
    }

    [Fact]
    public void TheTagFollowsTheTarget()
    {
        units.Known[BoneId] = -1;
        units.Known[SlimeId] = -1;
        Target(BoneSerial);
        Target(SlimeSerial);

        Assert.Null(Row(FireRow));
        Assert.Equal(SkillWeakTag.Weak, Row(IceRow));
    }

    [Fact]
    public void AWeaknessNotYetFoundSaysNothingUnlessFoundOnlyIsOff()
    {
        units.Known[BoneId] = Bit(AffinityElement.Ice);
        Target(BoneSerial);
        Assert.Null(Row(FireRow));

        foundOnly = false;
        Assert.Equal(SkillWeakTag.Weak, Row(FireRow));
    }

    [Fact]
    public void AWeaknessKnownBeforeTheBattleByTheAnalyseAllAbilitySaysWeak()
    {
        // #1409: the game's record has no bit for Bone, but the ability's story flag makes every element known.
        units.Known[BoneId] = 0;
        storyFlags.Add(KnownAffinities.AnalyseAllFlag);
        Target(BoneSerial);

        Assert.Equal(SkillWeakTag.Weak, Row(FireRow));
        Assert.Null(Row(IceRow));
    }

    [Fact]
    public void AnUnknownWeaknessOrAnEnemyTheAbilityLeavesOutSaysNothing()
    {
        units.Known[BoneId] = 0;
        units.Known[SlimeId] = 0;
        Target(BoneSerial);
        Assert.Null(Row(FireRow));

        storyFlags.Add(KnownAffinities.AnalyseAllFlag);
        Target(SlimeSerial);
        Assert.Null(Row(IceRow));
    }

    [Fact]
    public void NoTargetANewBattleOrAFetchOutsideBattleSaysNothing()
    {
        units.Known[BoneId] = -1;
        Assert.Null(Row(FireRow));

        inBattle = false;
        Target(BoneSerial);
        Assert.Null(Row(FireRow));

        inBattle = true;
        Target(BoneSerial);
        Assert.Equal(SkillWeakTag.Weak, Row(FireRow));
        hits.Enemies(0x6000, [Bone, Slime]);
        Assert.Null(Row(FireRow));
    }

    [Fact]
    public void WithNoEnemyListedANameWithOneRowStillTellsTheRowAndOneWithTwoDoesNot()
    {
        units.Known[BoneId] = -1;
        units.Known[SlimeId] = -1;
        Target(SlimeSerial);
        Assert.Equal(SkillWeakTag.Weak, tag.WeakOf(IceRow, []));

        // Bone's name has rows 1 and 2.
        Target(BoneSerial);
        Assert.Null(tag.WeakOf(FireRow, []));
    }

    [Fact]
    public void OtherFlagsAndOffSayNothing()
    {
        units.Known[BoneId] = -1;
        tag.Observe(new SerialResolved(BoneSerial, 0));
        Assert.Null(Row(FireRow));

        var off = new SkillWeakTag(_ => "EnemyName_Bone", () => true, () => 0, () => null,
            new EnemyAffinities(() => null, () => 0, () => 0, _ => null), _ => Fire);
        off.Observe(new SerialResolved(BoneSerial, TargetNames.NameFlags));
        Assert.Null(off.WeakOf(FireRow, hits.AllEnemies()));
        Assert.False(off.Listening);
    }

    [Fact]
    public void TheSkillListSaysTheCostThenWeak()
    {
        var additions = new BattleListAdditions();
        additions.Add((serial, _) => serial == FireRow ? "4 MP" : null, () => true);
        Assert.Equal("4 MP", additions.SkillRowOf(FireRow));

        additions.AddWeak(serial => serial is FireRow or IceRow ? SkillWeakTag.Weak : null);
        Assert.Equal("4 MP, Weak", additions.SkillRowOf(FireRow));
        Assert.Equal("Weak", additions.SkillRowOf(IceRow));
        Assert.Null(additions.SkillRowOf(42));
    }

    // #1453: the Synthesis list says Weak after its cost as the skill list does.
    [Fact]
    public void TheSynthesisListSaysItsCostsThenWeak()
    {
        var additions = new BattleListAdditions();
        additions.Add((serial, icons) => serial == FireRow ? (icons ? "2 turn icons, 136 HP" : "4 MP") : null, () => true);
        Assert.Equal("2 turn icons, 136 HP", additions.SynthesisRowOf(FireRow));

        additions.AddWeak(serial => serial is FireRow or IceRow ? SkillWeakTag.Weak : null);
        Assert.Equal("2 turn icons, 136 HP, Weak", additions.SynthesisRowOf(FireRow));
        Assert.Equal("Weak", additions.SynthesisRowOf(IceRow));
        Assert.Null(additions.SynthesisRowOf(42));
    }

    // Each record's table id, and each id's found affinities in the game's record.
    private sealed class Units : IBattleUnits
    {
        public Dictionary<long, int> Ids { get; } = [];

        public Dictionary<int, int> Known { get; } = [];

        public int? Hp(long record) => null;

        public int? Mp(long record) => null;

        public int? TableId(long record) => Ids.TryGetValue(record, out var id) ? id : null;

        public int? KnownAffinities(int tableId) => Known.TryGetValue(tableId, out var mask) ? mask : null;
    }
}
