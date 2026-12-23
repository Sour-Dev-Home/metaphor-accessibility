using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>Reads the game's display-mode list for the Display page's Resolution row (#2464), never hooking or calling
/// the game: the buffer the list builder (<c>0x7eea20</c>, <c>.ecode</c>) formats each mode into as <c>"%dx%d"</c>,
/// <see cref="DisplayMode.EntryLength"/> bytes an entry, up to <see cref="DisplayMode.MostEntries"/>, at the global
/// <c>0x2ee8f50</c>, which it loads with <c>lea r15,[rip+disp32]</c> (7 bytes) at <c>+0x64</c>. Game build 548ddc95…
/// (Steam build 18330018); docs/findings/display-mode-list-static.md. One bounded read through
/// <see cref="ModuleMemoryReader"/> per call, of one entry inside the buffer; nothing is written.</summary>
internal sealed class DisplayModeRead : IReadsGlobal
{
    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    public GlobalSpec Global { get; } = new(
        "display mode list", [GameBuilds.Steam18330018], "DisplayModeListBuild",
        LoadOffset: 0x64, DisplacementOffset: 3, InstructionLength: 7,
        TurnsOff: "saying the Display page's resolution; its number is said instead");

    public void Locate(nint address) => global = address;

    /// <summary>The mode at <paramref name="index"/> of the list, or null when the global wasn't located, the index is
    /// outside the buffer, the read fails or the entry isn't a mode (<see cref="DisplayMode.Of"/>).</summary>
    public DisplayMode? Read(int index)
    {
        if (global == 0 || index is < 0 or >= DisplayMode.MostEntries)
        {
            return null;
        }
        // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (rule 10).
        var entry = new byte[DisplayMode.EntryLength];
        return ModuleMemoryReader.ReadBytes(global + (index * DisplayMode.EntryLength), entry)
            ? DisplayMode.Of(entry)
            : null;
    }
}
