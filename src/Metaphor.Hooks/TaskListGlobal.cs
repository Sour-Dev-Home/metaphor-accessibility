using Metaphor.Core;

namespace Metaphor.Hooks;

/// <summary>Where the engine's list of updating tasks starts (#2058): the global <c>0x2f12db0</c>, loaded by
/// <c>mov rbx,[rip+disp32]</c> (7 bytes) at <c>+0xa</c> of the <c>.ecode</c> function <c>TaskFindByName</c>
/// (<c>0x1070220</c>), which is never hooked or called. Game build 548ddc95… (Steam build 18330018);
/// docs/findings/engine-task-list-static.md. Only the live inspector, which opens in dev mode only, reads from it, on its
/// own thread (<see cref="Core.Inspector.TaskList"/>). [NEEDS VERIFICATION] in memory.</summary>
internal sealed class TaskListGlobal : IReadsGlobal
{
    public GlobalSpec Global { get; } = new(
        "task list", [GameBuilds.Steam18330018], "TaskFindByName",
        LoadOffset: 0xa, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the inspector's task commands");

    /// <summary>The global's address, or null when the loader didn't locate it.</summary>
    public long? Address { get; private set; }

    public void Locate(nint address) => Address = address;
}
