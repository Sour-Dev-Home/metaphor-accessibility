using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>What the camp Skill list adds to a skill from the battle tables, each behind its own testing setting: the
/// cost and a Synthesis's needs (#1104), and "battle only", "passive" or "not enough MP" (#159). Made-up serials,
/// costs and units only.</summary>
[Trait("Category", "Unit")]
public sealed class SkillMenuLookupsTests
{
    private const int Attack = 100;
    private const int Heal = 101;
    private const int Passive = 102;
    private const int Synthesis = 103;
    private const int Protagonist = 1;
    private const int Strohl = 2;
    private const int Gallica = 11;
    private const int LinesFirst = 9441;

    private readonly MessageSerials serials = new([new SerialRange(MessageSerials.ArchetypeNames, LinesFirst, 1)]);
    private readonly BattleListAdditions additions = new();
    private readonly List<PartyMember> members =
    [
        new(0, Protagonist, Hp: 100, HpMax: null, Mp: 40, Flags: 0),
        new(1, Strohl, Hp: 100, HpMax: null, Mp: 3, Flags: 0),
        new(-1, Gallica, Hp: 10, HpMax: null, Mp: 0, Flags: 0),
    ];
    private ModSettings settings = ModSettings.Defaults.WithTesting(true);

    public SkillMenuLookupsTests()
    {
        var messages = new MessageEvents();
        messages.ObserveFiles(serials);
        messages.Compiled(new MessageFileCompiled("EN/message/ATCategoryName.msg", 21,
            "//--------\n@ATCategoryName_01\n{\nSeeker\n<WAIT>\n}"));
        additions.Add((serial, _) => serial == Heal ? "8 MP" : null, () => true);
        additions.AddNeeds(serial => serial == Synthesis ? [new SynthesisNeed([[1]])] : []);
        additions.AddUsableOutsideBattle(serial => serial switch
        {
            Attack => false,
            Heal => true,
            _ => null,
        });
        additions.AddPassive(serial => serial == Passive ? true : serial is Attack or Heal ? false : null);
        additions.AddCostRecords(serial => serial == Heal ? new SkillCost(601, SkillCost.Mp, 0, 8, 0) : null);
    }

    private SkillMenuLookups Lookups(BattleListAdditions? from = null) =>
        new(() => settings, () => from ?? additions, serials, new TextCleaner(TextCleanerRules.None), new FakeParty(members));

    private void Off(string key) =>
        settings = ModSettings.Parse($$"""{ "speech": { "{{key}}": false } }""", SettingCatalogue.Of<CampMenusFeature>(), _ => { })
            .WithTesting(true);

    private sealed class FakeParty(List<PartyMember> members) : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => members;

        public PartyMember? Member(int unit) => members.FirstOrDefault(member => member.Unit == unit);
    }

    [Fact]
    public void EachLookupSaysItsPartWhileItsSettingIsOn()
    {
        var lookups = Lookups();

        Assert.Equal("8 MP", lookups.CostOf(Heal));
        Assert.Equal("Needs a partner from Seeker", lookups.NeedsOf(Synthesis));
        Assert.Equal("battle only", lookups.RefusalOf(Attack, Protagonist));
        Assert.Equal("passive", lookups.RefusalOf(Passive, Protagonist));
        Assert.Equal("not enough MP", lookups.RefusalOf(Heal, Strohl));
        Assert.Null(lookups.RefusalOf(Heal, Protagonist));
    }

    [Fact]
    public void TheRefusalsTestingSettingsSayNothingByDefault()
    {
        settings = ModSettings.Defaults;
        var lookups = Lookups();

        // The cost and Synthesis needs are on by default; the refusals are still being tested.
        Assert.Equal("8 MP", lookups.CostOf(Heal));
        Assert.NotNull(lookups.NeedsOf(Synthesis));
        Assert.Null(lookups.RefusalOf(Attack, Protagonist));
        Assert.Null(lookups.RefusalOf(Heal, Strohl));
    }

    [Fact]
    public void TheCostSettingOffDropsOnlyTheCost()
    {
        Off("skillMenuCosts");
        var lookups = Lookups();

        Assert.Null(lookups.CostOf(Heal));
        Assert.NotNull(lookups.NeedsOf(Synthesis));
        Assert.Equal("battle only", lookups.RefusalOf(Attack, Protagonist));
    }

    [Fact]
    public void TheSynthesisNeedsSettingOffDropsOnlyTheNeeds()
    {
        Off("skillMenuSynthesisNeeds");
        var lookups = Lookups();

        Assert.Null(lookups.NeedsOf(Synthesis));
        Assert.Equal("8 MP", lookups.CostOf(Heal));
    }

    [Fact]
    public void TheBattleOnlySettingOffDropsBattleOnlyAndPassiveButNotTheMp()
    {
        Off("skillMenuBattleOnly");
        var lookups = Lookups();

        Assert.Null(lookups.RefusalOf(Attack, Protagonist));
        Assert.Null(lookups.RefusalOf(Passive, Protagonist));
        Assert.Equal("not enough MP", lookups.RefusalOf(Heal, Strohl));
        Assert.Equal("8 MP", lookups.CostOf(Heal));
    }

    [Fact]
    public void TheNotEnoughMpSettingOffDropsOnlyThat()
    {
        Off("skillMenuNotEnoughMp");
        var lookups = Lookups();

        Assert.Null(lookups.RefusalOf(Heal, Strohl));
        Assert.Equal("battle only", lookups.RefusalOf(Attack, Protagonist));
    }

    // The game's row check gives state 1 before it looks at the cost (0xf31f80), so a battle-only skill never says MP.
    [Fact]
    public void ABattleOnlySkillNeverSaysNotEnoughMp()
    {
        additions.AddCostRecords(_ => new SkillCost(1, SkillCost.Mp, 0, 99, 0));
        Off("skillMenuBattleOnly");

        Assert.Null(Lookups().RefusalOf(Attack, Strohl));
        Assert.Equal("not enough MP", Lookups().RefusalOf(Heal, Strohl));
    }

    [Fact]
    public void NoUnitGallicaOrNoTablesSayNoMp()
    {
        var lookups = Lookups();

        Assert.Null(lookups.RefusalOf(Heal, null));
        Assert.Null(lookups.RefusalOf(Heal, Gallica));
        Assert.Null(lookups.RefusalOf(Heal, 7));
        Assert.Null(Lookups(new BattleListAdditions()).RefusalOf(Heal, Strohl));
    }
}
