using Metaphor.Core.Battle;
using Metaphor.Core.Features;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle;

/// <summary>Wires what the battle project adds to the menus' battle lists, and the Party screen, for
/// <see cref="BattleModule"/>.</summary>
internal static class BattleListsWiring
{
    // The skill lists' costs (#692 (b)) and Weak tag (#165) and the Synthesis list (#260), which the menus' battle lists
    // speak; the Party screen (#258) and the Formation watch (#259). Each its own setting.
    internal static void Register(
        FeatureContext context, HitLines hitLines, SkillCostSource costSource, SkillCostLoad costLoad,
        EnemyAffinities affinities, EnemyTableSource enemyTables, EnemyTableLoad tableLoad,
        Func<int, string?> enemyLabel)
    {
        var settings = context.Settings;
        var log = context.Log;
        var serials = context.Serials;
        var costs = new SkillCostLines(
            serial => serials.FindBySerial(serial)?.Label, costSource.CostOf,
            () => settings.Current.IsOn(BattleFeature.BattleSkillCosts))
        {
            Log = log is null ? null : text => log.Requested("SkillCost", text),
            // The skill and Synthesis lists' HP percent as the HP they show (#924, #1486): the acting member's max HP,
            // in battle only, so the camp's skill list never takes the last battle's member.
            ActingMaxHp = () => (context.Find<IBattleCommandPanelObserver>() as MemberTurnLine)?.ActingMaxHp(),
            InBattle = context.BattleScene.InBattle,
        };
        context.AddControls(settings.Input(BattleFeature.BattleSkillCosts, costLoad));
        var additions = context.Find<BattleListAdditions>();
        additions?.Add(costs.CostOf, () => settings.Current.IsOn(BattleFeature.BattleSynthesis));
        // A Synthesis's partner needs (#1104), from the same tables; the camp Skill list's details key says them.
        additions?.AddNeeds(serial => serials.FindBySerial(serial)?.Label is { } label
            ? costSource.NeedsOf(MessageLibrary.LabelHash(label))
            : []);
        // Whether a skill can be used outside battle (#159), from the same tables; the camp Skill list says "battle only".
        additions?.AddUsableOutsideBattle(serial => serials.FindBySerial(serial)?.Label is { } label
            ? costSource.UsableOutsideBattle(MessageLibrary.LabelHash(label))
            : null);
        additions?.AddPassive(serial => serials.FindBySerial(serial)?.Label is { } label
            ? costSource.Passive(MessageLibrary.LabelHash(label))
            : null);
        additions?.AddCostRecords(serial => serials.FindBySerial(serial)?.Label is { } label
            ? costSource.CostOf(MessageLibrary.LabelHash(label))
            : null);
        // The Weak tag needs both tables: the skill's element and the target's affinities.
        var weakTag = new SkillWeakTag(
            enemyLabel, context.BattleScene.InBattle, () => hitLines.Battle, () => enemyTables.Tables, affinities,
            serial => serials.FindBySerial(serial)?.Label is { } label
                ? costSource.CostOf(MessageLibrary.LabelHash(label))?.Id
                : null)
        {
            On = () => settings.Current.IsOn(BattleFeature.BattleSkillWeak),
        };
        context.Events.ObserveSerials(weakTag);
        context.AddControls(settings.Input(BattleFeature.BattleSkillWeak, costLoad));
        context.AddControls(settings.Input(BattleFeature.BattleSkillWeak, tableLoad));
        additions?.AddWeak(serial => weakTag.WeakOf(serial, hitLines.AllEnemies()));
        RegisterParty(context, hitLines);
    }

    private static void RegisterParty(FeatureContext context, HitLines hitLines)
    {
        var settings = context.Settings;
        var log = context.Log;
        var serials = context.Serials;
        var partyScreen = new PartyScreenFocus(
            serials, context.Cleaner, context.BattleParty,
            context.Output(BattleFeature.BattlePartyScreen).Reader, context.Clock)
        {
            ProtagonistName = () => context.Names.Typed(TypedName.Hero),
            Log = log is null ? null : text => log.Requested("BattlePartyScreen", text),
        };
        context.Screens.Observe(partyScreen);
        context.Events.ObserveSerials(partyScreen);
        // The reserve list it swaps from (#922), with the same setting.
        var reserveScreen = new ReserveScreenFocus(
            serials, context.Cleaner, context.Output(BattleFeature.BattlePartyScreen).Reader,
            context.Clock)
        {
            // Each named row's HP, MP and row (#1102), while tested.
            Party = context.BattleParty,
            HealthOn = () => settings.Current.IsOn(BattleFeature.BattleReserveHealth),
            Log = log is null ? null : text => log.Requested("BattlePartyScreen", text),
        };
        context.Screens.Observe(reserveScreen);
        context.Events.ObserveSerials(reserveScreen);
        // LB or RB toggling the focused member's row (#1669).
        var rowToggles = new RowToggleLine(
            context.BattleParty, context.Output(BattleFeature.BattlePartyScreen).Reader,
            context.Clock, () => partyScreen.FocusedUnit ?? reserveScreen.FocusedUnit);
        context.AddControls(settings.Input(BattleFeature.BattlePartyScreen, rowToggles));
        var formation = new FormationWatch(
            context.BattleParty, context.BattleScene,
            context.Output(BattleFeature.BattleFormation).Reader, context.Time,
            (slot, unit, rest) => partyScreen.NameOf(unit) is { } name
                ? $"{name}, {rest}"
                : hitLines.MemberSays(slot, unit, rest))
        {
            Log = log is null ? null : text => log.Requested("BattleFormation", text),
            // The member a swap took out, by the name the Party screen last fetched for them (#258).
            NameOf = partyScreen.NameOf,
            // The Party screen's toggle line said the row itself (#1669).
            RowSaidElsewhere = rowToggles.SaidRecently,
            // Only a flip after the player's Formation press is said (#2145).
            GameKeys = context.BoundKeys,
        };
        // The banners leave the stance banner after a row line to it (#2145).
        if (context.Find<BattleBanners>() is { } banners)
        {
            banners.RowSaid = formation.RowSaidRecently;
        }
        context.AddControls(settings.Input(BattleFeature.BattleFormation, formation));
    }
}
