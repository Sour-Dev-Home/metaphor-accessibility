using Metaphor.Core.Announcements;
using Metaphor.Core.Features;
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
        var descriptions = new SceneDescriptions(
            cards, context.Library, text, speech.Through(output.Reader), speech.Through(output.Now), context.History)
        {
            On = () => output.IsOn,
        };
        context.Events.ObserveFiles(descriptions);
        context.Events.ObserveLines(descriptions);
        context.Events.ObserveShownLines(descriptions);
        context.AddControls(context.Settings.Input(
            DialogueFeature.SceneDescriptions,
            new SceneDescriptionKey(context.Settings.Live(SceneDescriptionBindings.From), descriptions.Details)));
    }
}
