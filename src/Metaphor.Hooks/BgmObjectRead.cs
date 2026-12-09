using Metaphor.Core;
using Metaphor.Core.Logging;

namespace Metaphor.Hooks;

/// <summary>Reads the BGM object for the playthrough probes and the music-synced cues (#1615), never hooking or calling
/// the game: the sound
/// objects' list at the global <c>SoundObjectList</c> (<c>0x2ca61b8</c>), loaded by <c>mov rax,[rip+disp32]</c>
/// (7 bytes) at <c>+0xa</c> of <c>BgmPlay</c> (<c>0x92ddf0</c>, <c>.ecode</c>), and in it, as <c>BgmPlay</c> walks
/// it, the first object whose <c>+0x74</c> and <c>+0x78</c> are both 0. Game build 548ddc95… (Steam build 18330018);
/// docs/findings/bgm-cue-and-start-static.md. Every read goes through <see cref="ModuleMemoryReader"/>; nothing is
/// written.</summary>
internal sealed class BgmObjectRead : IReadsGlobal
{
    private const int ListBegin = 0x08;
    private const int ListEnd = 0x10;
    private const int MarkA = 0x74;
    private const int MarkB = 0x78;
    private const int Cue = 0x84;
    private const int Player = 0x10;
    private const int PlayerPlayback = 0x10;
    private const int PlayerCue = 0x28;

    // More sound objects than this is a list read wrong, not a list to walk.
    private const int MostObjects = 256;

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    public GlobalSpec Global { get; } = new(
        "sound object list", [GameBuilds.Steam18330018], "BgmPlay",
        LoadOffset: 0xa, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the BGM probe and the music-synced cues");

    public void Locate(nint address) => global = address;

    /// <summary>The BGM object's cue, its player's playback id and cue, or null when any read fails.</summary>
    public BgmState? State()
    {
        if (global == 0 || ModuleMemoryReader.ReadPointer(global) is not { } list || list == 0 ||
            ModuleMemoryReader.ReadPointer(list + ListBegin) is not { } begin ||
            ModuleMemoryReader.ReadPointer(list + ListEnd) is not { } end ||
            end < begin || (end - begin) / nint.Size > MostObjects)
        {
            return null;
        }
        for (var at = begin; at < end; at += nint.Size)
        {
            if (ModuleMemoryReader.ReadPointer(at) is not { } item || item == 0)
            {
                return null;
            }
            // An unreadable mark fails the read rather than passing over to a later, wrong object.
            if (ModuleMemoryReader.ReadInt32(item + MarkA) is not { } markA ||
                ModuleMemoryReader.ReadInt32(item + MarkB) is not { } markB)
            {
                return null;
            }
            if (markA != 0 || markB != 0)
            {
                continue;
            }
            return ModuleMemoryReader.ReadInt32(item + Cue) is { } cue &&
                ModuleMemoryReader.ReadPointer(item + Player) is { } player && player != 0 &&
                ModuleMemoryReader.ReadInt32(player + PlayerPlayback) is { } playback &&
                ModuleMemoryReader.ReadInt32(player + PlayerCue) is { } playerCue
                    ? new BgmState(cue, unchecked((uint)playback), playerCue)
                    : null;
        }
        return null;
    }
}
