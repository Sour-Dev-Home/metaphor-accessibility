using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Menus;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

/// <summary>The step of the game's navigation crowd (#1483): <c>void (crowd wrapper*, float seconds)</c> at
/// <c>0x13f6990</c> in <c>.ecode</c>, a whole function body and not a jump stub into <c>.text1</c> (ADR 0010). It moves
/// every walker in the crowd by the seconds it is given, and the walking functions the town's passers-by name in their
/// scripts copy their place from it; that they call them each frame is [NEEDS VERIFICATION]
/// (docs/findings/field-crowd-step-moves-passers-by-static.md, game build 548ddc95…, Steam 18330018). The field's
/// scene-speed slots don't reach that time, so while <see cref="SettingsFieldPause"/> pauses the field this hands the
/// step 0 seconds instead.
/// <para>The original always runs. 0 is a time the game gives it too, whenever its clock scale is 0 (the same finding).
/// Nothing is written and nothing is kept here, so there is nothing to put back: the first step the pause doesn't hold
/// gets the game's own time, and so does every step if asking fails.</para></summary>
[GameHook(GameBuilds.Steam18330018)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class FieldCrowdStepHook : IGameHook, IChangesBehaviour
{
    // The seconds travel as a float in xmm1's low half, declared a double (rule 9): passed on untouched, or
    // replaced by 0.0, whose low half is 0.0f.
    private delegate nint Function(nint crowd, double seconds);

    private readonly ISettingsFieldPause? pause;
    private readonly Function callback;
    private IHook<Function>? hook;

    public FieldCrowdStepHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        pause = services.FieldPause;
        callback = OnCall;
    }

    public string SignatureName => "FieldCrowdStep";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    private nint OnCall(nint crowd, double seconds)
    {
        var given = seconds;
        try
        {
            given = pause?.CrowdStepSeconds(seconds) ?? seconds;
        }
        catch (Exception)
        {
        }
        return hook!.OriginalFunction(crowd, given);
    }
}
