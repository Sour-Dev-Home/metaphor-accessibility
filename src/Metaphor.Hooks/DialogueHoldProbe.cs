#if DEBUG
using System.Diagnostics.CodeAnalysis;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;

namespace Metaphor.Hooks;

/// <summary>The dialogue hold probe (#1512): in a Debug build with <see cref="File"/> in the mod's folder, the input
/// controls end with a <see cref="DialogueAdvanceHold"/>, so it gets only what every other control (F2's settings menu
/// among them) hands on. The file's content is the hold in seconds. No game hook: it rides the pad and keyboard read
/// hooks and the existing dialogue window, line and choice reads. A Release build doesn't compile it.</summary>
internal static class DialogueHoldProbe
{
    public const string File = "opt-in-dialogue-hold.txt";

    /// <summary><paramref name="controls"/>, plus the hold when the opt-in file is there.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A probe's opt-in file must never stop the mod.")]
    public static IReadOnlyList<IInputControls> With(
        IReadOnlyList<IInputControls> controls, string modFolder, MessageEvents events, IAnnouncer announcer,
        MenusOpenRead menus, IInputBlock? block, MessageLog? log)
    {
        var path = Path.Combine(modFolder, File);
        if (HookOptIn.Decide(devOnly: true, File, devBuild: true, _ => System.IO.File.Exists(path)) !=
            HookInclusion.Included)
        {
            return controls;
        }
        string? text;
        try
        {
            text = System.IO.File.ReadAllText(path);
        }
        catch (Exception)
        {
            text = null;
        }
        var seconds = DialogueAdvanceHold.Seconds(text);
        var hold = new DialogueAdvanceHold(
            seconds, () => Environment.TickCount64,
            () => menus.IsOpen() || block?.BlocksPad == true || block?.BlocksKeys == true,
            () => announcer.Announce(new Announcement("Holding", Interrupt: false)),
            line => log?.DialogueHold(line));
        events.ObserveChoices(hold);
        events.ObserveSelects(hold);
        events.ObserveShownLines(hold);
        log?.DialogueHold($"dialogue hold: on hold={seconds}s ({File})");
        return [.. controls, hold];
    }
}
#endif
