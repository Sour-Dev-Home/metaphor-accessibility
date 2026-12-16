using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Speaks the focus as the player moves through a reply choice (#95). The first menu cursor whose input the game
/// handles after a choice opens is taken as the choice's (decided in #95 that choices use the shared cursor; which
/// cursor the game uses is <c>[NEEDS VERIFICATION]</c>, docs/raw-sources/spike-session-2-2026-11-16.md). Each option it
/// settles on is said as "option, n of total": the first after "Choice, N options" (#82) finishes, each later one cutting off
/// the last. Options are the choice message's lines, as #82 reads them. The game can hide some of them (#2041), so on the
/// talk-choice screen the row's own line number says which option it is, and a row whose option can't be told, or whose
/// message isn't known, says its position alone. The choice ends at the next dialogue line.
/// Safe to call from several threads.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.Dialogue)]
public sealed class ChoiceFocus : IChoiceRequestObserver, ILineRequestObserver, ICursorObserver
{
    private readonly IMessageLookup messages;
    private readonly IAnnouncer announcer;
    private readonly TextCleaner cleaner;
    private readonly Action<int?>? firstOption;
    private readonly Lock gate = new();
    private ChoiceRequested? open;
    private IReadOnlyList<string> options = [];
    private long? choiceCursor;
    private int? lastIndex;

    /// <param name="messages">Where the choice's options are looked up.</param>
    /// <param name="announcer">Where each option is said.</param>
    /// <param name="cleaner">Turns the game's text into what is said.</param>
    /// <param name="firstOption">Told just before a choice's first option is said, when the options are on screen, so
    /// the count held for them is said first (<see cref="DialogueAnnouncer.Release(int?)"/>, #814), with how many options
    /// the screen shows, null when unknown.</param>
    public ChoiceFocus(IMessageLookup messages, IAnnouncer announcer, TextCleaner cleaner, Action<int?>? firstOption = null)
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
            open = choice;
            options = found;
            choiceCursor = null;
            lastIndex = null;
        }
    }

    /// <summary>A dialogue line follows the choice, so it has closed.</summary>
    public void Observe(LineRequested line)
    {
        ArgumentNullException.ThrowIfNull(line);
        Close();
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
            Close();
            return;
        }
        var talk = CursorScreens.IdOf(input.ScreenClass) == CursorScreenId.TalkChoice;
        bool first;
        string? option;
        string? hint;
        int total;
        lock (gate)
        {
            // A talk choice's count is the screen's own, as a masked one shows fewer rows than its message has lines; 0
            // when it isn't read, and then the row says its number alone, not a total that may count hidden rows.
            total = !talk ? options.Count : input.Count is { } count and > 0 ? count : 0;
            var unknown = talk && total == 0;
            if (open is null || input.Index < 0 || (input.Index >= total && !unknown)
                || (choiceCursor is { } cursor && cursor != input.Manager) || lastIndex == input.Index)
            {
                return;
            }
            first = choiceCursor is null;
            choiceCursor = input.Manager;
            lastIndex = input.Index;
            var line = LineOf(input, total);
            option = line is { } at && at < options.Count ? options[at] : null;
            hint = line is { } known ? RowHint(open, known) : null;
        }
        if (first)
        {
            firstOption?.Invoke(total > 0 ? total : null);
        }
        var position = total == 0 ? $"{input.Index + 1}"
            : option is null || SayPositions(first) ? $"{input.Index + 1} of {total}"
            : null;
        announcer.Announce(new Announcement(
            SpeechJoin.Parts(new[] { option, hint, position }.OfType<string>()), Interrupt: !first));
    }

    // Which of the message's lines the focused row is, called with the gate held: the row itself when every line is
    // shown, else the number the screen keeps for it (ChoiceIdRows.TalkChoice), or null when that can't be so. Rows keep
    // the lines' order, so the rows above and below must fit the lines above and below. With no lines to check it
    // against, the number is taken as it is, for the hint only; with no count, it is only kept inside the lines.
    private int? LineOf(CursorInput input, int total) =>
        total > 0 && total == options.Count ? input.Index
        : input.RowId is { } line && line >= input.Index
            && (options.Count == 0 || line - input.Index <= options.Count - Math.Max(total, input.Index + 1)) ? line
        : null;

    private void Close()
    {
        lock (gate)
        {
            open = null;
            options = [];
            choiceCursor = null;
            lastIndex = null;
        }
    }

    /// <summary>What a row says after its option, from the choice and the row's line in its message; none when unset
    /// (#2041, <see cref="RestMenu.Hint"/>).</summary>
    public Func<ChoiceRequested, int, string?> RowHint { get; init; } = (_, _) => null;

    /// <summary>Whether an option says its "n of total" after it (#664), asked with whether it is the choice's first
    /// option; on by default.</summary>
    public Func<bool, bool> SayPositions { get; init; } = _ => true;

    /// <summary>Puts the options' values in, read as the choice opens (#1974, <see cref="MessageValues"/>); as they are
    /// when unset.</summary>
    public Func<string, string> Fill { get; init; } = text => text;
}
