namespace Metaphor.Core.Messages;

/// <summary>Passes a choice the scripts opened by number (#1952) on as the choice and select window the label route
/// reports, so every feature that speaks a scripted choice speaks it. On game build 548ddc95… (Steam build 18330018)
/// <c>MsgRequestSelectID</c>'s request holds a file number and two positions where the label route's holds what it
/// looked its two labels up to, and opens the window without the label route's window call
/// (docs/raw-sources/select-by-id-route-2026-12-11.md). That pair was the compile id and the position in play, so the
/// labels are read as those positions' in the file compiled under the number; that the script's number (what
/// <c>MsgOpen</c> returned) is a compile id is [NEEDS VERIFICATION], and when it isn't, both labels are null. The window
/// is reported here, after the choice, in the label route's order.</summary>
public sealed class ChoicesById : IChoiceByIdObserver
{
    private readonly IMessageByReference files;
    private readonly MessageEvents events;

    public ChoicesById(IMessageByReference files, MessageEvents events)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(events);
        this.files = files;
        this.events = events;
    }

    /// <summary>Reports the choice and its window, each label null when no file known under the id holds its
    /// position.</summary>
    public void Observe(ChoiceRequestedById choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        var prompt = Label(choice.File, choice.Prompt);
        var options = Label(choice.File, choice.Choice);
        events.ChoiceOpened(new ChoiceRequested(choice.Kind, prompt, options));
        events.SelectOpened(new SelectRequested(choice.Kind, prompt, options));
    }

    private string? Label(int file, int position) =>
        file < 0 || position < 0 ? null : files.Find(new MessageReference(file, position))?.Label;
}
