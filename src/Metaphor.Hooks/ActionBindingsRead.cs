using Metaphor.Core;
using Metaphor.Core.Input;

namespace Metaphor.Hooks;

/// <summary>Reads the game's live action-binding map (#1229), <c>base+0x2ee85d0</c>, through <c>GetActionBinding</c>
/// (<c>0x7ade80</c>), whose <c>lea rcx,[rip+disp32]</c> (7 bytes) at <c>+0x11</c> of its signature names it. Game build
/// 548ddc95… (Steam build 18330018): docs/findings/live-action-bindings-static.md. Only read, through
/// <see cref="ModuleMemoryReader"/>; nothing is hooked, called or written.</summary>
internal sealed class ActionBindingsRead : IReadsGlobal
{
    private static readonly GlobalSpec Spec = new(
        "action bindings", [GameBuilds.Steam18330018], "GetActionBinding",
        LoadOffset: 0x11, DisplacementOffset: 3, InstructionLength: 7,
        TurnsOff: "the Debug log of the game's button bindings");

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint map;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => map = address;

    /// <summary>Each action's binding, or null when the map wasn't located or a read failed.</summary>
    public IReadOnlyDictionary<int, ActionBinding>? Read() => map == 0
        ? null
        : ActionBindings.Walk(
            map,
            at => ModuleMemoryReader.ReadPointer((nint)at) is { } pointer ? (long)pointer : null,
            at => ModuleMemoryReader.ReadInt32((nint)at));
}
