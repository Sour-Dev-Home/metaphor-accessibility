using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Messages;

namespace Metaphor.Hooks;

// Message events (#52, #56, #82, #86): one hook per game function decodes each call once and hands the event to
// HookServices.Messages, whose observers keep compiled messages, speak requested lines and opened choices and, in dev
// mode, log them.
// The loader's adapter passes every call through unchanged (#88).

/// <summary>Reports each message file the game compiles. Signature and argument shape are MF.Toolkit's
/// (docs/raw-sources/game-text-hooks-community-2026-11-15.md), checked on this build
/// (docs/raw-sources/mf-toolkit-message-signatures-2026-11-15.md).</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class MessageFileHook : IGameHook, IObserves5
{
    private readonly MessageEvents events;

    public MessageFileHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        events = services.Messages;
    }

    public string SignatureName => "CompileMsgFile";

    /// <summary>MF.Toolkit MessageService.cs line 37 declares the length and param4 as int, param5 as byte and the
    /// return as uint; only the low 32 bits of the length and param4 are read.</summary>
    public void Observe(nint msgSrc, nint msgSrcLength, nint msgFile, nint param4, nint param5)
    {
        // MF.Toolkit reads the path as ANSI; the source read as UTF-8 gave readable English on this build
        // (docs/raw-sources/message-listening-run-2026-11-16.md). A file whose source can't be read is skipped.
        if (ModuleMemoryReader.ReadUtf8(msgSrc, (int)msgSrcLength) is { } source)
        {
            events.Compiled(new MessageFileCompiled(
                ModuleMemoryReader.ReadAnsiString(msgFile) ?? "(unreadable path)", (int)param4, source));
        }
    }
}

/// <summary>Reports each line the game asks for by label. The function, its arguments and the name (ours) are in
/// docs/raw-sources/msg-request-functions-2026-11-16.md; that its pointer is the label is from
/// docs/raw-sources/msg-request-run-2026-11-16.md.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class DialogueLineHook : IGameHook, IObserves3
{
    private readonly MessageEvents events;
    private readonly DialogueWindowPointer dialogueWindow;

    public DialogueLineHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        events = services.Messages;
        dialogueWindow = services.DialogueWindow;
    }

    public string SignatureName => "MsgRequestByName";

    public void Observe(nint kind, nint label, nint options)
    {
        // A label that can't be read is skipped.
        if (ModuleMemoryReader.ReadAnsiString(label) is { } name)
        {
            events.Requested(new LineRequested((int)kind, name, dialogueWindow.ReadLine() is { StillUp: true }));
        }
    }
}

/// <summary>Reports each line the game puts in its message window (#526), whichever route asked for it: every
/// <c>MsgRequest…</c> inner function and the by-hash routes with no scripted caller end in this one function. Its
/// arguments are the window, a request block and a flag; the block holds the kind at <c>+4</c> and the MD5 of the
/// line's label at <c>+0x98</c>. The function, the block and the name (ours) are in
/// docs/raw-sources/msg-window-show-line-2026-11-20.md, game build 548ddc95… (Steam build 18330018). Only those 20
/// bytes and the five message variables' slots (#1720, <see cref="DialogueWindowPointer.ReadMessageVariable"/>) are
/// read, with the state of the line the window holds and whether it keeps this one for later (#1759,
/// docs/findings/early-line-request-is-deferred-static.md); in dev mode each call is logged as a <c>request</c> record
/// with the kind, hash and non-empty slots, and a <c>line-window</c> record with those states, no text. A line asked for
/// while the one before it is still up is reported once the game has decided, right after the call; any other line
/// before it, as ever.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class DialogueShownLineHook : IGameHook, IObserves3Around
{
    private const int KindOffset = 4;
    private const int LabelHashOffset = 0x98;
    private const int LabelHashLength = 16;

    private readonly MessageEvents events;
    private readonly MessageLog? log;
    private readonly DialogueWindowPointer dialogueWindow;

    public DialogueShownLineHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        events = services.Messages;
        log = services.Log;
        dialogueWindow = services.DialogueWindow;
    }

    public string SignatureName => "MsgWindowShowLine";

    public Action? Observe(nint window, nint request, nint flag)
    {
        var hash = new byte[LabelHashLength];
        // A block that can't be read is skipped.
        if (ModuleMemoryReader.ReadInt32(request + KindOffset) is not { } kind
            || !ModuleMemoryReader.ReadBytes(request + LabelHashOffset, hash))
        {
            return null;
        }
        var (numbers, slots) = ReadVariables();
        var line = new LineShown(kind, Convert.ToHexString(hash), numbers);
        log?.Requested(SignatureName,
            string.Create(CultureInfo.InvariantCulture, $"kind={kind} hash={line.LabelHash}{slots}"));
        // Read before the original runs, which resets the count-down to the close.
        var before = dialogueWindow.ReadLine();
        var type = log is null ? null : dialogueWindow.ReadBoxType();
        if (before is { StillUp: true })
        {
            return () =>
            {
                var pending = dialogueWindow.ReadPending();
                log?.LineWindow(line.LabelHash, type, before, pending);
                events.Shown(line with { Deferred = pending is not null and not 0 });
            };
        }
        events.Shown(line);
        return log is null ? null : () => log.LineWindow(line.LabelHash, type, before, dialogueWindow.ReadPending());
    }

    // The message variables as the line is shown, for a Royal Virtue rise's amount (#1720): each slot's int under tag
    // 1, and in dev mode every non-empty slot for the log, which pins where a rise keeps its amount
    // (MessageVariables, [NEEDS VERIFICATION]). A slot that can't be read is null and unlogged.
    private (int?[]? Numbers, string Slots) ReadVariables()
    {
        var numbers = new int?[MessageVariables.Count];
        var slots = "";
        var slot = new byte[MessageVariables.Length];
        var any = false;
        for (var n = 0; n < MessageVariables.Count; n++)
        {
            if (!dialogueWindow.ReadMessageVariable(n, slot))
            {
                continue;
            }
            any = true;
            numbers[n] = MessageVariables.Number(slot);
            if (log is not null)
            {
                slots += MessageVariables.Describe(n, slot);
            }
        }
        return (any ? numbers : null, slots);
    }
}

