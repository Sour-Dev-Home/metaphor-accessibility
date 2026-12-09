using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>The movie manager's pause, <c>0x148d2d0</c> in <c>.ecode</c> (a whole function, not a jump stub into
/// <c>.text1</c>, ADR 0010): <c>void (u32 id, u8 on)</c>, which calls the movie's slot 10 and so the player's pause
/// with the byte. The Skip? menu's open calls it with 1 and its close with 0, whatever opened the menu
/// (docs/findings/movie-hold-and-pause-static.md, game build 548ddc95, Steam 18330018). It hands each call to
/// <see cref="MoviePauseCalls"/>, so a Skip? menu opened by a mouse click is said too, in every build (#1540); dev
/// mode also logs it (#1356). Only reads two registers: the loader's adapter guards Observe and calls the original
/// unchanged (rule 14). With no feature hearing pauses it only logs, and without dev mode there is no log.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class MoviePauseListener : IGameHook, IObserves3
{
    private readonly MessageLog? log;
    private readonly IMoviePauseCalls pauses;

    public MoviePauseListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        pauses = services.MoviePauseCalls;
    }

    public string SignatureName => "MoviePause";

    /// <summary>Observed before the pause; the id is 32-bit and the byte 8-bit, so only their low bits are read, and
    /// the third register is not read.</summary>
    public void Observe(nint id, nint on, nint third)
    {
        var paused = (on & 0xFF) != 0;
        log?.MovieSeen("pause", (int)id, paused ? "on=1" : "on=0");
        if (pauses.Any)
        {
            pauses.Paused((int)id, paused);
        }
    }
}
