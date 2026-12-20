using Metaphor.Core.Battle;
using Metaphor.Core.Features;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Battle;

/// <summary>Wires the move names and the in-turn situation banner for <see cref="BattleModule"/> (#954, #692): the skill
/// tables' lazy load, the move banner's skill by name, Auto Battle and retry lines, and the banner with its fan-outs.</summary>
internal static class BattleBannersWiring
{
    internal static (SkillCostSource Source, SkillCostLoad Load) Register(
        FeatureContext context, HitLines hitLines, EnemyAffinities affinities, WearOffLines? wearOffs,
        StatChangeLines? statChanges)
    {
        var settings = context.Settings;
        var log = context.Log;
        var serials = context.Serials;
        // The skill tables come from the player's own archive, read-only, off the game's thread, on the first input
        // read with the costs or the move names on, so a game the hooks didn't load into never reads it.
        var costSource = new SkillCostSource(
            context.OpenArchive, line => log?.Requested("SkillCosts", line), context.Background);
        var costLoad = new SkillCostLoad(costSource);
        context.AddControls(settings.Input(BattleFeature.BattleMoveNames, costLoad));
        // The move banner's skill by name (#954), testing, queued behind the hit lines.
        var moveNames = new MoveNames(
            costSource.LabelHashOf, serials, context.Cleaner, context.Output(BattleFeature.BattleMoveNames).Reader)
        {
            InAction = name => settings.Current.IsOn(BattleFeature.BattleMoveNames) && hitLines.Actions.Named(name),
        };
        // Auto Battle's start with its tactic and stop (#257) and a retry's turn (#262), each testing, from the round.
        context.Provide<IBattleRoundObserver>(new BattleRoundFanOut(
            new AutoBattleLine(context.Output(BattleFeature.BattleAutoBattle).Reader)
            {
                On = () => settings.Current.IsOn(BattleFeature.BattleAutoBattle),
                Tactic = AutoBattleLine.TacticOf(context.BattleParty, serials, context.Cleaner),
            },
            new RetryLine(context.Output(BattleFeature.BattleRetry).Reader, context.Clock)
            {
                On = () => settings.Current.IsOn(BattleFeature.BattleRetry),
                Log = log is null ? null : text => log.Requested("RetryLine", text),
            }));
        // The in-turn situation banner, queued behind the hit lines (#692), behind `speech.battleBanners` (#661).
        // The banner's subject (#739), testing: a party member's or enemy's name serial, or a name's text.
        context.Provide(new BattleBanners(
            context.FilePositions, context.Output(BattleFeature.BattleBanners).Reader, context.Cleaner,
            context.Clock)
        {
            SerialName = serial =>
                serials.InFile(serial, MessageSerials.CharacterNames) || serials.InFile(serial, MessageSerials.EnemyNames)
                    ? serials.TextOf(serial, context.Cleaner)
                    : null,
            NamesOn = () => settings.Current.IsOn(BattleFeature.BattleBannerNames),
            // #1385: each action's hits are one hit set, so a new action's replace the last one's still waiting.
            ActionStarted = attack =>
            {
                // The last action's line, then who its boosts landed on; a basic attack's is named at its hit (#2146).
                hitLines.ActionStarted(attack);
                statChanges?.ActionStarted();
            },
            // #1449: an action that hits no number after a situation line ("…is powering up!") leaves its name unsaid.
            SituationSaid = () => hitLines.Actions.BannerSaid(settings.Current.IsOn(BattleFeature.BattleBanners)),
            Moved = skill =>
            {
                affinities.Move(skill);
                moveNames.Moved(skill);
            },
            Item = new ItemBanners(
                id => context.Find<BattleItemNames>()?.NameOf(id), context.Output(BattleFeature.BattleItemBanners).Reader,
                context.Clock).Used,
            Subject = affinities.Named,
            // The stun-skip banner's short line (#772), by the enemy's place among the hit lines' enemies.
            StunLine = serial => affinities.StunLine(serial, hitLines.AllEnemies()),
            WearOff = (label, said) => wearOffs?.Banner(label, said) == true,
            StatChange = (label, said) => statChanges?.Banner(label, said) == true,
        });
        return (costSource, costLoad);
    }
}
