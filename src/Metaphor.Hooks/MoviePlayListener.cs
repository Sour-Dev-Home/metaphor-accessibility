using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>The movie manager's play, <c>0x148c520</c> in <c>.ecode</c> (a whole function, not a jump stub into
/// <c>.text1</c>, ADR 0010): <c>void (u32 id, params*)</c>, which calls the movie's slot 1
/// (docs/findings/movie-hold-and-pause-static.md, game build 548ddc95, Steam 18330018). It tells the movie cue pause
/// which movie started (#2160), so a described movie's cues and start hold land on it and not on another movie
/// stepping beside it (docs/findings/movie-start-order-and-focus-pause-session.md), in every build; dev mode also logs
/// it and tells the start hold probe (#1356). Only reads the id's low 32 bits (rule 9): the loader's adapter guards
/// Observe and calls the original unchanged (rule 14).</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class MoviePlayListener : IGameHook, IObserves3
{
    private readonly MessageLog? log;
    private readonly MovieStartHold hold;
    private readonly IMovieCuePause? cues;

    public MoviePlayListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        hold = services.MovieHold;
        cues = services.MovieCuePause;
    }

    public string SignatureName => "MoviePlay";

    /// <summary>Observed before the play; the parameters and the third register are not read.</summary>
    public void Observe(nint id, nint parameters, nint third)
    {
        var movie = (int)id;
        log?.MovieSeen("play", movie, "");
        hold.Played(movie);
        cues?.Played(movie);
    }
}
