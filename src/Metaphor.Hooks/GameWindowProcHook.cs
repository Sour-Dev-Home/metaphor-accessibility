using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Input;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

/// <summary>The game window's procedure: <c>(HWND, 32-bit message, WPARAM, LPARAM) → LRESULT</c>, the Win32 window
/// procedure. Typed text reaches the game here, as the character messages <c>TranslateMessage</c> posts, not through
/// the keyboard read (#1086, docs/findings/window-proc-typed-text.md). While the settings menu keeps the keys, a
/// character message returns 0, the value a window that takes it returns, without reaching the original; every other
/// message, and every one while the menu is closed, goes on to it unchanged. Nothing is read or written.</summary>
[GameHook(GameBuilds.Steam18330018)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class GameWindowProcHook : IGameHook, IChangesBehaviour
{
    // Every argument pointer-sized (rule 9): the message's upper half is undefined, so the frame reads its low 32 bits.
    private delegate nint Function(nint window, nint message, nint wParam, nint lParam);

    private readonly InputFrame frame;
    private readonly Function callback;
    private IHook<Function>? hook;

    public GameWindowProcHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        frame = GameInputReads.Frame(services);
        callback = OnCall;
    }

    public string SignatureName => "GameWindowProc";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    private nint OnCall(nint window, nint message, nint wParam, nint lParam)
    {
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
