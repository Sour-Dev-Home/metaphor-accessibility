using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;
using Metaphor.Features.Updates;

namespace Metaphor.Settings.Tests;

/// <summary>The feature modules (#784, ADR 0022), registered in the hook layer's order over one context: each wires
/// its features and leaves the hooks' ports, and the controls take each read in the order they did before the move.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FeatureModulesTests
{
    // The hook layer's list (Metaphor.Hooks.FeatureModules), which these plain tests can't reference; the
    // architecture tests pin that list to this order.
    private static IFeatureModule[] InHookOrder() =>
        [new MenusModule(), new BattleModule(), new DialogueModule(), new NameEntryModule(), new FieldModule(),
            new UpdatesModule()];

    [Fact]
    public void EveryModuleRegistersOverOneContextAndLeavesTheHooksPorts()
    {
        var context = Register(withReport: true);

        Assert.NotNull(context.Find<TravelMapDestination>());
        Assert.NotNull(context.Find<FieldMapName>());
        Assert.NotNull(context.Find<TutorialPopups>());
        Assert.NotNull(context.Find<PopupOnScreen>());
        Assert.NotNull(context.Find<NameEntrySpeech>());
        Assert.NotNull(context.Find<IPadWatcher>());
        Assert.NotNull(context.Find<IBattleHitObserver>());
        Assert.NotNull(context.Find<BattleBanners>());
        // The target cursor's one observer passes each report on to the target line (#253).
        var targeted = Assert.IsType<TargetedEnemy>(context.Find<IBattleTargetObserver>());
        Assert.IsType<TargetLine>(targeted.Then);
        // The target said by the enemy name the battle fetches for it (#253), which also sets the details key's target
        // (#1725): run 5 heard target lines with no cursor report.
        var names = Assert.IsType<TargetNames>(context.Find<TargetNames>());
        Assert.Same(targeted, names.Targeted?.Target);
        Assert.NotNull(context.Find<FieldPlace>());
        Assert.NotNull(context.Find<FieldTablesSource>());
        // The report-open hook's corner advice (#587), and the autosave notice's layout (#543).
        Assert.NotNull(context.Find<CornerAdvice>());
        Assert.True(context.Layouts.Wants(AutosaveNotice.Layout));
    }

    // The menus speak the battle lists; the battle module, after them, says whether the Synthesis list speaks (#260).
    [Fact]
    public void TheBattleModuleGatesTheMenusSynthesisListOnItsOwnSetting()
    {
        var context = Register(withReport: false);
        var additions = Assert.IsType<BattleListAdditions>(context.Find<BattleListAdditions>());

        Assert.True(additions.SynthesisOn());
        context.Settings.Load("""{ "speech": { "battleSynthesis": false } }""");
        Assert.False(additions.SynthesisOn());
        Assert.Null(additions.CostOf(1, turnIcons: false));
    }

    // Before #784 the input frame took the mark key, the menus, the battle status key, the enemy HP key, the dialogue
    // and the field, in that order (InputHooks.Frame). The mark key and the field controls aren't gated, so their
    // types show; the four between are gated by their settings.
    [Fact]
    public void ControlsTakeEachReadInTheOrderTheyDidBefore()
    {
        // Each module's own controls, in its own order, with no count of anyone else's (#892): a new control in one
        // module changes only that module's list.
        var registered = Registered(withReport: true);
        var controls = registered.Context.Controls;

        // The list is the modules' lists end to end, in the hook layer's order.
        Assert.Equal(
            InHookOrder().SelectMany(module => registered.Added[module.GetType()]),
            controls);
        // The menus' module starts with the mark key, which is not gated, so before every other control.
        // Behind the key rows' pause (#1166).
        Assert.IsType<MarkKey>(Assert.IsType<RebindingPause>(registered.Added[typeof(MenusModule)][0]).Inner);
        // The field's controls end the field module's, then the stick scan and auto-walk (#701, #184), which take the
        // pad what the field's chords leave, then the enemy awareness cues, which only watch the reads; the field
        // takes its read after the mark key. The strike-in-reach cue (#186) watches the reads too, then the
        // sight-zone warning (#693), then the enemy-close warning (#2144), last. The Squad Battle cue (#1583) watches
        // them after the strike cue. The area description key (#698) takes its key after the scan's, then the area
        // overview's (#2169), then the chests and items (#2171) and the enemy weaknesses key (#2211). The arrival's
        // description (#1037) polls after the description key, and the "tell me more" key (#1037) after the overview.
        var field = registered.Added[typeof(FieldModule)];
        Assert.IsType<FieldControls>(field[^14]);
        Assert.IsType<StickScan>(field[^13]);
        Assert.IsType<AreaDescriptionControl>(field[^12]);
        Assert.IsType<AreaArrival>(field[^11]);
        Assert.IsType<AreaOverviewControl>(field[^10]);
        Assert.IsType<FieldMoreKey>(field[^9]);
        Assert.IsType<CollectablesControl>(field[^8]);
        Assert.IsType<EnemyWeaknessesControl>(field[^7]);
        Assert.IsType<AutoWalk>(field[^6]);
        Assert.IsType<EnemyAwareness>(field[^5]);
        Assert.IsType<StrikeReach>(field[^4]);
        Assert.IsType<SquadBattleCue>(field[^3]);
        Assert.IsType<SightZoneWarning>(field[^2]);
        Assert.IsType<EnemyCloseWarning>(field[^1]);
        // #1085: the awareness cues get the field's sound files, so the give-up cue can play its designed sound; the
        // strike-in-reach cue (#186), the Squad Battle cue (#1583) and the sight-zone sizzle (#693) too.
        Assert.NotSame(NavSamples.None, ((EnemyAwareness)field[^5]).Samples);
        Assert.NotSame(NavSamples.None, ((StrikeReach)field[^4]).Samples);
        Assert.NotSame(NavSamples.None, ((SquadBattleCue)field[^3]).Samples);
        Assert.NotSame(NavSamples.None, ((SightZoneWarning)field[^2]).Samples);
        Assert.True(controls.ToList().FindIndex(control => control is RebindingPause { Inner: MarkKey })
            < controls.ToList().FindIndex(control => control is FieldControls));
    }

    // A settings page's dialog opened by a key says its question too (#1565): the question hears the keyboard reads,
    // by the live bindings; the name entry's confirm step names them too (#1566).
    [Fact]
    public void TheSettingsQuestionAndTheNameEntryReadTheLiveBindings()
    {
        var bound = new BoundKeys(() => null, _ => null);
        var registered = Registered(withReport: true, boundKeys: bound);

        var watched = Assert.Single(
            registered.Context.Controls.OfType<WatchedKeys>(), keys => keys.Watcher is SettingsConfirmQuestion);
        Assert.Same(bound, ((SettingsConfirmQuestion)watched.Watcher).BoundKeys);
        Assert.Same(bound, registered.Context.Find<NameEntrySpeech>()?.KeyNames);
    }

    // #562: the graphics revert countdown's question follows its testing setting, off by default.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSettingsQuestionGivesTheRevertQuestionOnlyWhileItsSettingIsOn(bool on)
    {
        var context = Register(withReport: false);
        var watched = Assert.Single(
            context.Controls.OfType<WatchedKeys>(), keys => keys.Watcher is SettingsConfirmQuestion);
        var question = (SettingsConfirmQuestion)watched.Watcher;
        Assert.False(question.RevertOn());

        context.Settings.Load($$"""{ "speech": { "revertQuestion": {{(on ? "true" : "false")}} } }""");

        Assert.Equal(on, question.RevertOn());
    }

    // The first-time tips are polled on each input read, so a tip is heard only once spoken in full (#1109), and the
    // speech's progress reaches them through the stoppable announcer.
    [Fact]
    public void TheMenusPollTheTipsOnEachReadAndTheSpeechProgressIsPassedOn()
    {
        var registered = Registered(withReport: false);

        Assert.Single(registered.Context.Controls.OfType<TipTicks>());
        var progress = new SilentProgress();
        Assert.Same(progress, new StoppableAnnouncer(new SilentAnnouncer(), () => { }, progress).Progress);
        Assert.Same(SpeechProgress.CantTell, new StoppableAnnouncer(new SilentAnnouncer(), () => { }).Progress);
    }

    private sealed class SilentProgress : ISpeechProgress
    {
        public long Cuts => 0;

        public bool? IsSpeaking() => false;
    }

    // Only the mark key needs the report: without one that module has one control fewer and no other module changes.
    [Fact]
    public void WithoutAReportOnlyTheMarkKeyIsMissing()
    {
        var with = Registered(withReport: true);
        var without = Registered(withReport: false);

        Assert.Single(with.Context.Controls.OfType<RebindingPause>(), pause => pause.Inner is MarkKey);
        Assert.DoesNotContain(without.Context.Controls.OfType<RebindingPause>(), pause => pause.Inner is MarkKey);
        foreach (var module in InHookOrder())
        {
            var type = module.GetType();
            var missing = type == typeof(MenusModule) ? 1 : 0;
            Assert.Equal(with.Added[type].Count - missing, without.Added[type].Count);
        }
    }

    // #754: the settings menu blocks the game's input through the frame, and holds the triggers for its chord only
    // while it, or the help, is on.
    [Fact]
    public void TheSettingsMenuIsTheInputBlockAndHoldsTheTriggersOnlyWhenOn()
    {
        var context = Register(withReport: false);

        // With the first-launch setup's block (#876), the key list's (#2074) and those later features add (#2160).
        var block = Assert.IsType<EitherInputBlock>(context.Find<IInputBlock>());
        Assert.Collection(
            block.Blocks, menu => Assert.IsType<SettingsMenu>(menu), setup => Assert.IsType<FirstLaunchSetup>(setup),
            list => Assert.IsType<KeyHelpList>(list), added => Assert.Same(context.InputBlocks, added));
        // A held movie keeps every read from the game, as does the confirm that let it go on until let go.
        Assert.Collection(
            context.InputBlocks.Blocks, held => Assert.Same(context.Find<MovieCuePause>(), held),
            confirm => Assert.IsType<MovieHoldKeys>(confirm));
        var holds = () => context.ShoulderHolds.Aggregate(0, (held, hold) => held | hold());
        // Both are on by default since 2026-11-24, so each is set here.
        context.Settings.Load("""{ "speech": { "settingsMenu": false, "keyHelp": false } }""");
        Assert.Equal(0, holds() & ShoulderTaps.Triggers);
        context.Settings.Load("""{ "speech": { "settingsMenu": true, "keyHelp": false } }""");
        Assert.Equal(ShoulderTaps.Triggers, holds() & ShoulderTaps.Triggers);
    }

    // #1721: the mark chord's triggers are held back for it alone, so its last button (Menu) is the only one that
    // completes it and never reaches the game; with the key off nothing is held.
    [Theory]
    [InlineData(true, ShoulderTaps.Triggers)]
    [InlineData(false, 0)]
    public void TheMarkChordHoldsItsTriggersOnlyWhileTheMarkKeyIsOn(bool on, int held)
    {
        var context = Register(withReport: true);
        context.Settings.Load(
            $$"""{ "speech": { "settingsMenu": false, "keyHelp": false }, "report": { "markKey": {{(on ? "true" : "false")}} } }""");

        Assert.Equal(held, context.ShoulderHolds.Aggregate(0, (mask, hold) => mask | hold()) & ShoulderTaps.Triggers);
    }

    // #1166, decision 8: F2 lists the key rows only while "Change keys in F2" is on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FTwoListsTheKeyRowsOnlyWhileChangeKeysIsOn(bool on)
    {
        var context = Register(withReport: false);
        var said = (RecordingAnnouncer)context.Announcer;
        var menu = context.Find<IInputBlock>() is EitherInputBlock block ? block.Blocks.OfType<SettingsMenu>().Single() : null;
        Assert.NotNull(menu);
        const int F2 = 0x71;
        const int Down = 0x28;
        menu.Keys([F2]);
        menu.Keys([]);
        // Loaded after opening: the opening tip's write goes to a store with no file, which puts the defaults back.
        context.Settings.Load($$"""{ "speech": { "keyRebinding": {{(on ? "true" : "false")}} } }""");

        for (var i = 0; i < 400; i++)
        {
            menu.Keys([Down]);
            menu.Keys([]);
        }

        Assert.Equal(on, said.Said.Any(line =>
            line.Text.Contains("Targeted enemy's HP and affinities, or the next enemy, ", StringComparison.Ordinal) &&
            line.Text.Contains(", in battle", StringComparison.Ordinal)));
    }

    // #955: the field pauses while F2 is open in free roam, only with its testing setting on, and comes back on close.
    [Theory]
    [InlineData(true, true, new[] { 0f, 1f })]
    [InlineData(true, false, new float[0])]
    [InlineData(false, true, new float[0])]
    public void FTwoPausesTheFieldInFreeRoamWhileItsSettingIsOn(bool settingOn, bool roaming, float[] expected)
    {
        var context = Registered(withReport: false, freeRoam: new FreeRoamNow(() => roaming)).Context;
        var pause = context.Find<SettingsFieldPause>();
        Assert.NotNull(pause);
        var menu = context.Find<IInputBlock>() is EitherInputBlock block ? block.Blocks.OfType<SettingsMenu>().Single() : null;
        Assert.NotNull(menu);
        const int F2 = 0x71;
        var rates = new List<float>();
        void Record(double rateInXmm1, bool force) =>
            rates.Add(BitConverter.Int32BitsToSingle((int)BitConverter.DoubleToInt64Bits(rateInXmm1)));
        pause.FieldFrame(Record);
        menu.Keys([F2]);
        menu.Keys([]);
        // Loaded after opening, as above.
        context.Settings.Load($$"""{ "field": { "pauseInSettings": {{(settingOn ? "true" : "false")}} } }""");
        pause.FieldFrame(Record);
        // The passers-by's crowd step (#1483) gets no time exactly while the field is paused.
        Assert.Equal(expected.Length > 0 ? 0.0 : 1.0, pause.CrowdStepSeconds(1.0));
        menu.Keys([F2]);
        menu.Keys([]);
        pause.FieldFrame(Record);

        Assert.False(menu.IsOpen);
        Assert.Equal(expected, rates);
        Assert.Equal(1.0, pause.CrowdStepSeconds(1.0));
    }

    // #2489: a detail cue lets the movie play on; the details key, with no window open, then pauses it and reads the
    // cue, and a second press or Confirm lets it go on. Before the cue and after it is read the key is the game's.
    [Theory]
    [InlineData(0x72, 0x72)]
    [InlineData(0xBE, 0x0D)]
    [InlineData(-1, -1)]
    [InlineData(-1, 0x0D)]
    public void TheDetailsKeyPausesAPlayingMovieForItsLatestDetail(int details, int resumeKey)
    {
        // -1 is R3 on the pad; the rest are keyboard keys: F3, period, Enter.
        var r3 = SceneDescriptionBindings.Default.Buttons;
        var folder = Path.Combine(Path.GetTempPath(), $"metaphor-movie-detail-{Guid.NewGuid():N}");
        var scene = Path.Combine(folder, "data", "scene-cards", "e90_002_001");
        Directory.CreateDirectory(scene);
        try
        {
            File.WriteAllText(
                Path.Combine(scene, SceneCards.FileName),
                """{"kind": "movie", "entries": [{"type": "cue", "at": 5, "importance": "detail", "brief": "A gull lands."}]}""");
            var registered = Registered(withReport: false, modFolder: folder, clock: () => 0);
            var context = registered.Context;
            var said = (RecordingAnnouncer)context.Announcer;
            // The hold's tips already heard: saying one writes the settings, which this context has no file for, so they
            // would go back to their defaults and the setting turning off would resume the movie, not the key.
            context.Settings.Load(
                """{ "tipsHeard": ["description-flag", "movie-hold"], "speech": { "sceneDescriptions": true, "movieCuePauses": true } }""");
            var pause = context.Find<MovieCuePause>()!;
            var controls = registered.Added[typeof(DialogueModule)];
            // Each control gets what the one before it left, as in the game's read; whether the game still sees the key.
            bool Press(int key)
            {
                if (key == -1)
                {
                    var buttons = r3;
                    foreach (var control in controls)
                    {
                        buttons = control.Pad(0, buttons, made: true);
                    }
                    foreach (var control in controls)
                    {
                        control.Pad(0, 0, made: true);
                    }
                    return buttons == r3;
                }
                IReadOnlyList<int> keys = [key];
                foreach (var control in controls)
                {
                    keys = control.Keys(keys);
                }
                foreach (var control in controls)
                {
                    control.Keys([]);
                }
                return keys.Contains(key);
            }

            context.Events.Compiled(new MessageFileCompiled("event/e90_002_001.msg", 1, ""));
            Assert.Equal(MovieCueAction.None, pause.Frame(3, 1.0));
            Assert.True(Press(details));
            Assert.Equal(MovieCueAction.None, pause.Frame(3, 5.0));
            Assert.DoesNotContain(said.Said, line => line.Text == "A gull lands.");

            Assert.False(Press(details));
            Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 6.0));
            Assert.Single(said.Said, line => line.Text == "A gull lands.");
            Assert.True(pause.Holding);

            Press(resumeKey);
            Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 6.0));
            Assert.Equal(MovieCueAction.None, pause.Frame(3, 6.1));
            Assert.True(Press(details));
            Assert.Single(said.Said, line => line.Text == "A gull lands.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // #2528: a narrator's day count said while a card is up isn't the window's own speech, so the close doesn't stop it.
    [Fact]
    public void ADayCountIsNotStoppedByTheWindowsClose()
    {
        var stops = 0;
        var registered = Registered(withReport: false, stopSpeech: () => stops++);
        var context = registered.Context;
        context.Settings.Load("""{ "voicedLines": "nothing" }""");
        context.Library.Compiled(
            "@Count\n{\n<VOICE \"v_co_51309_c051\">\nIt comes closer... 5 days left.\n<WAIT>\n}\n"
            + "@Card\n{\n<VOICE \"v_co_51220_c051\">\nThe day begins.\n<WAIT>\n}");

        context.Events.Shown(new LineShown(2, MessageLibrary.LabelHash("Count")));
        context.Events.Shown(new LineShown(2, MessageLibrary.LabelHash("Card")));
        foreach (var message in new long[] { 0x1315afe20, 0 })
        {
            foreach (var control in registered.Added[typeof(DialogueModule)].OfType<IWindowInputControls>())
            {
                control.WindowRead(message);
            }
        }

        Assert.Equal(["5 days left."], ((RecordingAnnouncer)context.Announcer).Said.Select(line => line.Text));
        Assert.Equal(0, stops);
    }

    // #1018: the dialogue wiring provides the cue pause the movie playing step's hook finds; with movieCuePauses on, a
    // movie card's cue arms it as the movie's file compiles, the cue reached pauses the movie and is said, and the
    // details key, with no dialogue window open, lets the movie go on. Off, nothing pauses and nothing is said.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMovieCuePausesTheMovieAndTheDetailsKeyLetsItGoOn(bool settingOn)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"metaphor-movie-cue-{Guid.NewGuid():N}");
        var scene = Path.Combine(folder, "data", "scene-cards", "e90_002_001");
        Directory.CreateDirectory(scene);
        try
        {
            File.WriteAllText(
                Path.Combine(scene, SceneCards.FileName),
                """{"kind": "movie", "entries": [{"type": "cue", "at": 5, "brief": "Lightning over the sea."}]}""");
            var now = 0L;
            var registered = Registered(withReport: false, modFolder: folder, clock: () => now);
            var context = registered.Context;
            var said = (RecordingAnnouncer)context.Announcer;
            // The hold's tips already heard, as above.
            context.Settings.Load(
                $$"""{ "tipsHeard": ["description-flag", "movie-hold"], "speech": { "sceneDescriptions": true, "movieCuePauses": {{(settingOn ? "true" : "false")}} } }""");
            var pause = context.Find<MovieCuePause>();
            Assert.NotNull(pause);

            context.Events.Compiled(new MessageFileCompiled("event/e90_002_001.msg", 1, ""));
            var atCue = pause.Frame(3, 5.0);
            // The mod's own pause comes back through the movie manager's pause hook.
            context.MoviePauseCalls.Paused(3, paused: atCue == MovieCueAction.Pause);
            const int F3 = 0x72;
            var dialogueControls = registered.Added[typeof(DialogueModule)];
            void PressF3()
            {
                foreach (var control in dialogueControls)
                {
                    control.Keys([F3]);
                }
                foreach (var control in dialogueControls)
                {
                    control.Keys([]);
                }
            }
            // #2489: a press just as the cue pauses the movie was meant for the playing one, so the movie stays held.
            PressF3();
            Assert.Equal(MovieCueAction.None, pause.Frame(3, 5.0));
            Assert.Equal(settingOn, pause.Holding);
            now += MovieCuePause.JustPausedMilliseconds;
            PressF3();

            Assert.Equal(settingOn ? MovieCueAction.Pause : MovieCueAction.None, atCue);
            Assert.Equal(settingOn, said.Said.Any(line => line.Text == "Lightning over the sea."));
            Assert.Equal(settingOn ? MovieCueAction.Resume : MovieCueAction.None, pause.Frame(3, 5.0));
            Assert.False(pause.Holding);
            // Nothing held and no window open: the key is the game's again.
            Assert.All(dialogueControls, control => Assert.Equal([F3], control.Keys([F3])));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // #1446: the menu's wiring provides the field's quiet read: true only while F2 is open and field.quietInSettings is on
    // (the default), false again on close.
    [Theory]
    [InlineData(true, new[] { false, true, false })]
    [InlineData(false, new[] { false, false, false })]
    public void FTwoQuietsTheFieldSoundsWhileOpenUnlessItsSettingIsOff(bool settingOn, bool[] expected)
    {
        var context = Registered(withReport: false, freeRoam: new FreeRoamNow(() => true)).Context;
        var quiet = context.Find<SettingsMenuQuietNow>();
        Assert.NotNull(quiet);
        var menu = context.Find<IInputBlock>() is EitherInputBlock block ? block.Blocks.OfType<SettingsMenu>().Single() : null;
        Assert.NotNull(menu);
        const int F2 = 0x71;
        var reads = new List<bool> { quiet.Read() };
        menu.Keys([F2]);
        menu.Keys([]);
        // Loaded after opening, as above.
        context.Settings.Load($$"""{ "field": { "quietInSettings": {{(settingOn ? "true" : "false")}} } }""");
        reads.Add(quiet.Read());
        menu.Keys([F2]);
        menu.Keys([]);
        reads.Add(quiet.Read());

        Assert.False(menu.IsOpen);
        Assert.Equal(expected, reads);
    }

    // #2530: with every module's keys at their defaults, on the game's defaults, no clash is ever said; one the player
    // made is, but only with the controls, automatic speech on and F2 closed.
    [Theory]
    [InlineData(false, true, true, false, 0)]
    [InlineData(true, false, true, false, 0)]
    [InlineData(true, true, false, false, 0)]
    [InlineData(true, true, true, true, 0)]
    [InlineData(true, true, true, false, 1)]
    public void OnlyAClashThePlayerMadeIsSaidAndOnlyInAQuietMoment(
        bool moved, bool inControl, bool readerOn, bool menuOpen, int expected)
    {
        var now = 0L;
        var context = Registered(
            withReport: false, freeRoam: new FreeRoamNow(() => true), testingOn: true, clock: () => now,
            fieldControl: new FieldControlNow(() => inControl, () => 1),
            boundKeys: new BoundKeys(() => new Dictionary<int, ActionBinding>(), _ => null)).Context;
        if (moved)
        {
            context.Settings.Load("""{ "keys": { "battle": { "hpMpKey": "F" } } }""");
        }
        if (!readerOn)
        {
            context.Reader.Toggle();
        }
        if (menuOpen)
        {
            var menu = Assert.IsType<EitherInputBlock>(context.Find<IInputBlock>()).Blocks.OfType<SettingsMenu>().Single();
            menu.Keys([0x71]);
            menu.Keys([]);
            Assert.True(menu.IsOpen);
        }
        for (; now < 20_000; now += 250)
        {
            foreach (var control in context.Controls)
            {
                control.Keys([]);
            }
        }

        Assert.Equal(expected, ((RecordingAnnouncer)context.Announcer).Said.Count(
            line => line.Text.Contains(" is saved as ", StringComparison.Ordinal)));
    }

    // #868: in each place, the help says every listed key that works there, as bound now.
    [Theory]
    [InlineData(KeyPlaces.Dialogue)]
    [InlineData(KeyPlaces.Menu)]
    [InlineData(KeyPlaces.Field)]
    [InlineData(KeyPlaces.Battle)]
    [InlineData(KeyPlaces.SettingsMenu)]
    public void TheHelpSaysEveryKeyOfEachPlace(KeyPlaces place)
    {
        var context = Register(withReport: true);
        var testing = context.Settings.Current.WithTesting(true);
        var help = new KeyHelp(
            context.Keys, () => testing, new RecordingAnnouncer(), () => SettingsMenuBindings.Default, () => place);
        var where = place == KeyPlaces.SettingsMenu ? place : place | KeyPlaces.Anywhere;

        var line = help.Line(where);

        // A key unbound by default, such as the enemy before's pad chord since #252, has nothing to say.
        var expected = context.Keys
            .Where(entry => (entry.Places & where) != 0 && !entry.Key.Hidden && !entry.Key.SaidElsewhere)
            .Select(entry => entry.Key.Said(testing))
            .OfType<string>()
            .ToList();
        Assert.NotEmpty(expected);
        foreach (var said in expected)
        {
            Assert.Contains(said, line, StringComparison.Ordinal);
        }
    }

    // #868: every module lists its keys, so the help says each project's.
    [Fact]
    public void EveryModuleListsItsKeysForTheHelp()
    {
        var keys = Register(withReport: false).Keys.SelectMany(entry => entry.Key.Bindings).Select(key => key.Group)
            .ToHashSet();

        Assert.Superset(new HashSet<string> { "menus", "report", "dialogue", "battle", "field" }, keys);
    }

    // #166: with the hook layer's purse, the battle's rewards take the reads as a clock, gated.
    [Fact]
    public void ThePurseAddsTheBattleRewardsControls()
    {
        var without = Registered(withReport: true);
        var with = Registered(withReport: true, purse: new NoPurse());

        Assert.Equal(without.Added[typeof(BattleModule)].Count + 1, with.Added[typeof(BattleModule)].Count);
        // #1092: and the results line for the repeat key.
        Assert.Null(Register(withReport: true).Find<BattleResultsOnScreen>());
        Assert.NotNull(Register(withReport: true, purse: new NoPurse()).Find<BattleResultsOnScreen>());
        foreach (var module in InHookOrder().Where(module => module is not BattleModule))
        {
            Assert.Equal(without.Added[module.GetType()].Count, with.Added[module.GetType()].Count);
        }
    }

    // #1765: a boss fight played no "Victory", so the results screen starts the rank-up watch, which reads the units.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheResultsScreenStartsTheRankUpWatch(bool withPurse)
    {
        var units = new CountingUnits();
        var context = Register(withReport: true, purse: withPurse ? new NoPurse() : null, units: units);

        context.Find<IBattleResultsObserver>()!.Opened(new BattleResultNumbers(0, 0, 0, 0));

        Assert.Equal(1, units.Reads);
    }

    // #809, by ear 2026-11-23 evening: the skip menu's animation 4768 is its close, so the question was said as the
    // player left. Nothing asks for that layout's animations.
    [Fact]
    public void NoFeatureHearsTheSkipMenusClose()
    {
        var context = Register(withReport: false);

        Assert.False(context.Layouts.Wants(SkipSceneQuestion.Layout));
    }

    // #809, by ear 2026-11-24 (Steam 18330018): every show request (value 1) landed 0.25 to 0.7 s after the A press that
    // closes the menu, never at the Start press that opens it, so the question was said as the player skipped.
    [Fact]
    public void NoFeatureHearsTheSkipMenusShowRequest()
    {
        var context = Register(withReport: false);

        context.Settings.Load("""{ "speech": { "skipSceneQuestion": true } }""");

        Assert.False(context.MoviePause.Any);
    }

    // #809, Debug logs of 2026-11-29: the open is the game's cue 4 with a Start press, so the skip question hears the
    // game's cues, only while its setting is on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StartWithTheGamesCue4SaysTheSkipQuestionOnlyWhileOn(bool on)
    {
        var registered = Registered(withReport: false);
        var context = registered.Context;
        var said = (RecordingAnnouncer)context.Announcer;
        context.Settings.Load($$"""{ "speech": { "skipSceneQuestion": {{(on ? "true" : "false")}} } }""");
        var before = said.Said.Count;

        Assert.Equal(on, context.GameCues.Any);
        foreach (var controls in registered.Added[typeof(MenusModule)])
        {
            controls.Pad(0, SkipSceneQuestion.StartButton, made: true);
        }
        context.GameCues.Played(SkipSceneQuestion.OpenCue);

        Assert.Equal(on, said.Said.Skip(before).Any(line => line.Text.StartsWith("Skip scene?", StringComparison.Ordinal)));
    }

    // #561: the Settings text-language list says its position once, by the settings focus while settingsSubLists is on
    // and by the tested-screens fallback while it's off.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLanguageListSaysItsPositionOnceWhateverItsSetting(bool on)
    {
        var context = Register(withReport: false);
        var said = (RecordingAnnouncer)context.Announcer;
        context.Settings.Load($$"""{ "speech": { "settingsSubLists": {{(on ? "true" : "false")}} } }""");
        context.Screens.MenusRead(open: true);
        var before = said.Said.Count;

        context.Screens.Observe(new CursorInput(
            0xb0, 0x100, 0x1, 1, Top: 2, Row: 0, Flags: 0x46, "UUIC_Common_CampLanguageSelect@ui@app", 12));

        Assert.Single(said.Said.Skip(before), line => line.Text.EndsWith("3 of 12", StringComparison.Ordinal));
    }

    // #1454: a Story entry's pop-up is spoken, and repeated, only while storyList is on, whatever tutorials says.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheStoryPopUpSpeaksOnlyWhileTheStoryListIsOn(bool on)
    {
        var context = Register(withReport: false);
        var said = (RecordingAnnouncer)context.Announcer;
        context.Settings.Load($$"""{ "speech": { "storyList": {{(on ? "true" : "false")}}, "tutorials": true } }""");
        var before = said.Said.Count;

        Assert.IsType<StoryPopups>(context.Find<StoryPopups>()).WindowUpdated(0x7000, id: 3, page: 0, shown: true);

        Assert.Equal(on, said.Said.Skip(before).Any(line => line.Text == StoryPopups.Untitled));
        Assert.Equal(on ? StoryPopups.Untitled : null, context.Find<PopupOnScreen>()?.Said);
    }

    // #1540, Debug log 2026-12-04b: a mouse click opens the menu with no press, but with the movie's pause and cue 4.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMoviesPauseWithTheGamesCue4SaysTheSkipQuestionOnlyWhileOn(bool on)
    {
        var context = Register(withReport: false);
        var said = (RecordingAnnouncer)context.Announcer;
        context.Settings.Load($$"""{ "speech": { "skipSceneQuestion": {{(on ? "true" : "false")}} } }""");
        var before = said.Said.Count;

        Assert.Equal(on, context.MoviePauseCalls.Any);
        context.MoviePauseCalls.Paused(10, paused: true);
        context.GameCues.Played(SkipSceneQuestion.OpenCue);

        Assert.Equal(on,
            said.Said.Skip(before).Any(line => line.Text.StartsWith("Skip scene?", StringComparison.Ordinal)));
    }

    [Fact]
    public void AnF8MarkNotesTheFieldsSoundSetAndSonar()
    {
        // #928: the field module listens for the report log's marks.
        var text = new StringWriter();
        var report = Registered(withReport: true, reportText: text).Context.Report!;

        report.Mark(1);
        Assert.True(report.WaitForWrites(TimeSpan.FromSeconds(10)));

        Assert.Contains("mark sonar soundSet=C active=-|-|- number=1", text.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void OnePortOfEachTypeAndNoneUntilProvided()
    {
        var context = Register(withReport: false);

        Assert.Throws<InvalidOperationException>(() => context.Provide(new MissionRows(() => null)));
        Assert.Null(context.Find<StringWriter>());
    }

    // The dev keys (ADR 0034): only dev mode, which alone has the message log (DevModeLogsTests), binds I, the identify
    // key (#181), and F9, the waypoint record (#652, #1097); with dev mode off neither is bound, so both reach the game.
    [Theory]
    [InlineData(0x49, true, false)]
    [InlineData(0x49, false, true)]
    [InlineData(0x78, true, false)]
    [InlineData(0x78, false, true)]
    public void TheDevKeysAreBoundOnlyInDevMode(int key, bool devMode, bool reachesTheGame)
    {
        var log = devMode ? new MessageLog(new StringWriter(), () => 0) : null;
        var registered = Registered(withReport: false, log: log, fieldRoaming: true);
        var controls = registered.Added[typeof(FieldModule)].OfType<FieldControls>().Single();

        Assert.Equal(reachesTheGame, controls.Keys([key]).Contains(key));
    }

    // #1919: the story jump's keys, F5 and F6, and its writes for the field frame exist only in dev mode (ADR 0034);
    // a player's run provides no writes and hands both keys to the game.
    [Theory]
    [InlineData(0x74, true, false)]
    [InlineData(0x74, false, true)]
    [InlineData(0x75, true, false)]
    [InlineData(0x75, false, true)]
    public void TheStoryJumpIsOnlyInDevMode(int key, bool devMode, bool reachesTheGame)
    {
        var mode = devMode ? DevMode.Read(_ => true) : DevMode.Off;
        var registered = Registered(withReport: false, fieldRoaming: true, devMode: mode, storyFlag: _ => false);
        var jumps = registered.Added[typeof(FieldModule)].OfType<StoryJumpControl>().ToList();

        Assert.Equal(devMode, registered.Context.Find<StoryFlagWrites>() is not null);
        Assert.Equal(devMode ? 1 : 0, jumps.Count);
        Assert.Equal(reachesTheGame, jumps.Aggregate((IReadOnlyList<int>)[key], (keys, jump) => jump.Keys(keys))
            .Contains(key));
    }

    // #2055, ADR 0036: the map jump is there only in dev mode, and off there until the settings file itself turns it on,
    // even in a session with every testing feature on; off, both keys and both chords reach the game.
    [Theory]
    [InlineData(false, "{ \"field\": { \"mapJump\": true } }", false)]
    [InlineData(true, "{}", false)]
    [InlineData(true, "{ \"field\": { \"mapJump\": true } }", true)]
    public void TheMapJumpIsOnlyInDevModeAndTurnedOnByHand(bool devMode, string file, bool acts)
    {
        var mode = devMode ? DevMode.Read(_ => true) : DevMode.Off;
        var registered = Registered(withReport: false, fieldRoaming: true, devMode: mode, testingOn: true);
        registered.Context.Settings.Load(file);
        var jumps = registered.Added[typeof(FieldModule)].OfType<MapJumpControl>().ToList();

        Assert.Equal(devMode, registered.Context.Find<MapJumps>() is not null);
        Assert.Equal(devMode ? 1 : 0, jumps.Count);
        Assert.All([MapJumpControl.NextKey, MapJumpControl.JumpKey], key => Assert.Equal(!acts,
            jumps.Aggregate((IReadOnlyList<int>)[key], (keys, jump) => jump.Keys(keys)).Contains(key)));
        Assert.All([MapJumpControl.NextChord, MapJumpControl.JumpChord], chord => Assert.Equal(!acts,
            jumps.Aggregate(chord, (held, jump) => jump.Pad(0, held, made: true)) == chord));
    }

    // #652: only dev mode, which alone has the message log (DevModeLogsTests), keeps the trail and logs scene-start
    // waypoint candidates; a player's run does neither. #1869's world-model check polls on its own read beside it, also
    // only in dev mode.
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void TheTrailIsOnlyWhereThereIsAMessageLog(bool devMode, int trails)
    {
        var log = devMode ? new MessageLog(new StringWriter(), () => 0) : null;
        var registered = Registered(withReport: false, log: log, fieldRoaming: true);

        Assert.Equal(trails, registered.Added[typeof(FieldModule)].OfType<EveryKeysRead>().Count());
    }

    // #2211: the log tying a field enemy to its battle is dev mode's only; the weaknesses key is everyone's.
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void TheEncounterTieLogIsOnlyWhereThereIsAMessageLog(bool devMode, int logs)
    {
        var log = devMode ? new MessageLog(new StringWriter(), () => 0) : null;
        var field = Registered(withReport: false, log: log, fieldRoaming: true).Added[typeof(FieldModule)];

        Assert.Equal(logs, field.OfType<EncounterTieLog>().Count());
        Assert.Single(field.OfType<EnemyWeaknessesControl>());
    }

    // #2054: the flags the action crossings wait for are read only while the testing setting is on.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCrossingsFlagsAreReadOnlyWithTheirSettingOn(bool on)
    {
        var read = new List<int>();
        var registered = Registered(withReport: false, fieldRoaming: true, storyFlag: flag =>
        {
            read.Add(flag);
            return true;
        });
        registered.Context.Settings.Load($$"""{ "field": { "routeCrossings": {{(on ? "true" : "false")}} } }""");
        read.Clear();

        var flags = registered.Added[typeof(FieldModule)].OfType<CrossingFlags>().Single();
        flags.Keys([]);

        // Three since chapter 4 (#2230): map 183's drop waits for 0x2cfd. Four since chapter 6 (#2232): map 9's down_001
        // by the southern ferry pier waits for 0x19d6. Six since the warship's ladders (#2224): 0x2e04 and 0x2e05 shut them.
        // Seven since map 187's cistern ladder (#2369) waits for 0x2d5a.
        Assert.Equal(on ? 7 : 0, read.Count);
        Assert.Equal(on, flags.Usable(0x2b54));
    }

    // #2224: ladders are used only with routeLadders on, and only once the flag that shuts them reads off.
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void LaddersFollowTheirSettingAndShuttingFlag(bool ladders, bool shut, bool used)
    {
        var registered = Registered(withReport: false, fieldRoaming: true, storyFlag: _ => shut);
        registered.Context.Settings.Load(
            $$"""{ "field": { "routeCrossings": true, "routeLadders": {{(ladders ? "true" : "false")}} } }""");

        var flags = registered.Added[typeof(FieldModule)].OfType<CrossingFlags>().Single();
        flags.Keys([]);

        Assert.Equal(used, flags.Ladders(0x2e04));
    }

    // #1598: the playthrough probes poll only in dev mode, and only when the hook layer provided their reads (its
    // opt-in file); a player's run, with no trail, never polls them. With their reads, the session probes (#1619) and
    // the follower probes (#196) and the story flag log (#1870) poll too.
    [Theory]
    [InlineData(true, true, 6)]
    [InlineData(true, false, 2)]
    [InlineData(false, true, 0)]
    public void ThePlaythroughProbesPollOnlyInDevModeWithTheirReads(bool devMode, bool provided, int polls)
    {
        var log = devMode ? new MessageLog(new StringWriter(), () => 0) : null;
        var registered = Registered(
            withReport: false, log: log, fieldRoaming: true, probes: provided ? new NoProbeReads() : null);

        Assert.Equal(polls, registered.Added[typeof(FieldModule)].OfType<EveryKeysRead>().Count());
    }

    // #1863: the rest area's objective line goes through the composed Field module. With Objective story triggers on, O
    // on a row that waypoints.json's menus names says to use the rest menu; with it off, O says what it did before.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheObjectiveKeySaysToUseTheRestMenuOnlyWithTheStoryTriggersSettingOn(bool on)
    {
        var said = await ObjectiveKeySays(3020, 1, 7, on, ObjectiveGuide.NoPointsText, "Use the rest menu");

        Assert.Equal(on, said.Contains("Use the rest menu"));
        Assert.Equal(!on, said.Contains(ObjectiveGuide.NoPointsText));
    }

    // #2111: the shipped free rows reach the composed Field module's guide: row 19 on f_0001_001.
    [Fact]
    public async Task TheObjectiveKeySaysTheTimeIsFreeOnAFreeDay() =>
        Assert.Contains(ObjectiveFreeTime.Text,
            await ObjectiveKeySays(1, 1, 19, false, ObjectiveGuide.NoPointsText, ObjectiveFreeTime.Text));

    // What O says on field f_<a>_<b> with the objective table's row `current` current and the shipped waypoints.json,
    // pressed until it says one of `answers`.
    private static async Task<IReadOnlyList<string>> ObjectiveKeySays(int a, int b, int current, bool storyTriggers, params string[] answers)
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-menu-line-");
        try
        {
            var data = Path.Combine(folder.FullName, "data", "objectives");
            Directory.CreateDirectory(data);
            File.Copy(Path.Combine(RepoRoot(), "data", "objectives", "waypoints.json"), Path.Combine(data, "waypoints.json"));
            // Map 1 is the field; the objective table's rows hold flags 0x1165 on, all set, so the last is current.
            var rows = current + 1;
            var maps = new byte[0x10 + (2 * 0x2c)];
            "MAPD"u8.CopyTo(maps);
            BitConverter.GetBytes(2).CopyTo(maps, 8);
            BitConverter.GetBytes((ushort)a).CopyTo(maps, 0x10 + 0x2c + 8);
            BitConverter.GetBytes((ushort)b).CopyTo(maps, 0x10 + 0x2c + 10);
            var objectives = new byte[0x10 + (rows * 0x24)];
            "MSN_F"u8.CopyTo(objectives);
            BitConverter.GetBytes(rows).CopyTo(objectives, 8);
            for (var row = 0; row < rows; row++)
            {
                BitConverter.GetBytes((ushort)(0x1165 + row)).CopyTo(objectives, 0x10 + (row * 0x24) + 0x20);
            }
            var registered = Registered(
                withReport: false, fieldRoaming: true, modFolder: folder.FullName,
                openArchive: () => TestCpk.Archive(
                    ("COMMON/init/data", "MapData.bin", maps),
                    ("COMMON/mission/source/bin", "Mission_Field_Data.bin", objectives)),
                storyFlag: flag => flag >= 0x1165 && flag <= 0x1165 + current, fieldReads: new RestAreaField());
            registered.Context.Settings.Load(
                $$"""{ "field": { "objectiveGuidance": true, "objectiveStoryTriggers": {{(storyTriggers ? "true" : "false")}} } }""");
            await registered.Context.Find<FieldTablesSource>()!.LoadInBackground(
                registered.Context.OpenArchive, _ => { }, line => Assert.Fail(line));
            var controls = registered.Added[typeof(FieldModule)].OfType<FieldControls>().Single();
            var said = ((RecordingAnnouncer)registered.Context.Announcer).Said;

            // The icon points read in the background on the thread pool through a source the module builds itself, so
            // no test seam exists to await; press O again until the guide has an answer.
            for (var tries = 0; tries < 200 && !said.Any(line => answers.Contains(line.Text)); tries++)
            {
                controls.Keys([]);
                controls.Keys([0x4F]);
                await Task.Delay(10);
            }

            return [.. said.Select(line => line.Text)];
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // #2041: the rest area's menu through the composed modules, its third and fourth rows hidden. The setting adds the
    // menu's name and the leaving row's hint; with it off each row is still its own.
    [Theory]
    [InlineData(true, "Rest menu|Choice, 2 options|Save, 1 of 2|Go on, leaves the rest area, 2 of 2")]
    [InlineData(false, "Choice, 2 options|Save, 1 of 2|Go on, 2 of 2")]
    public void TheRestMenuIsNamedOnlyWithItsSettingOn(bool on, string said)
    {
        const string prompt = "MES_dng_global_safe_intro_000";
        const string rows = "MES_dng_global_safe_select_000";
        var registered = Registered(withReport: false);
        var context = registered.Context;
        context.Settings.Load($$"""{ "speech": { "restMenu": {{(on ? "true" : "false")}} } }""");
        context.Library.Compiled($"@{rows} SEL 0\n{{\nSave\nA\nB\nC\nD\nGo on\n<WAIT>\n}}");

        context.Events.ChoiceOpened(new ChoiceRequested(0, prompt, rows));
        context.Events.SelectOpened(new SelectRequested(0, prompt, rows));
        foreach (var (row, line) in new[] { (0, 0), (1, 5) })
        {
            context.Cursors.Handled(new CursorInput(
                0xc0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: 0, Row: row, Flags: 0x46,
                ScreenClass: ChoiceIdRows.TalkChoice.ScreenClass, Count: 2, RowId: line));
        }

        Assert.Equal(said.Split('|'), ((RecordingAnnouncer)context.Announcer).Said.Select(line => line.Text));
    }

    // #1759: the setting reaches the lines through the composed modules.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void AnEarlyLineWaitsForItsShowOnlyWithItsSettingOn(bool on, int saidEarly)
    {
        var context = Registered(withReport: false).Context;
        context.Settings.Load($$"""{ "speech": { "lineWhenShown": {{(on ? "true" : "false")}} } }""");
        context.Library.Compiled("@MES_a\n{\nWe wait.\n}");
        var said = ((RecordingAnnouncer)context.Announcer).Said;

        context.Events.Requested(new LineRequested(0, "MES_a", LineStillUp: true));
        context.Events.Shown(new LineShown(0, MessageLibrary.LabelHash("MES_a"), Deferred: true));
        Assert.Equal(saidEarly, said.Count);

        context.Events.Shown(new LineShown(0, MessageLibrary.LabelHash("MES_a")));
        Assert.Single(said);
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
        {
            folder = folder.Parent;
        }
        return folder?.FullName ?? throw new InvalidOperationException("no repository root");
    }

    // The rest area, f_3020_001, in free roam at the origin.
    private sealed class RestAreaField : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => 1;

        public FieldPose? ReadPose() => new(0, 10, 0, 0);
    }

    private sealed class NoProbeReads : Core.Logging.IPlaythroughProbeReads
    {
        public byte[]? StoryFlags() => null;

        public byte[]? QuestRecords() => null;

        public Core.Logging.BgmState? Bgm() => null;
    }

    // #1586: only a Debug build shares the playthrough events, and a battle's start wipe raises one on them.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlaythroughEventsAreOnlyWhereThereIsAMessageLog(bool debugBuild)
    {
        var log = debugBuild ? new MessageLog(new StringWriter(), () => 0) : null;
        var registered = Registered(withReport: true, log: log, fieldRoaming: true);
        var events = registered.Context.Find<Core.Logging.PlaythroughEvents>();
        var raised = new List<string>();
        if (events is not null)
        {
            events.Raised += e => raised.Add(e.Why);
        }

        registered.Context.Layouts.Played(new LayoutAnimation(BattleStartLine.Layout, BattleStartLine.AmbushAnimation));
        registered.Context.Find<IBattleEnemyObserver>()!.Enemies(0x100, [0x10]);
        foreach (var controls in registered.Added[typeof(MenusModule)].OfType<IInputControls>())
        {
            controls.Keys([MarkKey.DefaultInterestingKey]);
        }

        Assert.Equal(debugBuild, events is not null);
        Assert.Equal(debugBuild ? ["battle", "enemies", "f7"] : [], raised);
    }

    // #652: a Debug build hears each scene's compile and logs its waypoint candidate on the next keys read.
    [Fact]
    public void ASceneStartLogsAWaypointCandidateInADebugBuild()
    {
        using var text = new StringWriter();
        var registered = Registered(withReport: false, log: new MessageLog(text, () => 0), fieldRoaming: true);

        registered.Context.Events.Compiled(new MessageFileCompiled("EN/message/event/e01_004_001.msg", 1, ""));
        foreach (var read in registered.Added[typeof(FieldModule)].OfType<EveryKeysRead>())
        {
            read.Keys([]);
        }

        Assert.Contains("waypoint-candidate why=scene scene=e01_004_001 ", text.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheModulesInTheHookListAreEveryModule()
    {
        var listed = InHookOrder().Select(module => module.GetType()).Order(new ByName()).ToList();

        Assert.Equal(SettingsReference.AllFeatures.Modules().Select(module => module.GetType()), listed);
    }

    private static FeatureContext Register(
        bool withReport, IBattlePurse? purse = null, IUnitArchetypes? units = null) =>
        Registered(withReport, purse, units: units).Context;

    /// <summary>The context after every module registered, and the controls each module added to it.</summary>
    internal sealed record Registration(FeatureContext Context, Dictionary<Type, List<IInputControls>> Added);

    internal static Registration Registered(
        bool withReport, IBattlePurse? purse = null, StringWriter? reportText = null, FreeRoamNow? freeRoam = null,
        MessageLog? log = null, bool fieldRoaming = false, BoundKeys? boundKeys = null,
        Core.Logging.IPlaythroughProbeReads? probes = null, IUnitArchetypes? units = null, string? modFolder = null,
        Func<Stream>? openArchive = null, Func<int, bool?>? storyFlag = null, IFieldReads? fieldReads = null,
        DevMode? devMode = null, bool testingOn = false, Func<long>? clock = null,
        IBattleScene? battle = null, VoicePlayingNow? voice = null, ICuePlayer? cues = null,
        FieldControlNow? fieldControl = null, Action? stopSpeech = null)
    {
        var announcer = new RecordingAnnouncer();
        var stoppable = new StoppableAnnouncer(announcer, stopSpeech ?? (() => { }));
        var library = new MessageLibrary();
        var context = new FeatureContext
        {
            DevMode = devMode ?? DevMode.Off,
            Clock = clock ?? (() => Environment.TickCount64),
            Settings = new SettingsReloader(
                announcer, SettingCatalogue.From(InHookOrder()), _ => { }, testingOn: testingOn),
            Announcer = announcer,
            Stoppable = stoppable,
            Reader = new DialogueReader(stoppable),
            Cues = cues ?? new SilentCuePlayer(),
            Report = withReport ? new ReportLog(reportText ?? new StringWriter(), () => 0, []) : null,
            Log = log,
            ModFolder = modFolder ?? Path.Combine(Path.GetTempPath(), "metaphor-settings-tests-no-such-folder"),
            Events = new MessageEvents(),
            Cursors = new CursorEvents(),
            Screens = new MenuScreens(KnownScreens.All),
            Library = library,
            Serials = new MessageSerials([]),
            FilesById = new MessageFilesById(),
            FilePositions = new MessageFilePositions([]),
            History = new DialogueHistory(),
            Names = new GameNames(new NoNames(), library),
            Cleaner = new TextCleaner(TextCleanerRules.None),
            LastDevice = new LastInputDevice(),
            BoundKeys = boundKeys ?? BoundKeys.Defaults,
            Tutorials = new TutorialTableSource(),
            BattleParty = new NoParty(),
            BattleScene = battle ?? new NoBattle(),
            VoiceLanguage = () => VoiceLanguage.Unknown,
            StoryFlag = storyFlag ?? (_ => null),
            OpenArchive = openArchive ?? (() => throw new FileNotFoundException("no archive in a test")),
        };
        context.Provide(fieldReads ?? new NoField(fieldRoaming));
        context.Provide(new MissionRows(() => null));
        if (purse is not null)
        {
            context.Provide(purse);
        }
        if (freeRoam is not null)
        {
            context.Provide(freeRoam);
        }
        if (fieldControl is not null)
        {
            context.Provide(fieldControl);
        }
        if (voice is not null)
        {
            context.Provide(voice);
        }
        if (probes is not null)
        {
            context.Provide(probes);
        }
        if (units is not null)
        {
            context.Provide(units);
        }
        var added = new Dictionary<Type, List<IInputControls>>();
        foreach (var module in InHookOrder())
        {
            var before = context.Controls.Count;
            module.Register(context);
            added[module.GetType()] = [.. context.Controls.Skip(before)];
        }
        return new(context, added);
    }

    private sealed class ByName : IComparer<Type>
    {
        public int Compare(Type? x, Type? y) => string.CompareOrdinal(x?.FullName, y?.FullName);
    }

    private sealed class NoNames : IGameNameMemory
    {
        public byte[]? CharacterEntry(int character) => null;

        public int? FollowerCharacter(int follower) => null;

        public bool? StoryFlag(int flag) => null;

        public byte[]? TypedName(TypedName name) => null;
    }

    private sealed class NoParty : IBattleParty
    {
        public IReadOnlyList<PartyMember> Members() => [];
    }

    private sealed class CountingUnits : IUnitArchetypes
    {
        public int Reads { get; private set; }

        public int LastUnit => 1;

        public byte[]? Read(int unit)
        {
            Reads++;
            return null;
        }
    }

    private sealed class NoPurse : IBattlePurse
    {
        public int? Money() => null;

        public int? Mag() => null;
    }

    private sealed class NoBattle : IBattleScene
    {
        public bool InBattle() => false;
    }

    private sealed class NoField(bool roaming = false) : IFieldReads
    {
        public bool InFreeRoam() => roaming;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }
}
