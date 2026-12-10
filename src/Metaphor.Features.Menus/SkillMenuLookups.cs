using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>What the camp Skill list (<see cref="SkillFocus"/>) adds to a skill from the battle skill list's tables
/// (<see cref="BattleListAdditions"/>), each behind its own testing setting: the cost (#1104), a Synthesis's partner
/// needs (#1104), and why the game refuses the skill here (#159).</summary>
/// <remarks>The refusal follows the row state the list's check <c>0xf31f80</c> gives on build 548ddc95 (Steam
/// 18330018): 1, which comes first, for a skill that can't be used outside battle, and a passive; 2 when
/// <c>0x3835e0</c> refuses it for the unit now, of which only "not enough MP" is said
/// (docs/findings/skill-usable-outside-battle-static.md). That the check gives a party member state 2 at all, by its
/// unit's <c>u16 +0x4</c> being 1, is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
public sealed class SkillMenuLookups
{
    /// <summary>What a skill the game won't let be used outside battle says after its cost (#159).</summary>
    public const string BattleOnlyWords = "battle only";

    /// <summary>What a passive skill says after its name (#159).</summary>
    public const string PassiveWords = "passive";

    // Gallica's unit: her record holds placeholders (level 1, 10 HP, 100 MP), as the Party screen found (PartyFocus).
    private const int GallicaUnit = 11;

    private readonly Func<ModSettings> settings;
    private readonly Func<BattleListAdditions?> additions;
    private readonly MessageSerials serials;
    private readonly TextCleaner cleaner;
    private readonly IBattleParty? party;

    public SkillMenuLookups(Func<ModSettings> settings, Func<BattleListAdditions?> additions, MessageSerials serials,
        TextCleaner cleaner, IBattleParty? party)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(additions);
        ArgumentNullException.ThrowIfNull(serials);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.settings = settings;
        this.additions = additions;
        this.serials = serials;
        this.cleaner = cleaner;
        this.party = party;
    }

    /// <summary>The skill's cost from its name's serial, as the battle list says it without turn icons, while
    /// <see cref="CampMenusFeature.SkillMenuCosts"/> is on.</summary>
    public string? CostOf(int name) =>
        On(CampMenusFeature.SkillMenuCosts) ? additions()?.CostOf(name, turnIcons: false) : null;

    /// <summary>A Synthesis's partner needs from its name's serial (<see cref="SynthesisPartners"/>), while
    /// <see cref="CampMenusFeature.SkillMenuSynthesisNeeds"/> is on.</summary>
    public string? NeedsOf(int name) =>
        On(CampMenusFeature.SkillMenuSynthesisNeeds) && additions() is { } found
            ? SynthesisPartners.Says(found.NeedsOf(name), serials, cleaner)
            : null;

    /// <summary>Why the game refuses the skill named by serial <paramref name="name"/> on the camp list, for the
    /// character whose unit is <paramref name="unit"/>: "passive" or "battle only" while
    /// <see cref="CampMenusFeature.SkillMenuBattleOnly"/> is on, else "not enough MP" while
    /// <see cref="CampMenusFeature.SkillMenuNotEnoughMp"/> is on and the unit's MP now is under the skill's cost
    /// (<see cref="SkillCost.OutOfMp"/>). Null when it isn't refused, or isn't known to be.</summary>
    public string? RefusalOf(int name, int? unit)
    {
        if (additions() is not { } found)
        {
            return null;
        }
        var usable = found.UsableOutsideBattle(name);
        if (On(CampMenusFeature.SkillMenuBattleOnly))
        {
            if (found.Passive(name) == true)
            {
                return PassiveWords;
            }
            if (usable == false)
            {
                return BattleOnlyWords;
            }
        }
        return usable == true && On(CampMenusFeature.SkillMenuNotEnoughMp) && unit is { } member
            && member != GallicaUnit && party?.Member(member) is { Mp: { } mp, Flags: { } flags }
            && found.CostRecordOf(name) is { } cost && cost.OutOfMp(mp, flags)
                ? SkillCost.RefusalOf(SkillCost.RefusedMp)
                : null;
    }

    private bool On(CampMenusFeature feature) => settings().IsOn(feature);
}
