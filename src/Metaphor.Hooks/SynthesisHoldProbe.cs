using System.Diagnostics.CodeAnalysis;
#if DEBUG
using Metaphor.Core;
using Metaphor.Core.Input;
#endif
using Metaphor.Core.Battle;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

// Issue #1547: can the mod hold a Synthesis's cut-in while its description is read? One development-only, opt-in hook on
// the [SyntheseSequence] Main Task's per-frame update, .ecode with a real prologue after CC padding and no jump stub
// (ADR 0010), read from game build 548ddc95… (Steam build 18330018) in docs/findings/battle-synthesis-hold-static.md.

/// <summary>The opt-in file for the Synthesis hold probe (#1547); its content is the longest hold in seconds.</summary>
internal static class SynthesisHoldOptIn
{
    public const string File = "opt-in-synthesis-hold.txt";

    /// <summary>What the load message calls it (#223).</summary>
    public const string Name = "synthesis hold";
}

#if DEBUG
/// <summary>Builds the probe's <see cref="SynthesisHold"/> in a Debug build with the opt-in file: last in the input
/// controls, so its release press is taken from what every other control hands on. A Release build doesn't compile it.
/// </summary>
internal static class SynthesisHoldProbe
{
    /// <summary><paramref name="controls"/>, plus the hold in <paramref name="devMode"/> when the opt-in file is there,
    /// and the hold or null.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A probe's opt-in file must never stop the mod.")]
    public static (IReadOnlyList<IInputControls> Controls, SynthesisHold? Hold) With(
        IReadOnlyList<IInputControls> controls, string modFolder, DevMode devMode, MessageLog? log)
    {
        var path = Path.Combine(modFolder, SynthesisHoldOptIn.File);
        if (HookOptIn.Decide(devOnly: true, SynthesisHoldOptIn.File, devMode, _ => File.Exists(path)) !=
            HookInclusion.Included)
        {
            return (controls, null);
        }
        string? text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception)
        {
            text = null;
        }
        var seconds = SynthesisHold.Seconds(text);
        var hold = new SynthesisHold(seconds * 1000L, () => Environment.TickCount64, line => log?.SynthesisHold(line));
        log?.SynthesisHold($"synthesis hold: on hold={seconds}s ({SynthesisHoldOptIn.File})");
        return ([.. controls, hold], hold);
    }
}
#endif

/// <summary>The <c>[SyntheseSequence] Main Task</c>'s per-frame update, <c>0x365ea0</c>: <c>s64 (task*)</c>, which reads
/// the sequence at the task's <c>+0x48</c>, runs its update <c>0x360a20</c> (a state machine on the sequence's
/// <c>+0x48</c> whose state 0 builds and starts the cut-in's first camera) and returns 0 while the sequence's running
/// byte <c>+0x50</c> is set, -1 once it's clear. With the opt-in file in a Debug build, <see cref="SynthesisHold"/>
/// picks a new run at state 0 in battle, and this answers 0, "still running", without calling the original until a
/// fresh A or Enter press or the timeout releases it. The argument is pointer-sized (rule 9); the state's width as a
/// 32-bit read is <c>[NEEDS VERIFICATION]</c>. Whether the Synthesis's sound waits too is what the by-ear check tells.
/// </summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true, OptInFile = SynthesisHoldOptIn.File,
    OptInName = SynthesisHoldOptIn.Name)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class SynthesisHoldHook : IGameHook, IChangesBehaviour
{
    private const int SequenceAt = 0x48;
    private const int StateAt = 0x48;

    private delegate nint Function(nint task);

    private readonly SynthesisHold? hold;
    private readonly BattleSceneRead battle;
    private readonly Function callback;
    private IHook<Function>? hook;

    public SynthesisHoldHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        // Built with the input controls (SynthesisHoldProbe); without it every call goes to the original.
        hold = services.SynthesisHold;
        battle = services.BattleScene;
        callback = OnCall;
    }

    public string SignatureName => "SyntheseTaskUpdate";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // Stored before it goes live (rule 11).
        hook = hooks.CreateHook(callback, address);
        hook.Activate();
    }

    private nint OnCall(nint task)
    {
        try
        {
            // An unreadable task, sequence or state goes to the original, which reads them as it always has.
            if (hold is not null && task != 0 &&
                ModuleMemoryReader.ReadPointer(task + SequenceAt) is { } sequence && sequence != 0 &&
                ModuleMemoryReader.ReadInt32(sequence + StateAt) is { } state &&
                hold.Update(task, sequence, state, battle.InBattle()))
            {
                return 0;
            }
        }
        catch (Exception)
        {
        }
        return hook!.OriginalFunction(task);
    }
}
