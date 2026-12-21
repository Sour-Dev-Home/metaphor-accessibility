using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>The dialogue project's keys, for the help key and the settings menu's key list (#868, #754). Every binding
/// <see cref="DialogueBindings.From"/> reads is here, with its default from <see cref="DialogueBindings.Default"/>; a
/// test fails when one isn't.</summary>
public static class DialogueKeys
{
    private static readonly DialogueBindings Defaults = DialogueBindings.Default;
    private static readonly DialogueKeyBindings Context = DialogueKeyBindings.Default;

    /// <summary>Every key the project lists, all in dialogue: the repeat and reader keys behind the dialogue's setting,
    /// the context keys behind <see cref="DialogueFeature.DialogueKeys"/>.</summary>
    public static IReadOnlyList<KeyEntry> All { get; } = KeyEntry.WithSecondKeys(
    [
        new(KeyPlaces.Dialogue, DialogueFeature.Dialogue, new(
            "Repeat the last line",
            new("dialogue", "repeatKey", Defaults.RepeatKey), new("dialogue", "repeatButtons", Defaults.RepeatButtons))),
        new(KeyPlaces.Dialogue, DialogueFeature.Dialogue, new(
            "Turn automatic speech on or off",
            new("dialogue", "readerKey", Defaults.ReaderKey), new("dialogue", "readerButtons", Defaults.ReaderButtons))),
        // The context keys (#879), behind their own setting; DialogueKeyBindings.From reads each.
        new(KeyPlaces.Dialogue, DialogueFeature.DialogueKeys, new(
            "Stop the speech",
            new("dialogue", "stopKey", Context.StopKey), new("dialogue", "stopButtons", Context.StopButtons))),
        new(KeyPlaces.Dialogue, DialogueFeature.DialogueKeys, new(
            "Say who is speaking",
            new("dialogue", "speakerKey", Context.SpeakerKey),
            new("dialogue", "speakerButtons", Context.SpeakerButtons))),
        new(KeyPlaces.Dialogue, DialogueFeature.DialogueKeys, new(
            "Say the line on screen",
            new("dialogue", "lineKey", Context.LineKey), new("dialogue", "lineButtons", Context.LineButtons))),
        // The details key (#1563), behind the scene descriptions' setting; SceneDescriptionBindings.From reads it.
        new(KeyPlaces.Dialogue, DialogueFeature.SceneDescriptions, new(
            "Describe the scene",
            new("dialogue", "detailsKey", SceneDescriptionBindings.Default.Key),
            new("dialogue", "detailsButtons", SceneDescriptionBindings.Default.Buttons))
        {
            KeySecond = new("dialogue", "detailsSecondKey", SceneDescriptionBindings.Default.SecondKey),
        }),
        // The flag key (#1021), anywhere, since a movie's card is said with no dialogue window up.
        new(KeyPlaces.Anywhere, DialogueFeature.DescriptionFlags, new(
            "Flag the last description", DescriptionFlagKey.Binding, DescriptionFlagKey.ButtonsBinding)),
    ]);
}
