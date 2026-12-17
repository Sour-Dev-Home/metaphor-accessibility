using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Core;

/// <summary>The #55 spike's log of what the game's message functions saw: each message file compiled, with its source
/// text, and each message looked up, with when. Read after a play session to find which call carries the line on
/// screen. Dev mode only (<see cref="DevModeLogs.OpenMessageLog"/>); it holds game text, so it stays in the local mod
/// folder and is never committed. Safe to call from any game thread, and never throws.</summary>
public sealed class MessageLog(TextWriter writer, Func<long> millisecondsSinceStart)
    : IMessageFileObserver, ILineRequestObserver, IChoiceRequestObserver, ISelectRequestObserver, IChoiceByIdObserver,
        ICursorObserver
{
    /// <summary>The log's file name in the mod's folder.</summary>
    public const string FileName = "message-log.txt";

    /// <summary>The function a <see cref="LineRequested"/> came from, as its record names it (#86).</summary>
    private const string LineRequestFunction = "MsgRequestByName";

    private readonly object gate = new();

    /// <summary>A message file the game compiled: the number it gave it, its path, and its source text.</summary>
    public void Observe(MessageFileCompiled file) => Write(() =>
    {
        var source = file.Source ?? "";
        var record = new StringBuilder(Line($"{millisecondsSinceStart()} ms compile id={file.Id} path={file.Path} chars={source.Length}"));
        foreach (var line in source.ReplaceLineEndings("\n").Split('\n'))
        {
            record.Append("  | ").Append(line).AppendLine();
        }
        return record.ToString();
    });

    /// <summary>A message the game looked up, by message number and label index.</summary>
    public void LookedUp(long messageId, int labelIndex) =>
        Write(() => Line($"{millisecondsSinceStart()} ms lookup id={messageId} label={labelIndex}"));

    /// <summary>What a field key read (#181), as the field controls describe it: positions, kinds, ids and reach, numbers
    /// only, so a session can measure the game's units and check its reach test.</summary>
    public void FieldRead(string text) =>
        Write(() => Line($"{millisecondsSinceStart()} ms field {text}"));

    /// <summary>A menu feature's note on what it said and what it couldn't read yet (#622), as the feature words it:
    /// positions and the words it said, so a session can pin what's left.</summary>
    public void MenuNote(string text) =>
        Write(() => Line($"{millisecondsSinceStart()} ms menu {text}"));

    /// <summary>The movie subtitles' note on a movie's first fade (#1178): the voice and text languages read and whether
    /// its lines are said, no game text.</summary>
    public void SubtitlesNote(string text) =>
        Write(() => Line($"{millisecondsSinceStart()} ms subtitles {text}"));

    /// <summary>A capture-build probe's line (<see cref="CaptureLines"/>), as the probe formatted it: numbers and class
    /// names only.</summary>
    public void Capture(string text) =>
        Write(() => Line($"{millisecondsSinceStart()} ms capture {text}"));

    /// <summary>A function the game registered for its scripts: its script name, and where the native function is in
    /// the game module. <paramref name="viaUserdata"/> says the address came from the userdata the game pushed (a game
    /// function behind a shared trampoline) and not from the registered function itself.</summary>
    public void Registered(string name, long rva, bool viaUserdata) =>
        Write(() => Line($"{millisecondsSinceStart()} ms register name={name} rva=0x{rva:x} {(viaUserdata ? "userdata" : "direct")}"));

    /// <summary>A message the game's scripts asked for: which request function ran, and what it was passed, as the
    /// listening hook formatted it.</summary>
    public void Requested(string function, string arguments) =>
        Write(() => Line($"{millisecondsSinceStart()} ms request via={function} {arguments}"));

    /// <summary>What the message window was doing when a line reached it (#1759): the box type and the state of the line it
    /// held before the call, and whether it kept the new line for later after it. Set beside the <c>request</c> records,
    /// it tells an early request from a show. Null is unread, or no line held. Numbers and a label's hash, no text.
    /// </summary>
    public void LineWindow(string labelHash, int? boxType, WindowLine? before, int? pending) => Write(() => Line(
        $"{millisecondsSinceStart()} ms line-window hash={labelHash} type={Number(boxType)} {Held(before)} pending={Number(pending)}"));

    private static string Held(WindowLine? line) => line is { } held
        ? string.Create(CultureInfo.InvariantCulture,
            $"state={held.State} choice={held.Choice} closing={held.Closing} up={(held.StillUp ? 1 : 0)}")
        : "none";

    private static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "?";

    /// <summary>A choice the game's scripts opened (#82): the select request's kind, the prompt's label as
    /// <c>first</c> and the choice's label as <c>second</c> (docs/raw-sources/spike-session-1-2026-11-16.md).</summary>
    public void Observe(ChoiceRequested choice) => Write(() => Line(
        $"{millisecondsSinceStart()} ms select kind={choice.Kind} first={Quoted(choice.PromptLabel)} second={Quoted(choice.ChoiceLabel)}"));

    /// <summary>A select window any game code opened (#569): the request's kind, the prompt's label and the choice's
    /// label.</summary>
    public void Observe(SelectRequested window) => Write(() => Line(
        $"{millisecondsSinceStart()} ms select-window kind={window.Kind} prompt={Quoted(window.PromptLabel)} choice={Quoted(window.ChoiceLabel)}"));

    /// <summary>A choice the scripts opened by number (#1952): the request's kind, the file's compile id and the
    /// prompt's and the choice's positions in it.</summary>
    public void Observe(ChoiceRequestedById choice) => Write(() => Line(
        $"{millisecondsSinceStart()} ms select-id kind={choice.Kind} file={choice.File} prompt={choice.Prompt} choice={choice.Choice}"));

    /// <summary>The selection the game's scripts read back (#93): the value the selected-ID function returned, as 32
    /// bits.</summary>
    public void SelectedId(int id) => Write(() => Line($"{millisecondsSinceStart()} ms selected id={id}"));

    private static string Quoted(string? text) => text is null ? "(unreadable)" : $"\"{LogText.Escaped(text)}\"";

    /// <summary>A sound cue the game set on a CRI ADX2 player (#93, #103): the cue's number, the cue sheet and player
    /// handles, and the calling code (<see cref="CallerTrace"/>). Numbers only, no game text.</summary>
    public void CueSet(int cueId, long acb, long player, CallerTrace caller) => Write(() =>
        Line($"{millisecondsSinceStart()} ms cue id={cueId} acb=0x{acb:x} player=0x{player:x} {caller}"));

    /// <summary>A UI text pane drawn in a new state (#93, second sitting), with its text, if any was read: where
    /// it was (<see cref="PaneText.At"/>) and the text. Game text, so this log stays local.</summary>
    public void PaneDrawn(PaneDrawn pane, string? textAt, string? text) => Write(() =>
        Line($"{millisecondsSinceStart()} ms pane {pane} text={(text is null ? "(none)" : $"{textAt} {Quoted(text)}")}"));

    /// <summary>A message the game resolved by key (#74, #106): which lookup ran, its arguments and its result, as the
    /// listening hook formatted them.</summary>
    public void Resolved(string function, string arguments) =>
        Write(() => Line($"{millisecondsSinceStart()} ms resolve via={function} {arguments}"));

    /// <summary>A string that could be the player's chosen name (#106): only its length, how it compares with the
    /// typed name and where it was, never its text.</summary>
    public void PlayerNameSeen(string function, PlayerNameSighting sighting) =>
        Write(() => Line($"{millisecondsSinceStart()} ms player-name via={function} {sighting}"));

    /// <summary>A name entry screen's box, when its length changed (#585): which screen and the length, never the typed
    /// text (<see cref="Menus.NameEntryFrame.ToString"/>).</summary>
    public void NameEntryChanged(Menus.NameEntryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        Write(() => Line($"{millisecondsSinceStart()} ms name-entry {frame}"));
    }

    /// <summary>A pad's or the keyboard's state as the game read it, when it changed (#58): the source and the state as
    /// the listening hook formatted it. Bit masks only, no game text.</summary>
    public void InputChanged(string source, string state) =>
        Write(() => Line($"{millisecondsSinceStart()} ms input {source} {state}"));

    /// <summary>A read of the message the dialogue window holds, when it changed (#232): its pointer, or <c>?</c> when it
    /// couldn't be read. A pointer only, no game text; <see cref="Replay.SessionLogConverter"/> keeps it.</summary>
    public void WindowRead(long? currentMessage) => Write(() =>
        Line($"{millisecondsSinceStart()} ms msgwindow current={(currentMessage is { } message ? $"0x{message:x}" : "?")}"));

    /// <summary>The dialogue hold probe's line (#1512), as <see cref="Input.DialogueAdvanceHold"/> words it: the press,
    /// the hold and the box's window pointer and line label, no game text.</summary>
    public void DialogueHold(string text) =>
        Write(() => Line($"{millisecondsSinceStart()} ms {text}"));

    /// <summary>The event-hold probe's line (#1424), as <see cref="Messages.EventStartHold"/> words it: the scene's
    /// file name, the timeline's pointer and frame, the reason and the time held, no game text.</summary>
    public void EventHold(string text) =>
        Write(() => Line($"{millisecondsSinceStart()} ms {text}"));

    /// <summary>The Synthesis hold probe's line (#1547), as <see cref="Battle.SynthesisHold"/> words it: skill ids,
    /// the task's and sequence's pointers, the reason and the time held, no game text.</summary>
    public void SynthesisHold(string text) =>
        Write(() => Line($"{millisecondsSinceStart()} ms {text}"));

    /// <summary>A dialogue window hook ran (#206, #232): <c>open</c> for <c>MsgOpen</c>, <c>close</c> for
    /// <c>MsgClose</c>, to set beside the <c>msgwindow</c> records.</summary>
    public void WindowHook(string which) =>
        Write(() => Line($"{millisecondsSinceStart()} ms msgwindow-hook {which}"));

    /// <summary>A tutorial pop-up event (#118): which one (<c>open</c>, or <c>window</c> for a new window state) and its
    /// details as the listening hook formatted them. Numbers, and the window's strings, which are file paths.</summary>
    public void TutorialSeen(string what, string details) =>
        Write(() => Line($"{millisecondsSinceStart()} ms tutorial {what} {details}"));

    /// <summary>A tag spoken as its stand-in because its value wasn't found (#83, #108, #109): the tag's name and its
    /// arguments, which are numbers.</summary>
    public void PlaceholderMissing(string tag, string arguments) =>
        Write(() => Line($"{millisecondsSinceStart()} ms placeholder missing tag={tag} args=\"{LogText.Escaped(arguments)}\""));

    /// <summary>A button icon cleaned, with the game's live action bindings (#1229, <c>ActionBindingsProbe</c>): numbers
    /// only, no game text.</summary>
    public void PadIconBindings(string details) =>
        Write(() => Line($"{millisecondsSinceStart()} ms {details}"));

    /// <summary>A map screen's place text (#545, #586): which part (<c>panel</c>, <c>compose</c> or <c>strip</c>) and
    /// its details as the hook formatted them: numbers, raw reference bytes and the text that was said or read.</summary>
    public void MapSeen(string what, string details) =>
        Write(() => Line($"{millisecondsSinceStart()} ms map {what} {details}"));

    /// <summary>A UI component opened (#691): its class from the game's type information (null when unreadable) and its
    /// address. Identifiers and numbers, no game text.</summary>
    public void UiOpened(string? className, long at) =>
        Write(() => Line($"{millisecondsSinceStart()} ms ui-open class={className ?? "?"} at=0x{at:x}"));

    /// <summary>A 2D movie's probe record (#1356): what happened (<c>play</c>, <c>pause</c>, <c>hold-start</c>,
    /// <c>hold-release</c>), the movie manager's id for it, and details the hook formatted. Numbers only, no game text.
    /// </summary>
    public void MovieSeen(string what, int movie, string details) => Write(() => Line(
        $"{millisecondsSinceStart()} ms movie {what} id={movie}{(details.Length == 0 ? "" : " ")}{details}"));

    /// <summary>A UI component got a request (#809): its class, its address and the request's value (null when it held
    /// none or was unreadable). Identifiers and numbers, no game text.</summary>
    public void UiRequested(string className, long at, int? value) => Write(() => Line(
        $"{millisecondsSinceStart()} ms ui-request class={className} at=0x{at:x} value={value?.ToString(CultureInfo.InvariantCulture) ?? "?"}"));

    /// <summary>A UI component's request, probed byte by byte (#544): its class, its address and the probe's details
    /// as the hook formatted them (numbers, a type name and raw bytes). No game text.</summary>
    public void UiProbed(string className, long at, string details) => Write(() => Line(
        $"{millisecondsSinceStart()} ms ui-probe class={className} at=0x{at:x} {details}"));

    /// <summary>A UI layout started an animation (#691), which is how its open function shows it: the layout's class
    /// (null when unreadable), its address and the animation's number (null when unreadable). Identifiers and numbers,
    /// no game text.</summary>
    public void UiAnimated(string? className, long at, int? animation) => Write(() => Line(
        $"{millisecondsSinceStart()} ms ui-anim class={className ?? "?"} at=0x{at:x} anim={animation?.ToString(CultureInfo.InvariantCulture) ?? "?"}"));

    /// <summary>An input a menu's cursor manager handled that changed something (#93, #94). Numbers only, no game
    /// text. A grid cursor's input (#563) adds a <c>grid</c> record of its fields, so a session pins its rows and
    /// columns. A Key Configuration cell adds a <c>key-cell</c> record with its raw binding code (#1538), so a session
    /// tells a binding's code from the name the mod says for it.</summary>
    public void Observe(CursorInput input)
    {
        Write(() => Line(
            $"{millisecondsSinceStart()} ms cursor mgr=0x{input.Manager:x} class={(input.ClassRva is { } rva ? $"0x{rva:x}" : "?")} cmd=0x{input.Command:x} result={input.Result} index={input.Index} top={input.Top} row={input.Row} flags=0x{input.Flags:x} screen={input.ScreenClass ?? "?"} count={input.Count?.ToString(CultureInfo.InvariantCulture) ?? "?"} mode={input.Mode?.ToString(CultureInfo.InvariantCulture) ?? "?"}"));
        if (input.Grid is { } grid)
        {
            Write(() => Line(
                $"{millisecondsSinceStart()} ms grid mgr=0x{input.Manager:x} index={grid.Index} columns={grid.Columns} column={grid.Column} line={grid.Line} scroll={grid.Scroll} page={grid.Page} stride={grid.PageStride}"));
        }
        if (input.KeyCell is { } cell)
        {
            Write(() => Line(
                $"{millisecondsSinceStart()} ms key-cell mgr=0x{input.Manager:x} device={cell.Device} subtab={cell.SubTab} action={cell.Action} binding=0x{cell.Binding:x}"));
        }
    }

    /// <summary>Key Configuration's choice fields from <paramref name="at"/> on, when they changed (#564): the bytes
    /// as hex, so a session shows which marks "waiting for a key". Numbers only, no game text.</summary>
    public void KeyConfigState(long choice, int at, string bytes) => Write(() => Line(
        $"{millisecondsSinceStart()} ms keyconfig-state choice=0x{choice:x} at=+0x{at:x} bytes={bytes}"));

    /// <summary>A choice's fields from <paramref name="at"/> on, when they changed (<see cref="Menus.OwnerStates"/>):
    /// its screen class and the bytes as hex. Numbers only, no game text.</summary>
    public void OwnerState(string screenClass, long choice, int at, string bytes) => Write(() => Line(
        $"{millisecondsSinceStart()} ms owner-state screen={screenClass} choice=0x{choice:x} at=+0x{at:x} bytes={bytes}"));

    /// <summary>A settings page's working copy of its values, when it changed (#560): the page's choice and the bytes
    /// from <see cref="Menus.SettingsPages.WorkingCopyOffset"/> on, as hex. Numbers only, no game text.</summary>
    public void SettingsCopy(long choice, string bytes) => Write(() => Line(
        $"{millisecondsSinceStart()} ms settings-copy choice=0x{choice:x} at=+0x{Menus.SettingsPages.WorkingCopyOffset:x} bytes={bytes}"));

    /// <summary>A line the game asked for by label, with its kind.</summary>
    public void Observe(LineRequested line) => Write(() =>
        Line($"{millisecondsSinceStart()} ms request via={LineRequestFunction} kind={line.Kind} text=\"{LogText.Escaped(line.Label)}\""));

    private static string Line(FormattableString text) =>
        text.ToString(CultureInfo.InvariantCulture) + Environment.NewLine;

    /// <summary>Builds and writes one record under the lock. Building it is inside the try too, so nothing a caller
    /// passes can make this throw.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A spike log must never reach the game.")]
    private void Write(Func<string> record)
    {
        lock (gate)
        {
            try
            {
                writer.Write(record());
                writer.Flush();
            }
            catch (Exception)
            {
                // A lost line in a spike log is better than a crashed game.
            }
        }
    }
}
