using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Wires the scene descriptions (#1563): the cards from <c>data/scene-cards</c>, the playback after the
/// dialogue's lines so a summary queues behind the line, and the details key after the context keys.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.SceneDescriptions)]
internal static class SceneDescriptionsWiring
{
    /// <param name="context">The feature context.</param>
    /// <param name="speech">The dialogue window's speech, stopped as the window closes, as the lines' is.</param>
    public static void Register(FeatureContext context, SpeechSource speech)
    {
        var log = context.Log;
        var report = context.Report;
        // First among the file observers here, so every reader of the cards sees an edited one at its scene's start (#2494).
        var files = new SceneCardFiles(
            Path.Combine(context.ModFolder, "data", "scene-cards"), problem =>
            {
                log?.Requested("SceneCards", problem);
                report?.Note($"scene-card problem: {problem}");
            });
        context.Events.ObserveFiles(files);
        var cards = files.Cards;
        var output = context.Output(DialogueFeature.Dialogue, DialogueFeature.SceneDescriptions);
        // The hero name through GameNames.Typed, which hands it to the log scrubber before it is returned, so a
        // description that says it is logged with the name scrubbed (#824, ModComposition's TypedNameRead).
        var names = context.Names;
        var text = new DescriptionText(context.Cleaner, () => names.Typed(TypedName.Hero));
        // The flag key (#1021), testing: flags go to the report log; its tip comes once with a description.
        var flagOutput = context.Output(DialogueFeature.DescriptionFlags);
        // Flags need the descriptions on too; Output is on while any of its features is, so both are asked here.
        bool FlagsOn() => flagOutput.IsOn && output.IsOn;
        var flags = new DescriptionFlags(context.Clock, line => report?.Note(line), flagOutput.Now)
        {
            On = FlagsOn,
        };
        var settings = context.Settings;
        var tips = context.Tips;
        var cueOutput = context.Output(DialogueFeature.MovieCuePauses);
        var cuePause = new MovieCuePause(() => cueOutput.IsOn && output.IsOn, context.Clock, CueHoldLimitMilliseconds)
        {
            Note = report is null ? null : report.Note,
        };
        // The boot movie is described once ever (#2160).
        var bootMovie = new BootMovieOnce(
            () => output.IsOn, () => cards.ContainsKey(BootMovieOnce.Scene),
            () => settings.Current.HasHeardTip(BootMovieOnce.MarkerId),
            () => tips.Remember(BootMovieOnce.MarkerId));
        context.Events.ObserveFiles(bootMovie);
        context.Layouts.Observe(bootMovie);
        // A silent opening's summary (#2495) is its own source of speech, so a line can stop it and nothing else.
        var openingSpeech = context.Stoppable.Source();
        var voice = context.Find<VoicePlayingNow>();
        var opening = new SilentOpening(
            context.Clock, () => voice?.Read() != false, openingSpeech.Through(output.Reader), () =>
            {
                openingSpeech.Shown();
                openingSpeech.StopSpeaking();
            })
        {
            Probe = log is null ? null : log.Capture,
        };
        // A press with nothing to read is answered by a sound, never by silence or by words over the actors (#2519).
        void Nothing()
        {
            report?.Note("details key: nothing to read");
            output.Cues.Play(Cue.NothingToRead);
        }
        SceneDescriptions? descriptions = null;
        var cueCards = new MovieCueDescriptions(cards, cuePause, (scene, entry) =>
        {
            descriptions!.Cue(scene, entry);
            tips.Say(MovieHoldKeys.TipId, MovieHoldKeys.TipText, cueOutput.Now);
        })
        {
            Untouched = bootMovie.Untouched,
        };
        descriptions = new SceneDescriptions(
            cards, context.Library, text, speech.Through(output.Reader), speech.Through(output.Now), context.History)
        {
            On = () => output.IsOn,
            LinesWait = () => settings.Current.IsOn(DialogueFeature.LineWhenShown),
            // The capture probe (#1019): the message log is there in dev mode only.
            Probe = log is null ? null : log.Capture,
            MovieCardSkipped = cueCards.CardSkipped,
            Untouched = bootMovie.Untouched,
            Opening = opening,
            Nothing = Nothing,
            Said = flags.Said,
            TipMayFollow = () =>
            {
                if (FlagsOn())
                {
                    tips.Say(
                        DescriptionFlags.TipId,
                        DescriptionFlags.TipText(
                            DescriptionFlagKey.Binding.From(settings.Current),
                            DescriptionFlagKey.ButtonsBinding.From(settings.Current), context.LastDevice.Current),
                        flagOutput.Now);
                }
            },
        };
        context.Events.ObserveFiles(descriptions);
        context.Events.ObserveLines(descriptions);
        context.Events.ObserveShownLines(descriptions);
        RegisterMovieCues(context, cuePause, cueCards);
        // The key is the scene's own between its lines too (#2495). With no free-roam read nothing ends a scene, so it
        // stays with the window's lines.
        var roam = context.Find<FreeRoamNow>();
        DescribedSceneSpan? Span(Func<DescribedScene?> playing) => roam is null
            ? null
            : new(playing, () => roam.Read() || context.BattleScene.InBattle(),
                ShoulderTaps.MenuOpen(context.Screens, context.Cursors), context.Clock);
        var span = Span(() => descriptions.Playing);
        var anySpan = Span(() => descriptions.AnyPlaying);
        context.AddControls(settings.Input(DialogueFeature.SceneDescriptions, new EveryKeysRead(descriptions.Poll)));
        context.AddControls(context.Settings.Input(
            DialogueFeature.SceneDescriptions,
            new SceneDescriptionKey(context.Settings.Live(SceneDescriptionBindings.From), () =>
            {
                report?.Note("details key: the mod's");
                // While a movie waits at a cue the details key lets it go on; while it plays past a detail cue the key
                // pauses it to read that (#2489); otherwise it reads the description.
                // A press as a cue has just paused the movie was meant for the playing one: the description reads on.
                if (!cuePause.JustPaused && !cuePause.Continue() && !cuePause.AskMinor())
                {
                    descriptions.Details();
                }
            })
            {
                AlsoActive = () => cuePause.Holding || cuePause.MinorReady,
                InScene = lineUp => span?.Playing(lineUp) == true,
                InAnyScene = lineUp => anySpan?.Playing(lineUp) == true,
                Nothing = () =>
                {
                    if (descriptions.MovieCardReady)
                    {
                        descriptions.Details();
                    }
                    else
                    {
                        Nothing();
                    }
                },
                LeftToGame = () => report?.Note("details key: left to the game"),
            }));
        context.AddControls(context.Settings.Input(
            DialogueFeature.DescriptionFlags,
            new DescriptionFlagKey(() => DescriptionFlagKey.Binding.From(settings.Current), flags.Press)
            {
                On = FlagsOn,
                Buttons = () => DescriptionFlagKey.ButtonsBinding.From(settings.Current),
            }));
    }

    /// <summary>How long a movie waits at a cue for the player before it goes on by itself (#1018): longer than the
    /// longest description (200 characters, #1018's caps) takes to read.</summary>
    public const long CueHoldLimitMilliseconds = 60_000;

    // The movie cue pauses (#1018): the pause the movie playing step's hook finds (HookServicesBuilder), hearing every
    // pause call and every movie's play (#2160), armed by each movie's card. On only with the descriptions on too, so a
    // movie never waits in silence. While it holds a movie the game gets no input, and confirm lets the movie go on.
    private static void RegisterMovieCues(FeatureContext context, MovieCuePause cuePause, MovieCueDescriptions cueCards)
    {
        context.Provide(cuePause);
        context.MoviePauseCalls.Observe(cuePause, () => cuePause.Wanted);
        context.Events.ObserveFiles(cueCards);
        context.InputBlocks.Add(cuePause);
        var keys = new MovieHoldKeys(cuePause.Continue);
        context.InputBlocks.Add(keys);
        context.AddControls(context.Settings.Input(DialogueFeature.MovieCuePauses, keys));
    }
}
