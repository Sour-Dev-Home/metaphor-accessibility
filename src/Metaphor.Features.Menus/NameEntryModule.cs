using Metaphor.Core.Features;
using Metaphor.Core.Input;

namespace Metaphor.Features.Menus;

/// <summary>The name entry screen (#585): the title and refusals through the reader, typed characters as private
/// announcements. Its own module, registered after the dialogue's, so a refused name's line is heard by the dialogue's
/// lines first, as before #784.</summary>
public sealed class NameEntryModule : IFeatureModule
{
    /// <summary>None of its own: <see cref="MenusFeature.NameEntry"/> is the menus module's.</summary>
    public IEnumerable<Enum> Settings => [];

    public void Register(FeatureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var speech = context.Output(MenusFeature.NameEntry).Reader;
        // The confirm step's hints name the keys bound now (#1566).
        var nameEntry = new NameEntrySpeech(context.Library, speech, context.Cleaner, () => Environment.TickCount64)
        {
            KeyNames = context.BoundKeys,
        };
        context.Events.ObserveShownLines(nameEntry);
        context.Provide(nameEntry);
        context.Find<TypedNameSource>()?.ReadFrom(nameEntry.LastName);
        // The read-back (#585) shares the menus' details binding and speaks as the name entry does.
        var readBack = new NameReadBack(
            nameEntry.ReadBack, speech, context.Settings.Live(now => MenuBindings.From(now, 0, 0)));
        context.AddControls(context.Settings.Input(MenusFeature.NameReadBack, readBack));
        // ADR 0028's one translated press (#1106): the pad's A on this screen becomes one Enter.
        context.Provide(new NameEntryEnter(
            nameEntry.OnScreen, () => context.Settings.Current.IsOn(MenusFeature.NameEntryPadEnter),
            () => Environment.TickCount64));
        // ADR 0028's WM_CHAR row (#870): the on-screen keyboard's characters, posted by the hook on the game's window.
        var characters = new NameEntryCharacters(
            nameEntry.Typing, () => context.Settings.Current.IsOn(MenusFeature.NameEntryKeyboard));
        context.Provide(characters);
        var block = context.Find<IInputBlock>();
        context.AddControls(context.Settings.Input(MenusFeature.NameEntryKeyboard, new NameEntryKeyboard(
            nameEntry, characters.Post, speech, () => block?.BlocksPad == true)));
    }
}
