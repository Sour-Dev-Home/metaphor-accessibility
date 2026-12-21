using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>The battle project's wiring and settings (#784, ADR 0022): the hit lines (#247), the status key and the
/// enemy HP key (#631, #767), and the situation banners (#692). Its controls take each input read after the menus'.
/// </summary>
public sealed class BattleModule : IFeatureModule
{
    public IEnumerable<Enum> Settings => Enum.GetValues<BattleFeature>().Select(feature => (Enum)feature);

    public IEnumerable<SliderLimit> Limits => [BattleStatus.HoldLimit, CommandWheel.HoldLimit, SharedKey.HoldLimit];

    public IEnumerable<SettingChoice> Choices =>
        [BattleChoices.HitSpeech, BattleChoices.HitResult, BattleChoices.PartyDetail];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = context.Settings;
        var log = context.Log;
        // Each hit is spoken through the reader, queued (#247, #631), or each action as one line (#1449).
        var battleSpeech = context.Output(BattleFeature.BattleHits).Reader;
        // The enemy list from the battle's start (#750) and numbers-only hits with a placed sound (#855), each testing.
        HitSpeechLevel HitLevel() => BattleChoices.Level(settings.Current);
        // The two recorded hit sounds of sound set 3 (ADR 0033, #636), read once; missing files play the notes.
        var hitSamples = SoundBank.Load(
            Path.Combine(context.ModFolder, "data", "sounds"), problem => log?.Requested("BattleHits", "sounds: " + problem),
            SampledSounds.BattleFiles);
        // Party members named as the turn lines name them (#1449: "Hulkenberg weak", not "Fourth ally").
        var hitLines = new HitLines(
            battleSpeech, context.Time, context.Names.Character,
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
            // Played with numbers or both, as the hit lines ask for it, and before each action line's damage (#636).
            SlotCue = new PlacedHitCue(
                context.Output(BattleFeature.BattleHits).Cues,
                cue => SampledSounds.For(cue, hitSamples, SampledSounds.On(settings.Current))).Play,
        };
        // The first action lines say "damage" after the number, and a tip explains the line once ever (#1577).
        hitLines.Actions.DamageWords = ActionLines.DamageWordLimit;
        // The action's most notable hit result as a sound after its hit sounds, words, or both (#2284, testing).
        hitLines.Actions.ResultLevel = () => BattleChoices.ResultLevel(settings.Current);
        hitLines.Actions.ResultCue = new HitResultCue(
            context.Output(BattleFeature.BattleHits, BattleFeature.BattleHitSounds).Cues).Play;
        // A muted result sound says nothing, so sounds keeps its words (#2284).
        hitLines.Actions.ResultHeard = result => settings.Current.IsOn(BattleFeature.BattleHits)
            && HitResultCue.Heard(settings.Current, result);
        hitLines.Actions.Tip = () => context.Tips.Say(
            ActionLines.TipId, ActionLines.TipText, context.Output(BattleFeature.BattleActionLines).Now);
        var units = context.Find<IBattleUnits>();
        // The enemy tables from the player's own archive (#164, #166), read off the game's thread on the first input
        // read with affinities or enemy looks on; each enemy's affinities found in play, tracked this game session.
        var enemyTables = new EnemyTableSource(
            context.OpenArchive, line => log?.Requested("EnemyTables", line), context.Background);
        var tableLoad = new EnemyTableLoad(enemyTables);
        context.AddControls(settings.Input(BattleFeature.BattleAffinities, tableLoad));
        context.AddControls(settings.Input(BattleFeature.BattleEnemyLooks, tableLoad));
        // The mod's own descriptions of each enemy's look, by name (#699), shipped in this assembly.
        var looks = EnemyLooks.Embedded();
        var serials = context.Serials;
        string? EnemyLabel(int serial) =>
            serials.InFile(serial, MessageSerials.EnemyNames) ? serials.FindBySerial(serial)?.Label : null;
        var affinities = new EnemyAffinities(
            () => enemyTables.Tables, () => hitLines.Battle, context.Clock, EnemyLabel)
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
        // Dev mode only: each battle's start, enemies and results for the field's trail (#1586).
        var encounter = PlaythroughEvents.In(context) is { } happenings
            ? new EncounterLog(happenings, units, context.ItemName)
            : null;
        if (encounter is not null)
        {
            context.Layouts.Observe(encounter);
        }
        IBattleEnemyObserver[] EnemyObservers(params IBattleEnemyObserver[] first) =>
            encounter is null ? first : [.. first, encounter];
        // #164, testing: a buff or ailment wearing off, who and what from the unit records, in place of its banner; it
        // hears the hits so a hit's own loss isn't taken for one.
        WearOffLines? wearOffs = null;
        // #1971, testing: who a boost or drop landed on, the same way; it hears the hits to wait for an action's last.
        StatChangeLines? statChanges = null;
        // The enemies stunned as a battle starts (#772, #626), testing, from the same list; and a condition a hit gives
        // (#164), testing, labelled as the hit lines label it.
        if (units is not null)
        {
            wearOffs = new WearOffLines(context.BattleParty, units, hitLines, context.BattleScene,
                context.Output(BattleFeature.BattleWearOffs).Reader, context.Time)
            {
                On = () => settings.Current.IsOn(BattleFeature.BattleWearOffs),
                Name = new ConditionNames(context.FilePositions).Name,
            };
            context.AddControls(settings.Input(BattleFeature.BattleWearOffs, wearOffs));
            statChanges = new StatChangeLines(context.BattleParty, units, hitLines, context.BattleScene,
                context.Output(BattleFeature.BattleStatChanges).Reader, context.Time)
            {
                On = () => settings.Current.IsOn(BattleFeature.BattleStatChanges),
            };
            context.AddControls(settings.Input(BattleFeature.BattleStatChanges, statChanges));
            var startStun = new BattleStartStun(
                units, context.Output(BattleFeature.BattleStartStun).Reader, context.Clock);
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
            context.Provide<IBattleHitObserver>(new BattleHitFanOut(hitLines, affinities, conditions, wearOffs, statChanges));
        }
        else
        {
            context.Provide<IBattleEnemyObserver>(
                encounter is null ? hitLines : new BattleEnemyFanOut(hitLines, encounter));
            context.Provide<IBattleHitObserver>(new BattleHitFanOut(hitLines, affinities));
        }
        var (costSource, costLoad) = BattleBannersWiring.Register(context, hitLines, affinities, wearOffs, statChanges);
        var objective = BattleTurnWiring.Register(context, hitLines, units, encounter);
        var battleBindings = settings.Live(BattleBindings.From);
        // The status key acts only in a battle (#631); dev mode logs the scene each press read.
        var status = new BattleStatus(
            context.BattleParty, hitLines, context.BattleScene, battleSpeech, battleBindings, context.Time)
        {
            // The L3 hold time (#941), read on each pad read so a changed file applies at once.
            HoldTime = () => BattleStatus.HoldLimit.From(settings.Current),
            Objective = () => settings.Current.IsOn(BattleFeature.BattleObjective) ? objective.Now() : null,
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
        // The party member keys (#1719), testing: the detail keys write speech.battlePartyDetail, as F2 does; LB is
        // held back for their chords as for the enemy keys' (#811); a slot key the game also uses in a battle shares it by
        // hold or tap (#1739).
        var partyKeys = new PartySlotKeys(
            context.BattleParty, hitLines, context.BattleScene, battleSpeech, settings.Live(PartyKeyBindings.From),
            battleBindings, () => settings.Current, new SettingsEditor(context.SettingsStore, settings).SetAll,
            context.Clock)
        {
            AilmentName = new ConditionNames(context.FilePositions).Name,
            // #1734, testing: the buff stages and turns before the ailments.
            SayBuffs = () => settings.Current.IsOn(BattleFeature.BattlePartyBuffs),
            GameKeys = context.BoundKeys,
            HoldTime = settings.Live(SharedKey.HoldLimit.From),
        };
        context.AddControls(settings.Input(
            BattleFeature.BattleHits, settings.Input(BattleFeature.BattlePartyKeys, partyKeys)));
        context.AddShoulderHold(() =>
            settings.Current.IsOn(BattleFeature.BattleHits) && settings.Current.IsOn(BattleFeature.BattlePartyKeys)
                ? partyKeys.HeldShoulders()
                : 0);
        // The enemy HP keys (#767): K, J and L, and LB with the D-pad, each its own testing feature on top of the hits,
        // so the game keeps F and R3; the menu controls take a key first while a battle list is shown. Dev mode
        // logs each all-enemies press's enemy records for the target read.
        // The target cursor's enemy (#253), testing, which the keys start from.
        // The enemy it moves to is said (#253), testing, from the same reports: no other write to the game.
        var targetLine = new TargetLine(
            hitLines, context.Output(BattleFeature.BattleTargetSpeech).Through(battleSpeech), context.Time)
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
            context.Output(BattleFeature.BattleTargetSpeech).Reader, context.SpeechProgress, context.Time,
            SpeechKind.Target)
        {
            PassOn = () => settings.Current.IsOn(SpeechPolicySetting.Policy),
        };
        var targeted = new TargetedEnemy(hitLines) { Then = targetLine };
        var targetNames = new TargetNames(
            serials, context.Cleaner, context.BattleScene, waitingTarget, context.Clock)
        {
            On = () => settings.Current.IsOn(BattleFeature.BattleTargetSpeech),
            Battle = () => hitLines.Battle,
            PositionOf = serial => affinities.PositionOf(serial, hitLines.AllEnemies()),
            UnitPosition = unit => TargetNames.PlaceOf(hitLines.AllEnemies(), unit),
            SayPositions = new PositionSpeech(() => settings.Current).Say,
            Resolved = hitLines.NameEnemyAt, // #1449: the action lines' exceptions by name.
            Aimed = hitLines.Actions.Aimed, // #1709: the action's start line, "Move on Spear Foe".
            Targeted = targeted.Named, // #1725: the details key says the target said last.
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
        context.Provide<IBattleTargetObserver>(targeted);
        // An enemy's table row's name (#699, #1725), or null when the tables aren't read or don't tell it apart.
        string? RowName(ListedEnemy enemy) =>
            affinities.TableIdOf(enemy) is { } row && enemyTables.Tables?.NameHashOf(row) is { } hash &&
            serials.FindByLabelHash(MessageSerials.EnemyNames, hash) is { } serial
                ? serials.TextOf(serial, context.Cleaner)
                : null;
        // #2001: the hit lines name an enemy the cursor never visited by its row, never by its place alone.
        hitLines.RowName = (record, max) => RowName(new ListedEnemy(string.Empty, record, null, max));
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
            // #1725: named by the cursor, else by its row when no other enemy shares the row's name.
            Name = BattleEnemyHp.Names(hitLines.NameOf, hitLines.AllEnemies, RowName),
            // What the enemy looks like (#699), testing: its table row's name, then the mod's description of it, the
            // row's own by id when it has one.
            Looks = enemy => looks.Line(enemy.Label, RowName(enemy), affinities.TableIdOf(enemy)),
            // #164, testing: the enemy's buffs and ailments now, read from its record as each key is pressed.
            Conditions = units is null
                ? null
                : new EnemyStatus(units, new ConditionNames(context.FilePositions).Name)
                {
                    On = () => settings.Current.IsOn(BattleFeature.BattleEnemyConditions),
                }.Says,
        };
        context.AddControls(settings.Input(BattleFeature.BattleHits, settings.Input(BattleFeature.BattleEnemyLooks,
            new BattleMoreKey(
                enemyHp, () => battleBindings().DetailsKey, context.BattleScene.InBattle,
                () => battleBindings().DetailsSecondKey))));
        context.AddControls(settings.Input(
            BattleFeature.BattleHits, settings.Input(BattleFeature.BattleEnemyKeys, enemyHp.Keyboard)));
        context.AddControls(settings.Input(
            BattleFeature.BattleHits, settings.Input(BattleFeature.BattleEnemyPad, enemyHp.Pad)));
        // The command wheel read aloud on F6, LB with D-pad Left (#252, #2075) and R3 held (#1094), testing, on top of the hits;
        // the R3 hold time read on each pad read.
        var wheel = new CommandWheel(context.BattleScene, battleSpeech, battleBindings, context.Time)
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
                    context.Output(BattleFeature.BattleCommandWheel).Now, context.Time))));
        BattleListsWiring.Register(
            context, hitLines, costSource, costLoad, affinities, enemyTables, tableLoad, EnemyLabel);
        context.AddKeys(BattleKeys.All);
        // The chords' LB is held back until it's let go, then tapped to the game if no chord came (#811).
        context.AddShoulderHold(() =>
            settings.Current.IsOn(BattleFeature.BattleHits) && settings.Current.IsOn(BattleFeature.BattleEnemyPad)
                ? enemyHp.HeldShoulders()
                : 0);
        // The look chord's LB likewise (#1787), behind the look's own setting.
        context.AddShoulderHold(() =>
            settings.Current.IsOn(BattleFeature.BattleHits) && settings.Current.IsOn(BattleFeature.BattleEnemyLooks)
                ? enemyHp.HeldLookShoulders()
                : 0);
        // R3 likewise, tapped to the game (Auto Battle) unless its hold spoke (#1094).
        context.AddShoulderHold(() =>
            settings.Current.IsOn(BattleFeature.BattleHits) && settings.Current.IsOn(BattleFeature.BattleCommandWheel)
                ? wheel.HeldShoulders() | wheel.HeldButtons()
                : 0);
    }
}
