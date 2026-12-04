using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Speaks the game's message log, the backlog of recent dialogue, as the player moves through it (#685): each
/// line the cursor settles on says its speaker, its words and its position ("Ada: Off we go. 24 of 29"), with "Message
/// log, " before it on opening, each cutting off the one before (ADR 0023). A line whose words can't be read says
/// "Line n of total". The log is the screen whose cursor's owner is <see cref="ScreenClass"/>; the hook layer names it
/// from the log's update (docs/findings/message-log-screen-static.md) and reads its rows
/// (docs/findings/message-log-rows-utf32.md, <c>[NEEDS VERIFICATION]</c> by ear). Safe to call from several
/// threads.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.MessageLog)]
public sealed class MessageLogFocus : ICursorObserver
{
    /// <summary>The message log's class as its run-time type information names it, on game build 548ddc95… (Steam
    /// build 18330018): <c>.?AVUUIC_Common_MessageLog@ui@app@@</c>, docs/findings/message-log-screen-static.md.</summary>
    public const string ScreenClass = "UUIC_Common_MessageLog@ui@app";

    private readonly IAnnouncer announcer;
    private readonly Lock gate = new();
    private long? manager;
    private int? lastIndex;

    /// <summary>Where the log's rows are read, or null when they can't be: then each line says its position only.
    /// </summary>
    public IMessageLogRows? Rows { get; init; }

    /// <param name="announcer">Where the log's lines are said.</param>
    public MessageLogFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>Speaks where the log's cursor settled. A move is skipped, as the game can refuse it. An input equal to
    /// the last one is the log told again after it went uncalled (<see cref="CursorEvents.QuietMilliseconds"/>), so it
    /// was opened again, and says its name; any other screen's input closes it.</summary>
    public void Observe(CursorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.IsMove)
        {
            return;
        }
        bool opened;
        lock (gate)
        {
            if (input.ScreenClass != ScreenClass)
            {
                manager = null;
                lastIndex = null;
                return;
            }
            opened = manager != input.Manager || lastIndex == input.Index;
            manager = input.Manager;
            lastIndex = input.Index;
        }
        var number = input.Count is { } count && count > 0 ? $"{input.Index + 1} of {count}" : $"{input.Index + 1}";
        var line = RowAt(input) is { } row
            ? $"{Said(row)} {number}"
            : opened ? $"line {number}" : $"Line {number}";
        announcer.Announce(new Announcement(opened ? $"Message log, {line}" : line, Interrupt: true));
    }

    // The player's own choice (the row's choice byte, MessageLogRows.ChoiceFlagOffset) is "You chose: <option>", an
    // option of only dots as "silence"; any other row is its speaker, then its text.
    private static string Said(MessageLogRow row) =>
        row.IsChoice ? $"You chose: {ChoiceOptions.Spoken(row.Text)},"
        : $"{(row.Speaker is { } speaker ? speaker + ": " : "")}{row.Text}";

    // The focused row, or null when there's no reader or the read fails: a failed read still says the position.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read of game memory must not silence the line's position.")]
    private MessageLogRow? RowAt(CursorInput input)
    {
        try
        {
            return Rows?.RowAt(input.Manager, input.Index);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
