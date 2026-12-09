using Metaphor.Core;
using Metaphor.Core.Settings;

namespace Metaphor.Hooks;

/// <summary>Reads the game's text language (#1178), which the movie subtitles compare with the voice language: a 32-bit
/// global, 1 to 12 in the order of the game's language-folder table, 2 for English
/// (docs/findings/text-language-global-static.md, game build 548ddc95…, Steam build 18330018). Its address comes from the
/// game's one getter of it, <c>mov eax,[rip+disp32]</c> (6 bytes) at the start of <c>TextLanguageGetter</c>, in
/// <c>.ecode</c>, which the loader locates on its own (#300, after the build check) and only reads, never hooks or
/// calls. One read through <see cref="ModuleMemoryReader"/> per call; nothing is written. Until then, when it wasn't
/// located, and when a read fails, the language is unknown, which the subtitles take as English.</summary>
internal sealed class TextLanguageRead : IReadsGlobal
{
    private static readonly GlobalSpec Spec = new(
        "text language", [GameBuilds.Steam18330018], "TextLanguageGetter",
        LoadOffset: 0, DisplacementOffset: 2, InstructionLength: 6,
        TurnsOff: "the text language: movie subtitles assume English text");

    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    public GlobalSpec Global => Spec;

    public void Locate(nint address) => global = address;

    /// <summary>The text language now, or <see cref="TextLanguage.Unknown"/> when the global is unknown, unreadable or
    /// holds another value.</summary>
    public TextLanguage Read() =>
        GameTextLanguage.FromGameValue(global == 0 ? null : ModuleMemoryReader.ReadInt32(global));
}
