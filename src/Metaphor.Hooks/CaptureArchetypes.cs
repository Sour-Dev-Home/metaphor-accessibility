#if DEBUG
using Metaphor.Core;

namespace Metaphor.Hooks;

/// <summary>#935's session probe (Debug builds only): passes each read of a unit's archetype bytes through unchanged,
/// and writes a <see cref="CaptureLines.Archetypes"/> line when that unit's bytes changed since its last read. The
/// Equipment character list's R3 is the only reader (<c>MemberRanks</c>), so a line follows a press. The bytes are the
/// ones <see cref="ArchetypeRank"/> reads, from unit <c>+0x94</c> (docs/findings/menu-values-party-unit-static.md,
/// section 6, game build 548ddc95…, Steam 18330018), <c>[NEEDS VERIFICATION]</c> until the session reads them. It reads
/// nothing of its own and never throws into the caller.</summary>
internal sealed class CaptureArchetypes(IUnitArchetypes inner, MessageLog log) : IUnitArchetypes
{
    private readonly InputStateChanges changes = new();

    public int LastUnit => inner.LastUnit;

    public byte[]? Read(int unit)
    {
        var bytes = inner.Read(unit);
        var line = CaptureLines.Archetypes(unit, bytes ?? []);
        if (changes.Changed(unit.ToString(System.Globalization.CultureInfo.InvariantCulture), line))
        {
            log.Capture(line);
        }
        return bytes;
    }
}
#endif
