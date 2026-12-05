using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Battle;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

// Issue #1547: the Synthesis hold's second hook. Held at its task alone, the units stood still but the battle cutscene
// and its camera ran on, on battle time; this holds that time too. .ecode with a real prologue after CC padding and no
// jump stub (ADR 0010), read from game build 548ddc95… (Steam build 18330018) in
// docs/findings/battle-synthesis-hold-static.md.

/// <summary>The battle's frame-time scale, <c>0x2023f0</c>: <c>float (scaler*)</c>, which steps a scale tween and
/// returns it, or 0 while the Camp status is open; its one caller, the battle frame <c>0x21e1c0</c>, multiplies the
/// frame time for the cutscene player, the actions and the scene speed by it. Under the same opt-in file as
/// <see cref="SynthesisHoldHook"/>, it answers 0 without calling the original while <see cref="SynthesisHold"/> holds a
/// sequence, and passes straight through otherwise. The argument is pointer-sized and the float return, in
/// <c>xmm0</c>, is declared a double (architecture rule 9): the original's register goes back untouched, and 0.0
/// clears it, which the caller reads as 0.0f.</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true, OptInFile = SynthesisHoldOptIn.File,
    OptInName = SynthesisHoldOptIn.Name)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class SynthesisScaleHoldHook : IGameHook, IChangesBehaviour
{
    private delegate double Function(nint self);

    private readonly SynthesisHold? hold;
    private readonly Function callback;
    private readonly Func<nint, double> original;
    private IHook<Function>? hook;

    public SynthesisScaleHoldHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        // Built with the input controls (SynthesisHoldProbe); without it every call goes to the original.
        hold = services.SynthesisHold;
        callback = OnCall;
        original = self => hook!.OriginalFunction(self);
    }

    public string SignatureName => "BattleTimeScale";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    private double OnCall(nint self)
    {
        if (hold is not null)
        {
            try
            {
                return hold.Scale(self, original);
            }
            catch (Exception)
            {
            }
        }
        return hook!.OriginalFunction(self);
    }
}
