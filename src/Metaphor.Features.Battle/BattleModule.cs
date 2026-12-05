using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The battle project's wiring and settings (#784, ADR 0022): the hit lines (#247), the status key and the
/// enemy HP key (#631, #767), and the situation banners (#692). Its controls take each input read after the menus'.
/// </summary>
public sealed class BattleModule : IFeatureModule
{
    public IEnumerable<Enum> Settings => Enum.GetValues<BattleFeature>().Select(feature => (Enum)feature);

    public IEnumerable<SliderLimit> Limits => [BattleStatus.HoldLimit, CommandWheel.HoldLimit];

    public IEnumerable<SettingChoice> Choices => [BattleChoices.HitSpeech];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = context.Settings;
        var log = context.Log;
        // Each hit is spoken through the reader, queued (#247, #631), or each action as one line (#1449).
        var battleSpeech = context.Output(BattleFeature.BattleHits).Reader;
        // The enemy list from the battle's start (#750) and numbers-only hits with a placed sound (#855), each testing.
        HitSpeechLevel HitLevel() => BattleChoices.Level(settings.Current);
        // Each enemy slot's hit sound (#855), generated into data/sounds; read once, only those files. A missing or bad
        // file is said in the dev log and its slot plays the placed hit cue.
        var slotSounds = SoundBank.Load(
            Path.Combine(context.ModFolder, "data", "sounds"),
            problem => log?.Requested("BattleSounds", problem),
            Enumerable.Range(0, PlacedHitCue.SlotSounds).Select(PlacedHitCue.FileName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase));
        // Party members named as the turn lines name them (#1449: "Hulkenberg weak", not "Fourth ally").
        var hitLines = new HitLines(
            battleSpeech, TimeProvider.System, context.Names.Character,
            outcomesOn: () => settings.Current.IsOn(BattleFeature.BattleOutcomes))
        {
            // Only with the hits on, which the action lines speak through, so no name or condition is held unsaid.
            ActionsOn = () => settings.Current.IsOn(BattleFeature.BattleActionLines) &&
                settings.Current.IsOn(BattleFeature.BattleHits),
            ListOn = () => settings.Current.IsOn(BattleFeature.BattleEnemyList),
            ScreenOrderOn = () => settings.Current.IsOn(BattleFeature.BattleScreenOrder),
            StyleOn = () => settings.Current.IsOn(BattleFeature.BattleHitStyle),
            NumbersOnly = () => HitLevel() == HitSpeechLevel.Numbers,
            PlaceSound = () => HitLevel() != HitSpeechLevel.Summary,
            // Played only with numbers or both, as the hit lines ask for it.
            SlotCue = new PlacedHitCue(
                context.Output(BattleFeature.BattleHits).Cues,
                () => settings.Current.IsOn(BattleFeature.BattleHitSlotSounds),
                index => slotSounds.Find(PlacedHitCue.FileName(index))).Play,
        };
        // Each line the battle's speech rules drop unsaid goes to the speech timing log (#1462), as the policy's do.
        void Dropped(Announcement line, string why) => context.Stoppable.Timing.Dropped(line, why);
        hitLines.Actions.Dropped = Dropped;
        // The first action lines say "damage" after the number, and a tip explains the line once ever (#1577).
        hitLines.Actions.DamageWords = ActionLines.DamageWordLimit;
        hitLines.Actions.Tip = () => context.Tips.Say(
            ActionLines.TipId, ActionLines.TipText, context.Output(BattleFeature.BattleActionLines).Now);
        var units = context.Find<IBattleUnits>();
        // The enemy tables from the player's own archive (#164, #166), read off the game's thread on the first input
        // read with affinities or enemy looks on; each enemy's affinities found in play, tracked this game session.
        var enemyTables = new EnemyTableSource(context.OpenArchive, line => log?.Requested("EnemyTables", line));
        var tableLoad = new EnemyTableLoad(enemyTables);
        context.AddControls(settings.Input(BattleFeature.BattleAffinities, tableLoad));
        context.AddControls(settings.Input(BattleFeature.BattleEnemyLooks, tableLoad));
        // The mod's own descriptions of each enemy's look, by name (#699), shipped in this assembly.
        var looks = EnemyLooks.Embedded();
        var serials = context.Serials;
        string? EnemyLabel(int serial) =>
            serials.InFile(serial, MessageSerials.EnemyNames) ? serials.FindBySerial(serial)?.Label : null;
        var affinities = new EnemyAffinities(
            () => enemyTables.Tables, () => hitLines.Battle, () => Environment.TickCount64, EnemyLabel)
        {
            On = () => settings.Current.IsOn(BattleFeature.BattleAffinities),
            FoundOnly = () => settings.Current.IsOn(BattleFeature.BattleAffinitiesFoundOnly),
            Units = units,
            StoryFlag = context.StoryFlag,
            Log = log is null ? null : text => log.Requested("EnemyAffinities", text),
        };
        // The Analyse screen's enemy (#255): its found affinities, behind this project's settings, level and HP.
        context.Find<BattleListAdditions>()?.AddEnemies(serial => affinities.Analysed(serial, hitLines.AllEnemies()));
        // "Battle!" at a non-ambush start (#696), testing; observed before the start stun so it is said first.
        context.Layouts.Observe(new BattleBeginsLine(context.Output(BattleFeature.BattleBegins).Reader));
        // Debug builds only: each battle's start, enemies and results for the field's trail (#1586).
        var encounter = PlaythroughEvents.In(context) is { } happenings
            ? new EncounterLog(happenings, units, context.ItemName)
            : null;
        if (encounter is not null)
        {
            context.Layouts.Observe(encounter);
        }
        IBattleEnemyObserver[] EnemyObservers(params IBattleEnemyObserver[] first) =>
            encounter is null ? first : [.. first, encounter];
        // The enemies stunned as a battle starts (#772, #626), testing, from the same list; and a condition a hit gives
        // (#164), testing, labelled as the hit lines label it.
        if (units is not null)
        {
            var startStun = new BattleStartStun(
                units, context.Output(BattleFeature.BattleStartStun).Reader, () => Environment.TickCount64);
            var conditions = new NewConditions(
                units, context.Output(BattleFeature.BattleConditions).Reader, hitLines.Label)
            {
                Name = new ConditionNames(context.FilePositions).Name,
                InAction = (hit, condition) =>
                    settings.Current.IsOn(BattleFeature.BattleConditions) && hitLines.Actions.Note(hit, condition),
                Log = log is null ? null : text => log.Requested("NewConditions", text),
            };
            context.Layouts.Observe(startStun);
            context.Provide<IBattleEnemyObserver>(new BattleEnemyFanOut(EnemyObservers(hitLines, startStun, conditions)));
            // The hit lines hear each hit first, so a new battle's number is in place when the others hear it.
            context.Provide<IBattleHitObserver>(new BattleHitFanOut(hitLines, affinities, conditions));
        }
        else
        {
            context.Provide<IBattleEnemyObserver>(
                encounter is null ? hitLines : new BattleEnemyFanOut(hitLines, encounter));
            context.Provide<IBattleHitObserver>(new BattleHitFanOut(hitLines, affinities));
        }
        // The skill tables come from the player's own archive, read-only, off the game's thread, on the first input
        // read with the costs or the move names on, so a game the hooks didn't load into never reads it.
        var costSource = new SkillCostSource(
            context.OpenArchive, line => log?.Requested("SkillCosts", line));
        var costLoad = new SkillCostLoad(costSource);
        context.AddControls(settings.Input(BattleFeature.BattleMoveNames, costLoad));
        // The move banner's skill by name (#954), testing, queued behind the hit lines.
        var moveNames = new MoveNames(
            costSource.LabelHashOf, serials, context.Cleaner, context.Output(BattleFeature.BattleMoveNames).Reader)
        {
            InAction = name => settings.Current.IsOn(BattleFeature.BattleMoveNames) && hitLines.Actions.Named(name),
        };
        // The in-turn situation banner, queued behind the hit lines (#692), behind `speech.battleBanners` (#661).
        // The banner's subject (#739), testing: a party member's or enemy's name serial, or a name's text.
        context.Provide(new BattleBanners(
            context.FilePositions, context.Output(BattleFeature.BattleBanners).Reader, context.Cleaner,
            () => Environment.TickCount64)
        {
            SerialName = serial =>
                serials.InFile(serial, MessageSerials.CharacterNames) || serials.InFile(serial, MessageSerials.EnemyNames)
                    ? serials.TextOf(serial, context.Cleaner)
                    : null,
            NamesOn = () => settings.Current.IsOn(BattleFeature.BattleBannerNames),
            // #1385: each action's hits are one hit set, so a new action's replace the last one's still waiting.
            ActionStarted = hitLines.ActionStarted,
            // #1449: an action that hits no number after a situation line ("…is powering up!") leaves its name unsaid.
            SituationSaid = () => hitLines.Actions.BannerSaid(settings.Current.IsOn(BattleFeature.BattleBanners)),
            Moved = skill =>
            {
                affinities.Move(skill);
                moveNames.Moved(skill);
            },
            Item = new ItemBanners(
                id => context.Find<BattleItemNames>()?.NameOf(id), context.Output(BattleFeature.BattleItemBanners).Reader,
                () => Environment.TickCount64).Used,
            Subject = affinities.Named,
            // The stun-skip banner's short line (#772), by the enemy's place among the hit lines' enemies.
            StunLine = serial => affinities.StunLine(serial, hitLines.AllEnemies()),
        });
        // The turn line (#252), polled on each input read from the game data's turn icons, and the ambushed start
        // (#626) and the battle's end (#166) from the layouts' animations, each its own testing setting.
        TurnLine? turnLine = null;
        if (context.Find<IBattleTurnIcons>() is { } turnIcons)
        {
            turnLine = new TurnLine(turnIcons, context.BattleScene, context.Output(BattleFeature.BattleTurnLine).Reader,
                TimeProvider.System)
            {
                // A Debug build logs each icon change read, for #254's unsaid mid-turn gain.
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
                    context.Output(BattleFeature.BattleMemberTurn).Reader, TimeProvider.System)
                {
                    Log = log is null ? null : text => log.Requested("BattleMemberTurn", text),
                    Name = new ConditionNames(context.FilePositions).Name,
                    PanelShown = hitLines.Actions.Ended,
                    PanelReturned = hitLines.Actions.Ended, // #1486: said before the player's menu.
                };
                context.Provide<IBattleCommandPanelObserver>(memberTurn);
                context.AddControls(settings.Input(BattleFeature.BattleMemberTurn, memberTurn));
            }
        }
        var startSpeech = context.Output(BattleFeature.BattleStart).Reader;
        context.Layouts.Observe(new BattleStartLine(startSpeech) { AmbushPlayed = () => turnLine?.Ambushed() });
        // The end layout ends the last action (#1449), observed first so its line comes before "Victory".
        context.Layouts.Observe(hitLines.Actions);
        context.Layouts.Observe(new BattleEndLine(context.Output(BattleFeature.BattleEnd).Reader));
        // The money and MAG a won battle gave (#166), testing, from the purse at its start and end, and with
        // battleRewardExp the party units' EXP rise beside them (#1092). The Victory-time results line's EXP stays
        // unset: the enemy tables' sums weren't it (2026-12-01 by ear), and the units' EXP rises only as the results close.
        // With battleResultsScreen the results screen's own numbers make the line while it is up instead.
        var resultsSpeech = context.Output(BattleFeature.BattleResultsText).Reader;
        var rankUpSpeech = context.Output(BattleFeature.BattleRankUps).Reader;
        var levelUpSpeech = context.Output(BattleFeature.BattleLevelUps).Reader;
        if (context.Find<IBattlePurse>() is { } purse)
        {
            // The spoils' names, from the item tables, else the item names the results screen's fill fetches (#166).
            var spoilNames = new SpoilNames(serials, context.Cleaner, () => Environment.TickCount64, context.ItemName);
            context.Events.ObserveSerials(spoilNames);
            var rewards = new BattleRewards(
                purse, context.Output(BattleFeature.BattleRewards).Reader, TimeProvider.System)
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
            // The results screen's own numbers, as its setup hands them to the layout (#1092).
            context.Provide<IBattleResultsObserver>(
                encounter is null ? rewards : new BattleResultsFanOut(rewards, encounter));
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
                TimeProvider.System)
            {
                Log = log is null ? null : text => log.Requested("MemberLevelUps", text),
            };
            context.Layouts.Observe(levelUps);
            context.AddControls(settings.Input(BattleFeature.BattleLevelUps, levelUps));
            var rankUps = new ArchetypeRankUps(
                unitArchetypes,
                memberName,
                rankUpSpeech,
                TimeProvider.System)
            {
                Log = log is null ? null : text => log.Requested("ArchetypeRankUps", text),
                // The master-bonus lines name the member who mastered through <CHAR_NAME 65535> (#108).
                Mastered = name => context.Names.ContextMember = name,
            };
            context.Layouts.Observe(rankUps);
            context.AddControls(settings.Input(BattleFeature.BattleRankUps, rankUps));
            // ...or, when the watch heard no one master, whoever has since the battle started (#107).
            context.Names.ContextMemberNow = rankUps.MasteredSinceStart;
        }
        // The results screen's text (#921), testing, after the results line.
        var resultsText = new BattleResultsText(
            serials, context.Cleaner, resultsSpeech,
            () => Environment.TickCount64)
        {
            On = () => settings.Current.IsOn(BattleFeature.BattleResultsText),
        };
        context.Layouts.Observe(resultsText);
        context.Events.ObserveSerials(resultsText);
        // Leaving the battle scene ends the battle, so the next one numbers its enemies afresh (#750).
        context.AddControls(settings.Input(
            BattleFeature.BattleNumberReset, new BattleEnds(hitLines, context.BattleScene, TimeProvider.System)));
        var battleBindings = settings.Live(BattleBindings.From);
        // The status key acts only in a battle (#631); a Debug build logs the scene each press read.
        var status = new BattleStatus(
            context.BattleParty, hitLines, context.BattleScene, battleSpeech, battleBindings, TimeProvider.System)
        {
            // The L3 hold time (#941), read on each pad read so a changed file applies at once.
            HoldTime = () => BattleStatus.HoldLimit.From(settings.Current),
        };
        context.AddControls(settings.Input(BattleFeature.BattleHits, status));
        // L3 is held back until it's let go, then tapped to the game (Retry) unless a hold spoke (#925).
        context.AddShoulderHold(() => settings.Current.IsOn(BattleFeature.BattleHits) ? status.HeldButtons() : 0);
        // The HP and MP key (#692), testing, on top of the hits.
        context.AddControls(settings.Input(
            BattleFeature.BattleHits,
            settings.Input(
                BattleFeature.BattleHpMp,
                new BattleHpMp(context.BattleParty, hitLines, context.BattleScene, battleSpeech, battleBindings))));
        // The enemy HP keys (#767): K, J and L, and LB with the D-pad, each its own testing feature on top of the hits,
        // so the game keeps F and R3; the menu controls take a key first while a battle list is shown. A Debug build
        // logs each all-enemies press's enemy records for the target read.
        // The target cursor's enemy (#253), testing, which the keys start from.
        // The enemy it moves to is said (#253), testing, from the same reports: no other write to the game.
        var targetLine = new TargetLine(
            hitLines, context.Output(BattleFeature.BattleTargetSpeech).Through(battleSpeech), TimeProvider.System)
        {
            On = () => settings.Current.IsOn(BattleFeature.BattleHits) &&
                settings.Current.IsOn(BattleFeature.BattleEnemyList) &&
                settings.Current.IsOn(BattleFeature.BattleTargetSpeech),
            SayPositions = new PositionSpeech(() => settings.Current).Say,
            Affinities = affinities.Says,
        };
        // Said by the enemy name the battle fetches for the target (#253), the only target read so far.
        // Its own reader, so it needs no other battle setting.
        // Queued behind other speech, never cutting it, and replaced by a newer move while waiting; with the speech
        // policy on, the policy does the waiting, and a move cuts the target line before it (#1448).
        var waitingTarget = new WaitingLine(
            context.Output(BattleFeature.BattleTargetSpeech).Reader, context.Stoppable.Progress, TimeProvider.System,
            SpeechKind.Target)
        {
            PassOn = () => settings.Current.IsOn(SpeechPolicySetting.Policy),
        };
        var targetNames = new TargetNames(
            serials, context.Cleaner, context.BattleScene, waitingTarget, () => Environment.TickCount64)
        {
            On = () => settings.Current.IsOn(BattleFeature.BattleTargetSpeech),
            Battle = () => hitLines.Battle,
            PositionOf = serial => affinities.PositionOf(serial, hitLines.AllEnemies()),
            UnitPosition = unit => TargetNames.PlaceOf(hitLines.AllEnemies(), unit),
            SayPositions = new PositionSpeech(() => settings.Current).Say,
            Resolved = hitLines.NameEnemyAt, // #1449: the action lines' exceptions by name.
            // #1486: "All 3 enemies", only with the enemy list on, so an enemy not yet hit is counted.
            Standing = () => hitLines.ListOn() ? hitLines.AllEnemies().Count(enemy => enemy.Hp is not 0) : 0,
            // Same-named enemies too, by the focused skill's table record
            // (docs/findings/skill-target-count-from-skill-table.md).
            TargetsAll = () => context.Find<BattleListAdditions>()?.FocusedSkill is { } skill &&
                serials.FindBySerial(skill)?.Label is { } label &&
                costSource.TargetsAll(MessageLibrary.LabelHash(label)) == true,
        };
        context.Events.ObserveSerials(targetNames);
        context.Provide(targetNames);
        var targeted = new TargetedEnemy(hitLines) { Then = targetLine };
        context.Provide<IBattleTargetObserver>(targeted);
        var enemyHp = new BattleEnemyHp(
            battleBindings, hitLines, context.BattleScene, battleSpeech,
            log is null ? null : text => log.Requested("BattleDetails", text))
        {
            ListOn = () => settings.Current.IsOn(BattleFeature.BattleEnemyList),
            Target = targeted,
            TargetOn = () => settings.Current.IsOn(BattleFeature.BattleEnemyTarget),
            SayPositions = new PositionSpeech(() => settings.Current).Say,
            Units = units,
            Affinities = affinities.Says,
            // What the enemy looks like (#699), testing: its table row's name, then the mod's description of it, the
            // row's own by id when it has one.
            Looks = enemy =>
            {
                var id = affinities.TableIdOf(enemy);
                var name = id is { } row && enemyTables.Tables?.NameHashOf(row) is { } hash &&
                    serials.FindByLabelHash(MessageSerials.EnemyNames, hash) is { } serial
                        ? serials.TextOf(serial, context.Cleaner)
                        : null;
                return looks.Line(enemy.Label, name, id);
            },
        };
        context.AddControls(settings.Input(
            BattleFeature.BattleHits, settings.Input(BattleFeature.BattleEnemyLooks, enemyHp.Look)));
        context.AddControls(settings.Input(
            BattleFeature.BattleHits, settings.Input(BattleFeature.BattleEnemyKeys, enemyHp.Keyboard)));
        context.AddControls(settings.Input(
            BattleFeature.BattleHits, settings.Input(BattleFeature.BattleEnemyPad, enemyHp.Pad)));
        // The command wheel read aloud on F6, LB with D-pad Up (#252) and R3 held (#1094), testing, on top of the hits;
        // the R3 hold time read on each pad read.
        var wheel = new CommandWheel(context.BattleScene, battleSpeech, battleBindings, TimeProvider.System)
        {
            HoldTime = () => CommandWheel.HoldLimit.From(settings.Current),
            MenuOpen = ShoulderTaps.MenuOpen(context.Screens, context.Cursors),
            KeyNames = context.BoundKeys,
        };
        context.AddControls(settings.Input(
            BattleFeature.BattleHits, settings.Input(BattleFeature.BattleCommandWheel, wheel)));
        // The first battle's tip on the wheel and the R3 hold (#1099), queued, with the wheel.
        context.AddControls(settings.Input(
            BattleFeature.BattleHits, settings.Input(
                BattleFeature.BattleCommandWheel,
                new FirstBattleTip(
                    context.BattleScene, context.Tips, () => settings.Current,
                    context.Output(BattleFeature.BattleCommandWheel).Now, TimeProvider.System))));
        BattleListsWiring.Register(
            context, hitLines, costSource, costLoad, affinities, enemyTables, tableLoad, EnemyLabel);
        context.AddKeys(BattleKeys.All);
        // The chords' LB is held back until it's let go, then tapped to the game if no chord came (#811).
        context.AddShoulderHold(() =>
            settings.Current.IsOn(BattleFeature.BattleHits) && settings.Current.IsOn(BattleFeature.BattleEnemyPad)
                ? enemyHp.HeldShoulders()
                : 0);
        // R3 likewise, tapped to the game (Auto Battle) unless its hold spoke (#1094).
        context.AddShoulderHold(() =>
            settings.Current.IsOn(BattleFeature.BattleHits) && settings.Current.IsOn(BattleFeature.BattleCommandWheel)
                ? wheel.HeldShoulders() | wheel.HeldButtons()
                : 0);
    }
}
