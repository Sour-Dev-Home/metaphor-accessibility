using System.Diagnostics.CodeAnalysis;
using Metaphor.Core;
using Metaphor.Core.Menus;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

// Issue #1356: can the mod hold a 2D movie before it plays, or pause it? Three development-only hooks on the movie
// manager's by-id wrappers, all in .ecode and none a jump stub (ADR 0010), read from game build 548ddc95… (Steam build
// 18330018) in docs/findings/movie-hold-and-pause-static.md. Each wrapper takes the movie's 32-bit id first; every
// argument is declared pointer-sized (rule 9) and only its low 32 bits read.

/// <summary>The opt-in file for the movie start hold probe (#1356).</summary>
internal static class MovieHoldOptIn
{
    public const string File = "opt-in-movie-hold.txt";

    /// <summary>What the load message calls it (#223).</summary>
    public const string Name = "movie hold";
}

/// <summary>The movie manager's ready check, <c>0x148cba0</c>: <c>bool (u32 id)</c>, which looks the movie up and
/// returns its slot 4 (<c>MovieSofdecWIN64::vf4</c>: a flag bit set and the movie's state not 2; that this means
/// "prepared" is <c>[NEEDS VERIFICATION]</c>), or 0 when no movie has the id. The app movie manager polls it each frame
/// before it plays a movie, testing the low byte, and on no it retries the next frame (<c>0xa61750</c>,
/// <c>0xa60b40</c>). With the opt-in file in a Debug build this probe answers 0 for a ready movie for
/// <see cref="HoldMilliseconds"/> from its first ready answer, so the movie should start that much later, and logs the
/// hold's start and release. It always calls the original first (rules 8–11).</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true, OptInFile = MovieHoldOptIn.File, OptInName = MovieHoldOptIn.Name)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class MovieIsReadyHold : IGameHook, IChangesBehaviour
{
    /// <summary>How long a ready movie is held: long enough to hear by ear, short enough not to look hung.</summary>
    public const long HoldMilliseconds = 5000;

    private delegate nint Function(nint id);

    private readonly MessageLog? log;
    private readonly MovieStartHold hold;
    private readonly Function callback;
    private IHook<Function>? hook;

    public MovieIsReadyHold(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        hold = services.MovieHold;
        callback = OnCall;
    }

    public string SignatureName => "MovieIsReady";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    private nint OnCall(nint id)
    {
        var result = hook!.OriginalFunction(id);
        try
        {
            var movie = (int)id;
            var step = hold.Step(movie, ready: (result & 0xFF) != 0);
            if (step is MovieHoldStep.Started or MovieHoldStep.Released)
            {
                log?.MovieSeen(step == MovieHoldStep.Started ? "hold-start" : "hold-release", movie, "");
            }
            if (step.Hides())
            {
                // Zero, as the wrapper itself returns when no movie has the id, so every caller already handles it.
                return 0;
            }
        }
        catch (Exception)
        {
        }
        return result;
    }
}

/// <summary>The movie manager's play, <c>0x148c520</c>: <c>void (u32 id, params*)</c>, which calls the movie's slot 1.
/// Logs each call's id, and tells the start hold the id played. Only reads: the loader's adapter calls the original
/// unchanged (rule 14).</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true)]
internal sealed class MoviePlayListener : IGameHook, IObserves3
{
    private readonly MessageLog? log;
    private readonly MovieStartHold hold;

    public MoviePlayListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        hold = services.MovieHold;
    }

    public string SignatureName => "MoviePlay";

    /// <summary>Observed before the play; the parameters and the third register are not read.</summary>
    public void Observe(nint id, nint parameters, nint third)
    {
        log?.MovieSeen("play", (int)id, "");
        hold.Played((int)id);
    }
}

/// <summary>The movie manager's pause, <c>0x148d2d0</c>: <c>void (u32 id, u8 on)</c>, which calls the movie's slot 10
/// and so the player's pause with the byte. The Skip? menu's open calls it with 1 and its close with 0. Logs each call;
/// only reads (rule 14).</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true)]
internal sealed class MoviePauseListener : IGameHook, IObserves3
{
    private readonly MessageLog? log;

    public MoviePauseListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
    }

    public string SignatureName => "MoviePause";

    /// <summary>Observed before the pause; the third register is not read.</summary>
    public void Observe(nint id, nint on, nint third) =>
        log?.MovieSeen("pause", (int)id, (on & 0xFF) != 0 ? "on=1" : "on=0");
}
