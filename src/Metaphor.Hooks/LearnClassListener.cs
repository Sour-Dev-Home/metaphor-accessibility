using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>Issue #625, in Release as in Debug since #1788: each call of the archetype learn function <c>LearnClass</c>
/// (<c>0x389c70</c>) hands a class the member didn't have to <see cref="HookServices.ArchetypeLearns"/>, and in a Debug
/// build is one message-log line with the member, the class record, its class ID and whether the member already had it
/// (<see cref="LearnClassCall"/>; the message log is null in Release). Observed before the original runs, so the slots are as they were before
/// learning. The function is whole in <c>.ecode</c>, not a jump stub into <c>.text1</c> (Ghidra 12.2,
/// <c>disasm 0x389c70</c>, game build 548ddc95…, Steam build 18330018). Only reads: the loader's adapter guards Observe
/// and calls the original unchanged (rule 14); every argument is observed pointer-sized (rule 9) and narrowed only for
/// the reads.</summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class LearnClassListener : IGameHook, IObserves3
{
    private readonly MessageLog? log;
    private readonly IArchetypeLearnObserver? learns;
    private readonly GameDataRead data;

    public LearnClassListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
        learns = services.ArchetypeLearns;
        data = services.GameData;
    }

    public string SignatureName => "LearnClass";

    /// <summary><paramref name="first"/> holds the member in its low 32 bits, <paramref name="second"/> the class
    /// record; <paramref name="third"/> is passed on unread.</summary>
    public void Observe(nint first, nint second, nint third)
    {
        if (log is null && learns is null)
        {
            return;
        }
        var member = unchecked((int)first);
        var classId = second == 0 ? null : ModuleMemoryReader.ReadInt32(second + LearnClassCall.ClassIdOffset);
        bool? known = null;
        var slots = new byte[LearnClassCall.SlotsLength];
        if (classId is { } id && data.UnitAddress(member) is { } unit &&
            ModuleMemoryReader.ReadBytes(unit + LearnClassCall.SlotsOffset, slots))
        {
            known = LearnClassCall.Known(slots, id);
        }
        log?.MenuNote(LearnClassCall.Line(member, second, classId, known));
        if (LearnClassCall.NewClass(classId, known) is { } learned)
        {
            learns?.Learned(member, learned);
        }
    }
}
