using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue;

/// <summary>Wires the scene descriptions (#1563): the cards from <c>data/scene-cards</c>, the playback after the
/// dialogue's lines so a summary queues behind the line, and the details key after the context keys.</summary>
internal static class SceneDescriptionsWiring
{
    /// <param name="context">The feature context.</param>
    /// <param name="speech">The dialogue window's speech, stopped as the window closes, as the lines' is.</param>
    public static void Register(FeatureContext context, SpeechSource speech)
    {
        var log = context.Log;
        var cards = SceneCards.Load(
            Path.Combine(context.ModFolder, "data", "scene-cards"),
            problem => log?.Requested("SceneCards", problem));
        var output = context.Output(DialogueFeature.Dialogue, DialogueFeature.SceneDescriptions);
        // The hero name through GameNames.Typed, which hands it to the log scrubber before it is returned, so a
        // description that says it is logged with the name scrubbed (#824, ModComposition's TypedNameRead).
        var names = context.Names;
        var text = new DescriptionText(context.Cleaner, () => names.Typed(TypedName.Hero));
        // The flag key (#1021), testing: flags go to the report log; its tip comes once with a description.
        var flagOutput = context.Output(DialogueFeature.DescriptionFlags);
        var report = context.Report;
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
            Said = (scene, entries) =>
            {
                flags.Said(scene, entries);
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
        context.AddControls(context.Settings.Input(
            DialogueFeature.SceneDescriptions,
            new SceneDescriptionKey(context.Settings.Live(SceneDescriptionBindings.From), () =>
            {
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
