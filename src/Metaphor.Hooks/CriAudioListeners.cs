using Metaphor.Core;
using Metaphor.Core.Cues;

namespace Metaphor.Hooks;

/// <summary>Issues #93 (lead 1: the cursor-move sound) and #103 (voice cues): a development-only hook on CRI ADX2's
/// <c>criAtomExPlayer_SetCueId</c>, which names the cue a player will play next. Each call is logged with the cue's
/// number and the calling code (<see cref="CallerAddress"/>), so the callers that repeat with each menu move lead to the
/// focus code. The function, its pattern and its arguments come from Ryo Framework
/// (docs/raw-sources/ryo-cri-atom-patterns-2026-11-16.md): <c>void (nint playerHn, nint acbHn, int cueId)</c>. The cue
/// number is a 32-bit integer there, so only the low half of the third register is read (rule 9: the hook still passes
/// all 64 bits through). That this is the function CRI names <c>criAtomExPlayer_SetCueId</c> in Metaphor's build rests
/// on Ryo's pattern alone, and is unverified until a run logs cues as menus play sounds. It is in <c>.text1</c>, so it
/// feeds no feature (ADR 0010); the features hear UI sounds through <see cref="UiSoundPlayListener"/>.</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true)]
internal sealed class CriCueSetListener : IGameHook, IObserves3
{
    private readonly MessageLog? log;
    private readonly TargetMoveProbe? targetMove;
    private readonly CallerAddress caller = new();

    public CriCueSetListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        targetMove = services.TargetMoveProbe;
    }

    public string SignatureName => "criAtomExPlayer_SetCueId";

    /// <summary>Logs the cue and hands it to the target-move probe (#253).</summary>
    public void Observe(nint player, nint acb, nint cueId)
    {
        if (log is null)
        {
            return;
        }
        log.CueSet((int)cueId, acb, player, caller.Find());
        targetMove?.CueSet((int)cueId);
    }
}

/// <summary>The UI-sound play, <c>0x92e3e0</c> in <c>.ecode</c> (a whole function, not a jump stub into
/// <c>.text1</c>): <c>sound* (int id)</c>, which hands its id to the cue play <c>0x1493f30</c> and so to
/// <c>criAtomExPlayer_SetCueId</c> as the cue (docs/findings/skip-menu-open-ui-sound.md). It hands the id to
/// <see cref="GameCues"/>, so the cutscene's Skip? menu is said as it opens, in Release too (#809, the maintainer's
/// decision of 2026-12-01: a signal outside <c>.text1</c>). Only reads a register: the loader's adapter guards Observe
/// and calls the original unchanged (rule 14). With no feature hearing cues it does nothing.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class UiSoundPlayListener : IGameHook, IObserves3
{
    private readonly GameCues gameCues;

    public UiSoundPlayListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        gameCues = services.GameCues;
    }

    public string SignatureName => "UiSoundPlay";

    /// <summary>Observed before the play runs; only <paramref name="id"/> is an argument, the other two are whatever the
    /// registers held. The id is a 32-bit integer, so only the low half of its register is read.</summary>
    public void Observe(nint id, nint second, nint third)
    {
        if (gameCues.Any)
        {
            gameCues.Played((int)id);
        }
    }
}
