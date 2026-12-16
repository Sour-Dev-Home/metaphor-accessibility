using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Speaks the focus as the player moves through a reply choice (#95). The first menu cursor whose input the game
/// handles after a choice opens is taken as the choice's (decided in #95 that choices use the shared cursor; which
/// cursor the game uses is <c>[NEEDS VERIFICATION]</c>, docs/raw-sources/spike-session-2-2026-11-16.md). Each option it
/// settles on is said as "option, n of total": the first after "Choice, N options" (#82) finishes, each later one cutting off
/// the last. Options are the choice message's lines, as #82 reads them. The choice ends at the next dialogue line.
/// Safe to call from several threads.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.Dialogue)]
public sealed class ChoiceFocus : IChoiceRequestObserver, ILineRequestObserver, ICursorObserver
{
    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Action? firstOption;
    private readonly Lock gate = new();
    private IReadOnlyList<string> options = [];
    private long? choiceCursor;
    private int? lastIndex;

    /// <param name="messages">Where the choice's options are looked up.</param>
    /// <param name="announcer">Where each option is said.</param>
    /// <param name="cleaner">Turns the game's text into what is said.</param>
    /// <param name="firstOption">Told just before a choice's first option is said, when the options are on screen, so
    /// the count held for them is said first (<see cref="DialogueAnnouncer.Release()"/>, #814).</param>
    public ChoiceFocus(IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, Action? firstOption = null)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cleaner);
        this.messages = messages;
        this.announcer = announcer;
        this.cleaner = cleaner;
        this.firstOption = firstOption;
    }

    /// <summary>A choice opened: the next cursor to become active is its own. One whose options have no message is not
    /// followed.</summary>
    public void Observe(ChoiceRequested choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        var text = choice.ChoiceLabel is { } label ? messages.Find(label)?.Text : null;
        // Filled and cleaned now: the game empties the values' slots as it draws the options (#1974).
        var found = ChoiceOptions.From(text is null ? null : Fill(text), cleaner);
        lock (gate)
        {
            options = found;
            choiceCursor = null;
            lastIndex = null;
        }
    }

    /// <summary>A dialogue line follows the choice, so it has closed.</summary>
    public void Observe(LineRequested line)
    {
        ArgumentNullException.ThrowIfNull(line);
        lock (gate)
        {
            options = [];
            choiceCursor = null;
            lastIndex = null;
        }
    }

    /// <summary>Speaks the option where the choice's cursor settled, when that changed. A move is skipped: the game can
    /// refuse one and put the cursor back on its next call.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        // The message log's cursor (#685) is never a choice's, even opened while a choice waits for its cursor.
        if (input.IsMove || input.ScreenClass == MessageLogFocus.ScreenClass)
        {
            return;
        }
        if (input.ScreenClass == CursorScreens.YesNoDialogClass)
        {
            // A scripted yes/no (the save prompt) shows the yes/no dialog, whose focus the menus speak (#569): leave
            // it to them, and close the choice so no later cursor is taken for it.
            lock (gate)
            {
                options = [];
                choiceCursor = null;
                lastIndex = null;
            }
            return;
        }
        bool first;
        string option;
        int total;
        lock (gate)
        {
            total = options.Count;
            if (input.Index < 0 || input.Index >= total
                || (choiceCursor is { } cursor && cursor != input.Manager) || lastIndex == input.Index)
            {
                return;
            }
            first = choiceCursor is null;
            choiceCursor = input.Manager;
            lastIndex = input.Index;
            option = options[input.Index];
        }
        if (first)
        {
            firstOption?.Invoke();
        }
        announcer.Announce(new Announcement(
            SayPositions(first) ? SpeechJoin.Parts([option, $"{input.Index + 1} of {total}"]) : option, Interrupt: !first));
    }

    /// <summary>Whether an option says its "n of total" after it (#664), asked with whether it is the choice's first
    /// option; on by default.</summary>
    public Func<bool, bool> SayPositions { get; init; } = _ => true;

    /// <summary>Puts the options' values in, read as the choice opens (#1974, <see cref="MessageValues"/>); as they are
    /// when unset.</summary>
    public Func<string, string> Fill { get; init; } = text => text;
}
