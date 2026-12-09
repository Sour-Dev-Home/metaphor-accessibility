using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>The app movie manager's playing step (#1018), <c>0xa5ec90</c> in <c>.ecode</c>, a whole function body and
/// not a jump stub into <c>.text1</c> (ADR 0010): <c>void (movie entry*)</c>, which the per-movie step calls each frame
/// while the movie plays, paused or not (inferred from the Skip? menu's resume being made inside it,
/// [NEEDS VERIFICATION]), and which holds the movie's 32-bit id at <c>+4</c>. Observed before the original
/// runs, on the game's own thread, it hands <see cref="MovieCuePause"/> the movie's id and its time, from the movie
/// manager's time by id (<c>0x148c630</c>, <c>float (u32 id)</c>, slot 21 of the movie; seconds by our reading,
/// [NEEDS VERIFICATION]), and makes the pause call that
/// asks for through the movie manager's own pause by id (<c>0x148d2d0</c>, <c>void (u32 id, u8 on)</c>, the call the
/// Skip? menu makes), docs/findings/movie-cue-pause-static.md, game build 548ddc95…, Steam 18330018.
/// <para>Both calls come through <see cref="Calls"/>, so the loader hands them over only on a game build this hook's
/// <c>[GameHook]</c> names and only where all three signatures matched exactly once (ground rule 2,
/// <c>HookPlanner</c>); on any other build the hook isn't installed and nothing is ever called. The step itself passes
/// through unchanged (rule 14). With the setting off or no movie cues armed it reads nothing and calls nothing.</para>
/// <para>The idea of holding what plays while a description is read, then going on on a key, is Arcana's
/// (<c>ChipsAhoiMcCoy/arcana</c>, Zlib licence, tag <c>v0.10.0</c> at <c>6822b93c</c>, its release notes; CREDITS.md),
/// here as WCAG 1.2.7's extended description. Idea only, no code read or taken.</para></summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed unsafe class MoviePlayingStepHook : IGameHook, IObserves3
{
    /// <summary>Where the movie entry the step is handed holds the movie's id (<c>*(u32*)(entry + 4)</c>).</summary>
    public const int MovieId = 0x4;

    private const string Pause = "MoviePause";
    private const string Time = "MovieTime";

    private readonly IMovieCuePause? cues;

    // (id in ecx, on in dl): pointer-sized, as rule 9 asks; the callee reads only ecx and dl. It returns nothing.
    private delegate* unmanaged<nint, nint, void> pause;

    // (id in ecx) -> the time as a float in xmm0's low 32 bits, 0 when no movie has the id; declared double, as rule 9
    // asks, and read back from its low half (MovieCuePause.FloatInLowHalf).
    private delegate* unmanaged<nint, double> time;

    public MoviePlayingStepHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        cues = services.MovieCuePause;
    }

    public string SignatureName => "MoviePlayingStep";

    public IReadOnlyList<string> Calls => [Pause, Time];

    public void UseCalls(IReadOnlyDictionary<string, nint> calls)
    {
        ArgumentNullException.ThrowIfNull(calls);
        pause = (delegate* unmanaged<nint, nint, void>)calls[Pause];
        time = (delegate* unmanaged<nint, double>)calls[Time];
    }

    /// <summary>Observed before the step; only the entry in <c>rcx</c> is read, the other registers pass on untouched.
    /// </summary>
    public void Observe(nint first, nint second, nint third)
    {
        if (cues is null || first == 0 || pause == null || time == null || !cues.Wanted ||
            ModuleMemoryReader.ReadInt32(first + MovieId) is not { } id)
        {
            return;
        }
        var seconds = MovieCuePause.FloatInLowHalf(time((nint)(uint)id));
        switch (cues.Frame(id, seconds))
        {
            case MovieCueAction.Pause:
                pause((nint)(uint)id, 1);
                break;
            case MovieCueAction.Resume:
                pause((nint)(uint)id, 0);
                break;
            case MovieCueAction.None:
            default:
                break;
        }
    }
}
