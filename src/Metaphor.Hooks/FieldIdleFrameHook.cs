using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>The field's free-roam frame (#955): <c>fldScene_Idle::vf3</c>, <c>(scene* this, float seconds)</c> at
/// <c>0x5f0310</c> in <c>.ecode</c>, a whole function body that scales the frame's time by the scene-speed slots before
/// it updates the field's units (docs/findings/field-pause-byte-setter-and-free-slot-static.md, game build 548ddc95…,
/// Steam 18330018). Observed before the original runs, on the game's own thread, each frame hands
/// <see cref="SettingsFieldPause"/> the field's scene-speed setter, <c>0x5e6a50(slot, float rate, byte force)</c>, also a
/// whole <c>.ecode</c> body and not a jump stub into <c>.text1</c> (ADR 0010), which it calls as
/// <c>(4, rate, force)</c>. The frame's own float travels in <c>xmm1</c>, which the shape passes on untouched.
/// <para>The setter comes through <see cref="Calls"/>, so the loader hands it over only on a game build this hook's
/// <c>[GameHook]</c> names and only where both signatures matched exactly once (ground rule 2, <c>HookPlanner</c>); on
/// any other build the hook isn't installed and nothing is ever called. The frame itself passes through unchanged: the
/// call is the only effect, made through the game's own setter rather than a write, so it keeps the shape's
/// guarded pass-through (rule 14) instead of hooking the frame itself.</para>
/// <para>The idea is Arcana's (<c>ChipsAhoiMcCoy/arcana</c>, Zlib licence, no commit pinned; CREDITS.md): its settings
/// menu pauses the game while exploring. Idea only, no code seen or taken.</para></summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed unsafe class FieldIdleFrameHook : IGameHook, IObserves2WithDouble
{
    private const string Setter = "FldSceneSpeedRateSet";

    private readonly ISettingsFieldPause? pause;
    private readonly Action<double, bool> setRate;

    // (slot in ecx, rate in xmm1's low half, force in r8b): pointer-sized and double values, as rule 9 asks; the setter
    // reads only ecx, r8b and xmm1's low 32 bits (SettingsFieldPause.InLowHalf). It returns nothing.
    private delegate* unmanaged<nint, double, nint, void> setSpeedRate;

    public FieldIdleFrameHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        pause = services.FieldPause;
        setRate = SetRate;
    }

    public string SignatureName => "FldSceneIdleFrame";

    public IReadOnlyList<string> Calls => [Setter];

    public void UseCalls(IReadOnlyDictionary<string, nint> calls)
    {
        ArgumentNullException.ThrowIfNull(calls);
        setSpeedRate = (delegate* unmanaged<nint, double, nint, void>)calls[Setter];
    }

    public void Observe(nint first, double second) => pause?.FieldFrame(setRate);

    // The rate comes already encoded for xmm1 (SettingsFieldPause.InLowHalf), so it is passed on as it is.
    private void SetRate(double rateInXmm1, bool force)
    {
        if (setSpeedRate != null)
        {
            setSpeedRate(SettingsFieldPause.Slot, rateInXmm1, force ? 1 : 0);
        }
    }
}
