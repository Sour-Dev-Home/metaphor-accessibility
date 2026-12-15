using Metaphor.Core;
using Metaphor.Core.Battle;
using Metaphor.Core.Features;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle;

/// <summary>Wires what a won battle says afterwards (the results line, rank-ups, level-ups and the results screen's
/// text) and the battle's end, for <see cref="BattleModule"/>.</summary>
internal static class BattleResultsWiring
{
    internal static void Register(FeatureContext context, HitLines hitLines, EncounterLog? encounter)
    {
        var settings = context.Settings;
        var log = context.Log;
        var serials = context.Serials;
        // The money and MAG a won battle gave (#166), testing, from the purse at its start and end, and with
        // battleRewardExp the party units' EXP rise beside them (#1092). The Victory-time results line's EXP stays
        // unset: the enemy tables' sums weren't it (2026-12-01 by ear), and the units' EXP rises only as the results close.
        // With battleResultsScreen the results screen's own numbers make the line while it is up instead.
        var resultsSpeech = context.Output(BattleFeature.BattleResultsText).Reader;
        var rankUpSpeech = context.Output(BattleFeature.BattleRankUps).Reader;
        var levelUpSpeech = context.Output(BattleFeature.BattleLevelUps).Reader;
        List<IBattleResultsObserver> resultsObservers = [];
        // What a win leaves watching, ended before another save loads (#1970).
        List<Action> watches = [];
        if (context.Find<IBattlePurse>() is { } purse)
        {
            // The spoils' names, from the item tables, else the item names the results screen's fill fetches (#166).
            var spoilNames = new SpoilNames(serials, context.Cleaner, context.Clock, context.ItemName);
            context.Events.ObserveSerials(spoilNames);
            var rewards = new BattleRewards(
                purse, context.Output(BattleFeature.BattleRewards).Reader, context.Time)
            {
                Spoils = spoilNames,
                ExpOn = () => settings.Current.IsOn(BattleFeature.BattleRewardExp),
                ScreenOn = () => settings.Current.IsOn(BattleFeature.BattleResultsScreen),
                Party = context.Find<IPartyExp>(),
                On = () => settings.Current.IsOn(BattleFeature.BattleRewards),
                Log = log is null ? null : text => log.Requested("BattleRewards", text),
                // The screen ends the last action, so a story fight's killing blow isn't said after the level-ups.
                ScreenOpened = hitLines.Actions.Ended,
            };
            // Observed before the results text, so a line it holds for "Victory" finds the results line waiting.
            context.Layouts.Observe(rewards);
            watches.Add(rewards.Forget);
            // The results screen's own numbers, as its setup hands them to the layout (#1092).
            resultsObservers.Add(rewards);
            if (encounter is not null)
            {
                resultsObservers.Add(encounter);
            }
            context.AddControls(settings.Input(BattleFeature.BattleRewards, rewards));
            resultsSpeech = rewards.Behind(resultsSpeech);
            // Rank-ups come after the results line, whichever reaches the announcer first (#1092).
            rankUpSpeech = rewards.Behind(rankUpSpeech);
            levelUpSpeech = rewards.Behind(levelUpSpeech);
            // The repeat key says the results line while the screen is up (#1092).
            context.Provide(new BattleResultsOnScreen(
                () => settings.Current.IsOn(BattleFeature.BattleRewards) ? rewards.OnScreen : null));
        }
        // The archetype rank-up screen after a win (#1093), testing, from the units' ranks at its start and end; unit 1
        // is the protagonist, who goes by the name typed for him (MemberRanks).
        if (context.Find<IUnitArchetypes>() is { } unitArchetypes)
        {
            Func<int, string?> memberName = unit => unit == 1
                ? context.Names.Typed(TypedName.Hero) ?? context.Names.Character(unit)
                : context.Names.Character(unit);
            // Level-ups (#166), testing, from the units' levels at the battle's start and end, the same units the
            // ranks are read for. Their input reads come first, so on the read where both rise they are said first, as
            // the level-up screen comes before the rank-up one [NEEDS VERIFICATION].
            var levelUps = new MemberLevelUps(
                unit => context.BattleParty.Member(unit)?.Level,
                unitArchetypes.LastUnit,
                memberName,
                levelUpSpeech,
                context.Time)
            {
                Log = log is null ? null : text => log.Requested("MemberLevelUps", text),
            };
            context.Layouts.Observe(levelUps);
            context.AddControls(settings.Input(BattleFeature.BattleLevelUps, levelUps));
            var rankUps = new ArchetypeRankUps(
                unitArchetypes,
                memberName,
                rankUpSpeech,
                context.Time)
            {
                Log = log is null ? null : text => log.Requested("ArchetypeRankUps", text),
                // The master-bonus lines name the member who mastered through <CHAR_NAME 65535> (#108).
                Mastered = name => context.Names.ContextMember = name,
            };
            context.Layouts.Observe(rankUps);
            context.AddControls(settings.Input(BattleFeature.BattleRankUps, rankUps));
            // ...or, when the watch heard no one master, whoever has since the battle started (#107).
            context.Names.ContextMemberNow = rankUps.MasteredSinceStart;
            // A results screen starts both watches when no "Victory" did (#1765: a boss fight played none).
            resultsObservers.Add(levelUps);
            resultsObservers.Add(rankUps);
            watches.Add(levelUps.Forget);
            watches.Add(rankUps.Forget);
        }
        if (watches.Count > 0)
        {
            var forgets = new LoadForgetsTheWin(watches);
            context.Screens.Observe(forgets);
            context.Layouts.Observe(forgets);
        }
        if (resultsObservers.Count > 0)
        {
            context.Provide<IBattleResultsObserver>(resultsObservers.Count == 1
                ? resultsObservers[0]
                : new BattleResultsFanOut([.. resultsObservers]));
        }
        // The results screen's text (#921), testing, after the results line.
        var resultsText = new BattleResultsText(
            serials, context.Cleaner, resultsSpeech,
            context.Clock)
        {
            On = () => settings.Current.IsOn(BattleFeature.BattleResultsText),
        };
        context.Layouts.Observe(resultsText);
        context.Events.ObserveSerials(resultsText);
        // Leaving the battle scene ends the battle, so the next one numbers its enemies afresh (#750).
        context.AddControls(settings.Input(
            BattleFeature.BattleNumberReset, new BattleEnds(hitLines, context.BattleScene, context.Time)));
    }
}