/// <summary>Reports each choice the game opens (#82). The function (what <c>MsgRequestSelect</c> calls), its six
/// arguments and the name (ours) are in docs/raw-sources/msg-select-functions-2026-11-16.md; that its second and third
/// are the prompt's and the choice's labels is from docs/raw-sources/spike-session-1-2026-11-16.md. Only the kind's
/// low 32 bits and the two labels are read.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class DialogueChoiceHook : IGameHook, IObserves6
{
    private readonly MessageEvents events;

    public DialogueChoiceHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        events = services.Messages;
    }

    public string SignatureName => "MsgRequestSelectByName";

    public void Observe(nint kind, nint promptLabel, nint choiceLabel, nint fourth, nint options, nint sixth) =>
        events.ChoiceOpened(new ChoiceRequested(
            (int)kind, ModuleMemoryReader.ReadAnsiString(promptLabel), ModuleMemoryReader.ReadAnsiString(choiceLabel)));
}

/// <summary>Reports each choice the scripts open by number (#1952): the function <c>MsgRequestSelectID</c> and its
/// three siblings call, which opens the select window without <see cref="DialogueChoiceHook"/>'s function or
/// <see cref="SelectWindowHook"/>'s. Its six arguments (the kind, a message file's number, then the prompt's and the
/// choice's positions in that file, each 32 bits, then two more the scripts' call passes as -1 and 0; that the number is
/// a compile id is [NEEDS VERIFICATION]) and the name (ours) are in
/// docs/raw-sources/select-by-id-route-2026-12-11.md. All six are passed on, as the stack-passed fifth and sixth must
/// be; only the first four's low 32 bits are read, and nothing is dereferenced.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class DialogueChoiceByIdHook : IGameHook, IObserves6
{
    private readonly MessageEvents events;

    public DialogueChoiceByIdHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        events = services.Messages;
    }

    public string SignatureName => "MsgRequestSelectById";

    public void Observe(nint kind, nint file, nint prompt, nint choice, nint fifth, nint sixth) =>
        events.ChoiceOpenedById(new ChoiceRequestedById((int)kind, (int)file, (int)prompt, (int)choice));
}

/// <summary>Reports each select window any game code opens (#569): the function <see cref="DialogueChoiceHook"/>'s
/// calls, which the name entry and the difficulty list also call themselves. Its arguments (the kind, then the prompt's
/// and the choice's labels as C strings) and the name (ours) are in docs/raw-sources/yes-no-dialog-text-2026-11-20.md.
/// Only the kind's low 32 bits and the two labels are read.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class SelectWindowHook : IGameHook, IObserves5
{
    private readonly MessageEvents events;

    public SelectWindowHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        events = services.Messages;
    }

    public string SignatureName => "SelectWindowRequest";

    public void Observe(nint kind, nint promptLabel, nint choiceLabel, nint fourth, nint options) =>
        events.SelectOpened(new SelectRequested(
            (int)kind, ModuleMemoryReader.ReadAnsiString(promptLabel), ModuleMemoryReader.ReadAnsiString(choiceLabel)));
}
