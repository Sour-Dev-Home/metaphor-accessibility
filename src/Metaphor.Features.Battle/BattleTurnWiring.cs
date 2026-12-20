using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Features;

namespace Metaphor.Features.Battle;

/// <summary>Wires the turn line, each member's turn, the battle's objective and the start and end lines for
/// <see cref="BattleModule"/> (#252, #626, #166, #2024).</summary>
internal static class BattleTurnWiring
{
    /// <summary>Returns the battle's objective, which the status key says at the end of its line.</summary>
    internal static BattleObjective Register(
        FeatureContext context, HitLines hitLines, IBattleUnits? units, EncounterLog? encounter)
    {
        var settings = context.Settings;
        var log = context.Log;
        // Each line the battle's speech rules drop unsaid goes to the speech timing log (#1462), as the policy's do.
        void Dropped(Announcement line, string why) => context.Stoppable.Timing.Dropped(line, why);
        // The turn line (#252), polled on each input read from the game data's turn icons, and the ambushed start
        // (#626) and the battle's end (#166) from the layouts' animations, each its own testing setting.
        TurnLine? turnLine = null;
        if (context.Find<IBattleTurnIcons>() is { } turnIcons)
        {
            turnLine = new TurnLine(turnIcons, context.BattleScene, context.Output(BattleFeature.BattleTurnLine).Reader,
                context.Time)
            {
                // Dev mode logs each icon change read, for #254's unsaid mid-turn gain.
                Log = log is null ? null : text => log.Requested("BattleTurnIcons", text),
                GainsOn = () => settings.Current.IsOn(BattleFeature.BattleTurnGains),
                // #1449: a turn's start ends the last action, whose line it waits behind; an ambush's first enemy
                // turn is left to "Ambushed", and said if no wipe comes.
                TurnStarting = hitLines.Actions.TurnStarted, // #1486: or keeps one awaiting its hits, its line behind.
                WaitsForActions = hitLines.ActionsOn,
                HeldByActions = hitLines.Actions.HoldBehind,
                AmbushSaysIt = () => hitLines.ActionsOn() && settings.Current.IsOn(BattleFeature.BattleStart),
                Dropped = Dropped,
            };
            context.AddControls(settings.Input(BattleFeature.BattleTurnLine, turnLine));
            // Each member's turn (#252), testing, as the command panel hook sees the panel open for them.
            if (units is not null)
            {
                var memberTurn = new MemberTurnLine(context.BattleParty, units, turnIcons, context.Names.Character,
                    context.Output(BattleFeature.BattleMemberTurn).Reader, context.Time)
                {
                    Log = log is null ? null : text => log.Requested("BattleMemberTurn", text),
                    Name = new ConditionNames(context.FilePositions).Name,
                    PanelShown = hitLines.Actions.MemberTurn, // #1709: and forgets a target aimed before it.
                    PanelReturned = hitLines.Actions.Ended, // #1486: said before the player's menu.
                    CommandRan = hitLines.Actions.CommandRan, // #2131: an attack with no banner is this member's.
                };
                // Its panels are polled only while it's on, so its guess of the guest is too.
                hitLines.Actions.Unpanelled = () =>
                    settings.Current.IsOn(BattleFeature.BattleMemberTurn) ? memberTurn.Unpanelled() : null;
                context.Provide<IBattleCommandPanelObserver>(memberTurn);
                context.AddControls(settings.Input(BattleFeature.BattleMemberTurn, memberTurn));
            }
        }
        // The battle's own objective (#2024), testing: after the turn line, and again at the end of the status key's line.
        var objective = new BattleObjective(context.MissionKind, context.StoryFlag, context.Library, context.Cleaner);
        if (context.Find<IBattleTurnIcons>() is { } objectiveIcons)
        {
            context.AddControls(settings.Input(BattleFeature.BattleObjective, new BattleObjectiveLine(
                objective, objectiveIcons, context.BattleScene, context.Output(BattleFeature.BattleObjective).Reader,
                context.Time)
            {
                HeldByActions = hitLines.Actions.HoldBehind,
                Log = log is null ? null : text => log.Requested("BattleObjective", text),
            }));
        }
        var startSpeech = context.Output(BattleFeature.BattleStart).Reader;
        context.Layouts.Observe(new BattleStartLine(startSpeech) { AmbushPlayed = () => turnLine?.Ambushed() });
        // The end layout ends the last action (#1449), observed first so its line comes before "Victory".
        context.Layouts.Observe(hitLines.Actions);
        context.Layouts.Observe(new BattleEndLine(context.Output(BattleFeature.BattleEnd).Reader));
        BattleResultsWiring.Register(context, hitLines, encounter);
        return objective;
    }
}
