using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
#if DEBUG
using Metaphor.Core;
#endif
using Metaphor.Core.Input;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

/// <summary>The game window's procedure: <c>(HWND, 32-bit message, WPARAM, LPARAM) → LRESULT</c>, the Win32 window
/// procedure. Typed text reaches the game here, as the character messages <c>TranslateMessage</c> posts, not through
/// the keyboard read (#1086, docs/findings/window-proc-typed-text.md). While the settings menu keeps the keys, a
/// character message returns 0, the value a window that takes it returns, without reaching the original; every other
/// message, and every one while the menu is closed, goes on to it unchanged. Nothing is read or written. Once live it
/// posts the on-screen keyboard's characters (#870, ADR 0028's <c>WM_CHAR</c> row, <see cref="NameEntryCharacters"/>)
/// to the window it last ran for.</summary>
[GameHook(GameBuilds.Steam18330018)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class GameWindowProcHook : IGameHook, IChangesBehaviour
{
    // Every argument pointer-sized (rule 9): the message's upper half is undefined, so the frame reads its low 32 bits.
    private delegate nint Function(nint window, nint message, nint wParam, nint lParam);

    // WinUser.h, Windows SDK.
    private const uint CharacterMessage = 0x0102;

    private readonly InputFrame frame;
    private readonly Function callback;
    private readonly NameEntryCharacters? characters;
    private readonly IInputBlock? block;
    private IHook<Function>? hook;
    // Written by the window procedure's thread, read by the pad read's.
    private volatile nint gameWindow;

    public GameWindowProcHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        frame = GameInputReads.Frame(services);
        callback = OnCall;
        characters = services.NameEntryCharacters;
        block = services.InputBlock;
#if DEBUG
        log = services.Log;
        nameEntryUp = services.NameEntryUp;
#endif
    }

#if DEBUG
    // The capture build (#1106, #930): while name entry is up, Enter, Backspace, Tab and Esc as key or character
    // messages, and IME compositions without their text, so a session can line a real Enter up with the screen's state
    // line (NameEntryInputHook). The game's text input handler takes WM_CHAR 0x0D as the end of typing
    // (docs/findings/name-entry-enter-is-a-window-character.md). Logged only; the message goes on unchanged.
    private readonly MessageLog? log;
    private readonly Func<bool> nameEntryUp = () => false;

    private void Capture(nint message, nint wParam)
    {
        if (log is not null && nameEntryUp() &&
            CaptureLines.NameEntryWindowKey((uint)(message & 0xFFFF_FFFF), wParam) is { } line)
        {
            log.Capture(line);
        }
    }
#endif

    public string SignatureName => "GameWindowProc";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
        // ADR 0028's WM_CHAR row (#870): only now, with this build's hook live, can a character be posted.
        characters?.Attach(Post);
    }

    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-postmessagew
    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    // One character message, as a typed key becomes, to the window this procedure last ran for: the game's own, the
    // one the name entry's text handler listens on (docs/findings/name-entry-enter-is-a-window-character.md). lParam 1
    // is a repeat count of one; the handler reads only wParam. Never while the settings menu keeps the keys: the
    // message would be dropped above, and the game must get nothing then (#754).
    private bool Post(char character)
    {
        try
        {
            var window = gameWindow;
            return window != 0 && block?.BlocksKeys != true && PostMessageW(window, CharacterMessage, character, 1);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private nint OnCall(nint window, nint message, nint wParam, nint lParam)
    {
        gameWindow = window;
#if DEBUG
        try
        {
            Capture(message, wParam);
        }
        catch (Exception)
        {
            // A failed log line changes nothing the game gets.
        }
#endif
        bool passes;
        try
        {
            passes = frame.PassesWindowMessage(message);
        }
        catch (Exception)
        {
            passes = true;
        }
        return passes ? hook!.OriginalFunction(window, message, wParam, lParam) : 0;
    }
}
