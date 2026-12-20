using System.Globalization;
using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>Issue #625: the story's awakenings (chapter 1's mine script among them) call the script function
/// <c>FldPresetCharaArchitype</c> (<c>0x906e10</c>) beside <c>JoinParty</c> and <c>SetPartyMemberAwakened</c>, and it
/// fills the member's archetype slots through <c>0x3899c0</c>, never <c>LearnClass</c>, so
/// <see cref="LearnClassListener"/> doesn't hear them. This hook reads the slots before and after the original and
/// hands each class the member gained to <see cref="HookServices.ArchetypeLearns"/>; in dev mode it is one
/// message-log line. The function is whole in <c>.ecode</c>, not a jump stub, with the member in <c>ecx</c>, read
/// statically from its prologue's <c>mov r15d,ecx</c> and not yet live <c>[NEEDS VERIFICATION]</c> (Ghidra 12.2,
/// <c>disasm 0x906e10</c>, game build 548ddc95…, Steam build 18330018;
/// docs/findings/archetype-gain-paths-static.md). Only reads: the loader's adapter guards Observe and the callback it
/// returns, and calls the original unchanged (rule 14); the member is observed pointer-sized (rule 9) and narrowed
/// only for the reads.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class PresetArchetypeListener : IGameHook, IObserves3Around
{
    private readonly MessageLog? log;
    private readonly IArchetypeLearnObserver? learns;
    private readonly GameDataRead data;

    public PresetArchetypeListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        learns = services.ArchetypeLearns;
        data = services.GameData;
    }

    public string SignatureName => "FldPresetCharaArchitype";

    /// <summary><paramref name="first"/> holds the member in its low 32 bits; the other two are passed on unread.
    /// </summary>
    public Action? Observe(nint first, nint second, nint third)
    {
        if (log is null && learns is null)
        {
            return null;
        }
        var member = unchecked((int)first);
        if (data.UnitAddress(member) is not { } unit)
        {
            return null;
        }
        var before = new byte[LearnClassCall.SlotsLength];
        if (!ModuleMemoryReader.ReadBytes(unit + LearnClassCall.SlotsOffset, before))
        {
            return null;
        }
        return () =>
        {
            var after = new byte[LearnClassCall.SlotsLength];
            if (!ModuleMemoryReader.ReadBytes(unit + LearnClassCall.SlotsOffset, after))
            {
                return;
            }
            var gained = LearnClassCall.Gained(before, after);
            log?.MenuNote(string.Create(CultureInfo.InvariantCulture,
                $"preset-archetype member={member} gained={string.Join(',', gained)}"));
            foreach (var classId in gained)
            {
                learns?.Learned(member, classId);
            }
        };
    }
}
