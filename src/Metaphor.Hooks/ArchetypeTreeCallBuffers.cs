namespace Metaphor.Hooks;

/// <summary>The sizes of the buffers <c>ArchetypeTreeCursorHook</c> hands the game's own functions (#1798), and
/// the widths those functions touch through them, from their disassembly on game build 548ddc95…, Steam 18330018
/// (docs/findings/archetype-tree-cursor-jump-static.md). Plain C# with no Windows types, so Core's tests compile it in
/// and check each buffer covers its access with margin.</summary>
internal static class ArchetypeTreeCallBuffers
{
    /// <summary>The node position getter <c>0xaa64b0</c> writes its out vector through <c>0x141c190</c>, which stores
    /// one 8-byte qword at the pointer, twice; nothing else in the getter writes through it.</summary>
    internal const int NodePositionStoreBytes = 8;

    /// <summary>The cursor move <c>0xab4000</c> passes the delta to <c>0xaba830</c>, which reads one 8-byte qword from
    /// it and writes nothing through it.</summary>
    internal const int MoveCursorReadBytes = 8;

    /// <summary>The study cost <c>0xf2d4a0</c> and the table cost <c>0x37d8b0</c> it calls with the same pointer each
    /// read one 4-byte class ID from it and write nothing through it
    /// (docs/findings/archetype-study-cost-and-discounts-static.md, #933).</summary>
    internal const int StudyCostReadBytes = 4;

    /// <summary>The floats the hook reads back from the getter's vector: x and y.</summary>
    internal const int FloatsRead = 2;

    /// <summary>Each buffer's size: 64 bytes, eight times the widest access, so a wider store on a misread never
    /// reaches past the mod's own array.</summary>
    internal const int Bytes = 64;

    /// <summary><see cref="Bytes"/> as floats, the length of each pinned array.</summary>
    internal const int Floats = Bytes / sizeof(float);

    /// <summary><see cref="Bytes"/> as ints, the length of the class ID array the study cost reads.</summary>
    internal const int Ints = Bytes / sizeof(int);
}
