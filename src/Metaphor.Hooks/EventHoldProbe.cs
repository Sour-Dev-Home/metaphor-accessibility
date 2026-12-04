using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

// Issue #1424: can the mod hold an in-engine scene's first line and its voice? One development-only, opt-in hook on the
// event timeline's per-frame step, .ecode with a real prologue and no jump stub (ADR 0010), read from game build
// 548ddc95… (Steam build 18330018) in docs/findings/event-first-box-hold-static.md.

/// <summary>The opt-in file for the event-hold probe (#1424); its content is the hold in seconds.</summary>
internal static class EventHoldOptIn
{
    public const string File = "opt-in-event-hold.txt";

    /// <summary>What the load message calls it (#223).</summary>
    public const string Name = "event hold";
}

/// <summary>An event timeline's per-frame step, <c>0x43b6d0</c>: <c>u32 (u32* frameOut, timeline*, object*)</c>,
/// which ticks the timeline's clock, runs its commands (each <c>Msg_</c> requests its line) and updates its animation
/// object, writes the timeline's frame (<c>+0x20</c>) to its first argument and returns 1 when the timeline has ended
/// (2 for no timeline; the bytes are in the finding's probe section). With the opt-in file in a Debug build, <see cref="EventStartHold"/> picks the first step after
/// an event scene's <c>.msg</c> compiles, and this skips that timeline's steps for the file's seconds: it writes the
/// frame as the step's own seek path does and answers 0, "not ended", without calling the original, so nothing in the
/// scene runs. Every argument is pointer-sized (rule 9). Whether the scene's first line waits, and what the Skip? menu
/// does meanwhile, is what the by-ear check tells (<c>[NEEDS VERIFICATION]</c>).</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true, OptInFile = EventHoldOptIn.File, OptInName = EventHoldOptIn.Name)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class EventStartHoldHook : IGameHook, IChangesBehaviour, IMessageFileObserver, IMoviePauseObserver
{
    private const int FrameOffset = 0x20;

    private delegate nint Function(nint frameOut, nint timeline, nint animation);

    private static readonly nint CurrentProcess = -1;

    private readonly EventStartHold hold;
    private readonly Function callback;
    private IHook<Function>? hook;

    public EventStartHoldHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var log = services.Log;
        var seconds = EventStartHold.Seconds(ReadOptIn(services.ModFolder));
        hold = new EventStartHold(seconds * 1000L, () => Environment.TickCount64, line => log?.EventHold(line));
        // Observers join before any hook goes in (MoviePauseRequests); the constructor runs only when the loader
        // includes this hook.
        services.Messages.ObserveFiles(this);
        services.MoviePause.Observe(this);
        callback = OnCall;
        log?.EventHold($"event hold: on hold={seconds}s ({EventHoldOptIn.File})");
    }

    public string SignatureName => "EvtTimelineStep";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        hold.Compiled(file.Path);
    }

    /// <summary>The movie Skip? component's request: whether an in-engine scene's Skip? sends it, and in time, is
    /// <c>[NEEDS VERIFICATION]</c> (by ear it landed after the menu's close, <see cref="MoviePauseRequests"/>).</summary>
    public void Opened() => hold.SkipMenu();

    // https://learn.microsoft.com/windows/win32/api/memoryapi/nf-memoryapi-writeprocessmemory
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteProcessMemory(nint process, nint address, byte[] buffer, nuint size, out nuint written);

    private static string? ReadOptIn(string modFolder)
    {
        try
        {
            return File.ReadAllText(Path.Combine(modFolder, EventHoldOptIn.File));
        }
        catch (Exception)
        {
            return null;
        }
    }

    private nint OnCall(nint frameOut, nint timeline, nint animation)
    {
        try
        {
            // A null timeline is the step's own "no timeline" case, and an unreadable frame can't be written back:
            // both go to the original.
            if (timeline != 0 && frameOut != 0 &&
                ModuleMemoryReader.ReadInt32(timeline + FrameOffset) is { } frame &&
                hold.Step(timeline, frame))
            {
                // As the step's seek path ends (0x43b795): the timeline's frame to the first argument, then 0.
                var bytes = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(bytes, frame);
                if (WriteProcessMemory(CurrentProcess, frameOut, bytes, 4, out _))
                {
                    return 0;
                }
                hold.Failed();
            }
        }
        catch (Exception)
        {
        }
        return hook!.OriginalFunction(frameOut, timeline, animation);
    }
}
