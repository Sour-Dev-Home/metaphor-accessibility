using Metaphor.Core;
using static System.FormattableString;

namespace Metaphor.Hooks;

/// <summary>Reads which kind of mission the game shows now (#2024): the <c>int</c> at <c>[[global]+0x48]</c>, 1 the
/// field's, 2 the dungeon's, 3 the battle's and 5 none, as the <c>.ecode</c> picker <c>CurrentMissionRow</c>
/// (<c>0x7241e0</c>) reads it. The global (<c>0x2ee79e8</c>) is the one it loads with <c>mov rax,[rip+disp32]</c>
/// (7 bytes) at <c>+0x14</c> (docs/findings/battle-objective-from-the-battle-flags.md). Game build 548ddc95… (Steam build
/// 18330018). Only read, through <see cref="ModuleMemoryReader"/>; nothing is hooked, called or written.
/// [NEEDS VERIFICATION] in memory.</summary>
internal sealed class MissionKindRead : IReadsGlobal
{
    private const int KindPointer = 0x48;
    private const int HighestKind = 5;

    private static readonly GlobalSpec Spec = new(
        "mission kind", [GameBuilds.Steam18330018], "CurrentMissionRow",
        LoadOffset: 0x14, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the battle objective");

    private readonly Action<string>? log;
    private readonly Lock gate = new();
    private string? lastState;

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    /// <summary>A reader that writes each change in what a read found to <paramref name="log"/> when there is one (dev
    /// mode), for the next session to check it in memory.</summary>
    public MissionKindRead(Action<string>? log = null) => this.log = log;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => global = address;

    /// <summary>The mission kind, or null when it is unknown, not loaded or out of range.</summary>
    public int? Kind()
    {
        var read = global != 0 && ModuleMemoryReader.ReadPointer(global) is { } owner && owner != 0 &&
            ModuleMemoryReader.ReadPointer(owner + KindPointer) is { } kind && kind != 0
                ? ModuleMemoryReader.ReadInt32(kind)
                : null;
        Note(read is { } value ? Invariant($"{value}") : "unread");
        return read is >= 0 and <= HighestKind ? read : null;
    }

    private void Note(string state)
    {
        if (log is null)
        {
            return;
        }
        lock (gate)
        {
            if (state == lastState)
            {
                return;
            }
            lastState = state;
        }
        log("mission kind " + state);
    }
}
