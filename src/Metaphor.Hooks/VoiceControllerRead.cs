using Metaphor.Core;
using Metaphor.Core.Input;

namespace Metaphor.Hooks;

/// <summary>Reads the lip-sync controller for the voice hold (#1091) and a scene's silent opening (#2495): its playing byte at <c>+0x50</c> and the length
/// word at <c>+0x54</c> (<see cref="VoiceSample"/>). The controller (<c>0x2ee89b0</c>) is a static object the loader
/// locates by the <c>lea rcx,[rip+disp32]</c> (7 bytes) that hands it to <c>LipSyncIsActive</c> inside
/// <c>VoicePlayByName</c> (<c>.ecode</c>; docs/findings/message-voice-play-path-static.md), so only a known build reads
/// it; the loader never hooks or calls that code. Game build 548ddc95… (Steam build 18330018). Every read goes through
/// <see cref="ModuleMemoryReader"/>, which fails instead of faulting; nothing is written. The capture build's own read
/// (<see cref="CaptureLines.Voice"/>) logged these bytes in sessions 2026-12-01b to 12-04c
/// (docs/findings/event-start-and-voice-end-signals.md, section B).</summary>
internal sealed class VoiceControllerRead : IReadsGlobal
{
    private const int Playing = 0x50;

    private static readonly GlobalSpec Spec = new(
        "voice controller", [GameBuilds.Steam18330018], "VoicePlayLipSyncCheck",
        LoadOffset: 0, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the voice hold and a scene's opening summary");

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint controller;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => controller = address;

    /// <summary>The controller's sample, or null when it wasn't located or the read failed.</summary>
    public VoiceSample? Read()
    {
        if (controller == 0)
        {
            return null;
        }
        var bytes = new byte[CaptureLines.VoiceControllerLength];
        return ModuleMemoryReader.ReadAt(controller, Playing, bytes) ? VoiceSample.From(bytes) : null;
    }
}
