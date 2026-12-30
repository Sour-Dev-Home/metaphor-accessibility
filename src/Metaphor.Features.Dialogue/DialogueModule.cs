using Metaphor.Core.Features;
using Metaphor.Core.Logging;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The dialogue project's wiring and settings (#784, ADR 0022): lines and choices (#58, #95, #541), the
/// dialogue controls (#58) and context keys (#879), the game's message log (#685), animated cutscenes' subtitles (#888), and the game-over screen's words
/// (#623). It registers after the menus' and the battle's, so
/// its controls take what theirs leave, and it reads the menus' <see cref="PopupOnScreen"/>.</summary>
public sealed class DialogueModule : IFeatureModule
{
    public IEnumerable<Enum> Settings => Enum.GetValues<DialogueFeature>().Select(feature => (Enum)feature);

    public IEnumerable<SettingChoice> Choices => [DialogueSettings.SpeakerNames];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = context.Settings;
        var reader = context.Reader;
        var library = context.Library;
        var cleaner = context.Cleaner;
        var names = context.Names;
        var history = context.History;
        var events = context.Events;
        // Lines go through the reader on/off switch; the repeat and the switch's own state are spoken either way.
        // Auto follows the game's voice language, read on each line (#538); unknown speaks the full line.
        // The window's lines, choices and repeat stop when the window closes (#676), while still the last thing said.
        var windowSpeech = context.Stoppable.Source();
        var dialogueOutput = context.Output(DialogueFeature.Dialogue);
        var dialogueSpeech = dialogueOutput.Reader;
        // The line on screen, recorded spoken or not, for the context keys (#879).
        // Dev mode only: each speaker for the field's trail (#1586), a typed name never as typed.
        var shown = new ShownLine
        {
            Talk = PlaythroughEvents.In(context) is { } happenings
                ? new TalkLog(happenings, new TypedNames(context.Names).Holds, context.Clock)
                : null,
        };
        var dialogue = new DialogueAnnouncer(
            windowSpeech.Through(dialogueSpeech), cleaner, history, context.Time, () => settings.Current.VoicedLines,
            context.VoiceLanguage, () => settings.Current.IsOn(DialogueFeature.ChoiceCount),
            choiceDelayOn: () => settings.Current.IsOn(DialogueFeature.ChoiceDelay), shown: shown)
        {
            SpeakerNames = () => (SpeakerNameLevel)DialogueSettings.SpeakerNames.From(settings.Current),
            OncePerScene = () => settings.Current.IsOn(DialogueFeature.SpeakerOncePerScene),
            AfterWindow = dialogueSpeech,
        };
        // Names kept per scene (#1408) end their scene when free roam comes back; with no free-roam read, never.
        if (context.Find<FreeRoamNow>() is { } freeRoam)
        {
            context.AddControls(settings.Input(
                DialogueFeature.SpeakerOncePerScene,
                new SceneEnds(freeRoam.Read, context.Clock, dialogue.EndScene)));
        }
        // The game-over screen's words follow its voiced line once the window closes (#623); they go through the
        // dialogue's setting like the line before them.
        var gameOver = new GameOverScreen(new ShownSpeakers(library, names), dialogue, dialogueSpeech, context.LastDevice)
        {
            KeyNames = context.BoundKeys,
        };
        // The bindings are the settings file's (#661), worked out again only when it changes. While a pop-up is up,
        // the repeat binding says its page again; the menus' module, which registers first, provides it.
        var dialogueBindings = settings.Live(DialogueBindings.From);
        var popup = context.Find<PopupOnScreen>();
        // Then the battle results line while its screen is up (#1092); the battle module registers first too.
        var onScreen = DialogueControls.OnScreen(popup, context.Find<BattleResultsOnScreen>());
        var loot = context.Find<LootOnScreen>();
        var row = context.Find<FocusedRowOnScreen>();
        var controls = new DialogueControls(
            dialogueBindings, history, reader, windowSpeech.Through(dialogueOutput.Now),
            () =>
            {
                dialogue.EndConversation();
                gameOver.WindowClosed();
            },
            windowSpeech, onScreen,
            () => settings.Current.IsOn(DialogueFeature.WindowCloseStop))
        {
            // Then the loot screen's description and a menu's focused row, which never hide the binding (#1305); each
            // behind its own setting while tested.
            // The row first: it is forgotten when the menus close, so a menu open after a chest says its row.
            // Free roam ends both (#1760): X is the melee attack there, and the screens that kept them have closed.
            Lingering = DialogueControls.LingeringOffFreeRoam(
                context.Find<FreeRoamNow>() is { } roam ? roam.Read : null,
                () =>
                {
                    row?.Forget();
                    loot?.Forget();
                },
                DialogueControls.LingeringOf(
                    () => settings.Current.IsOn(DialogueFeature.RepeatRow) ? row?.Said : null,
                    () => settings.Current.IsOn(DialogueFeature.RepeatLoot) ? loot?.Said : null)),
            TakenByGame = press => row?.IsTaken(press) == true,
        };
        // Lines and choices name each speaker as the screen shows it (#81).
        var (lines, choices) = DialogueSpeech.Shown(
            library, names, dialogue,
            () => settings.Current.IsOn(DialogueFeature.Dialogue) && settings.Current.IsOn(DialogueFeature.Narration),
            () => settings.Current.IsOn(DialogueFeature.VirtueRise),
            context.LineValues is { } values ? values.Fill : null, context.SpeechProgress,
            () => settings.Current.IsOn(DialogueFeature.LineWhenShown));
        events.ObserveLines(lines);
        events.ObserveShownLines(lines);
        events.ObserveShownLines(gameOver);
        // Animated cutscenes' subtitles reach no dialogue hook: their event file and the subtitle layout's fades say
        // them (#888).
        var subtitles = new MovieSubtitles(
            dialogue,
            () => settings.Current.IsOn(DialogueFeature.Dialogue)
                && settings.Current.IsOn(DialogueFeature.MovieSubtitles),
            context.VoiceLanguage,
            context.TextLanguage,
            context.Log is { } log ? log.SubtitlesNote : null);
        events.ObserveFiles(subtitles);
        context.Layouts.Observe(subtitles);
        // A choice's prompt, spoken as it opens, isn't spoken again when the window shows it (#541).
        events.ObserveChoices(lines);
        events.ObserveChoices(choices);
        events.ObserveChoices(new RestMenu(
            context.Output(DialogueFeature.RestMenu).Reader, () => settings.Current.IsOn(DialogueFeature.Dialogue)));
        // A choice's count waits for its first option, when the options are on screen (#814).
        var choiceFocus = new ChoiceFocus(
            library, dialogueOutput.Now, cleaner, dialogue.Release)
        {
            SayPositions = new PositionSpeech(() => settings.Current).Say,
            Fill = context.LineValues is { } optionValues ? optionValues.Fill : text => text,
            RowHint = (choice, line) =>
                settings.Current.IsOn(DialogueFeature.RestMenu) ? RestMenu.Hint(choice, line) : null,
        };
        events.ObserveChoices(choiceFocus);
        events.ObserveLines(choiceFocus);
        // A reply choice opened outside the scripts reaches only the select window call (#541).
        var selectChoices = new SelectWindowChoices(lines, choices, choiceFocus);
        events.ObserveChoices(selectChoices);
        events.ObserveSelects(selectChoices);
        // After the above, which holds the options of a choice only the window reports, so the window call can say a
        // choice with no options (#744, #814).
        events.ObserveSelects(choices);
        context.Cursors.Observe(choiceFocus);
        // The game's message log, each line's speaker and words where its rows can be read (#685).
        context.Cursors.Observe(new MessageLogFocus(context.Output(DialogueFeature.MessageLog).Now)
        {
            Rows = context.Find<IMessageLogRows>(),
        });
        // The input frame (#301) hands the controls each read and, with it, the dialogue window's message pointer
        // (#232).
        context.AddControls(settings.Input(DialogueFeature.Dialogue, controls));
        // The context keys (#879) take what the dialogue controls leave; who and the line are said outside the reader
        // switch, and stop cuts all speech.
        context.AddControls(settings.Input(
            DialogueFeature.DialogueKeys,
            new DialogueContextKeys(
                settings.Live(DialogueKeyBindings.From), shown, context.Output(DialogueFeature.DialogueKeys).Now,
                context.Stoppable.StopAll)));
        // Scene descriptions (#1563): after the lines, so a summary queues behind its line.
        SceneDescriptionsWiring.Register(context, windowSpeech);
        context.AddKeys(DialogueKeys.All);
    }
}

/// <summary>The names the player typed (#1586: never logged), as <paramref name="names"/> reads them, each kept once
/// read, so a read that fails for a moment doesn't let a known name through. Safe from any game thread.</summary>
public sealed class TypedNames(GameNames names)
{
    private readonly GameNames names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly Lock gate = new();
    private readonly HashSet<string> known = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether <paramref name="speaker"/> holds a typed name read now or before.</summary>
    public bool Holds(string speaker)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        var now = new[] { names.Typed(TypedName.Hero), names.Typed(TypedName.Player) };
        lock (gate)
        {
            foreach (var name in now)
            {
                if (!string.IsNullOrWhiteSpace(name))
                {
                    known.Add(name.Trim());
                }
            }
            return known.Any(name => speaker.Contains(name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
