using System.Buffers.Binary;
using System.Text;

namespace Metaphor.ScreenCensus;

// The layouts read here are MSVC's x64 run-time type information, as Metaphor.Core's RttiName and
// tools/ghidra/MetaphorQuery.java read them; their source is Ghidra 12.2's Rtti4Model.java, Rtti3Model.java,
// Rtti2Model.java, Rtti1Model.java and TypeDescriptorModel.java (MicrosoftCodeAnalyzer-src.zip in the install), and the
// method is docs/raw-sources/ui-focus-candidates-2026-11-16.md. The PE headers are the PE/COFF specification's.

/// <summary>A class the exe's type information names: its decorated name without <c>.?AV</c>/<c>.?AU</c> and the closing
/// <c>@@</c> (such as <c>TitleChoice@ope@ui@app</c>), its type descriptor's module offset, its primary vtable's (null
/// when no complete object locator at offset 0 points at the descriptor, as for a plain struct) and its base classes,
/// nearest first, the class itself left out.</summary>
public sealed record TypeInfoClass(string Name, long DescriptorRva, long? VtableRva, IReadOnlyList<string> Bases);

/// <summary>Reads every class's type information from a PE32+ image's bytes as they are on disk: nothing is mapped,
/// launched or unpacked.</summary>
public static class TypeInfo
{
    private const uint ExecuteFlag = 0x20000000;

    private sealed record Section(long VirtualAddress, long VirtualSize, long RawOffset, long RawSize, bool Code);

    /// <summary>Every class whose decorated name ends with <paramref name="suffix"/> (such as <c>@ope@ui@app</c>),
    /// sorted by name.</summary>
    public static IReadOnlyList<TypeInfoClass> Classes(byte[] image, string suffix)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(suffix);
        var (imageBase, sections) = Headers(image);
        long? RvaOf(long offset) =>
            sections.FirstOrDefault(s => offset >= s.RawOffset && offset < s.RawOffset + s.RawSize) is { } s
                ? s.VirtualAddress + offset - s.RawOffset
                : null;
        long? OffsetOf(long rva) =>
            sections.FirstOrDefault(s => rva >= s.VirtualAddress && rva < s.VirtualAddress + Math.Min(s.VirtualSize, s.RawSize)) is { } s
                ? s.RawOffset + rva - s.VirtualAddress
                : null;

        // Type descriptors: an 8-byte vtable pointer, 8 spare bytes, then the decorated name.
        var descriptors = new Dictionary<long, string>();
        var marker = ".?A"u8;
        for (var at = 0; ;)
        {
            var found = image.AsSpan(at).IndexOf(marker);
            if (found < 0)
            {
                break;
            }
            var start = at + found;
            at = start + marker.Length;
            if (start < 0x10 || start + 4 >= image.Length || image[start + 3] is not ((byte)'V' or (byte)'U') ||
                RvaOf(start - 0x10) is not { } rva)
            {
                continue;
            }
            var end = image.AsSpan(start).IndexOf((byte)0);
            if (end < 6 || end > 4096)
            {
                continue;
            }
            var decorated = Encoding.ASCII.GetString(image, start, end);
            if (decorated.EndsWith("@@", StringComparison.Ordinal))
            {
                descriptors[rva] = decorated[4..^2];
            }
        }

        // Complete object locators: signature 1, their own module offset at +0x14, a known descriptor at +0x0C.
        var locators = new Dictionary<long, (int Offset, long Descriptor, long Hierarchy)>();
        foreach (var section in sections.Where(s => !s.Code))
        {
            for (var at = section.RawOffset; at + 0x18 <= section.RawOffset + section.RawSize; at += 4)
            {
                if (Int32(image, at) != 1)
                {
                    continue;
                }
                var self = section.VirtualAddress + at - section.RawOffset;
                if (Int32(image, at + 0x14) == self && descriptors.ContainsKey(Int32(image, at + 0x0C)))
                {
                    locators[self] = (Int32(image, at + 4), Int32(image, at + 0x0C), Int32(image, at + 0x10));
                }
            }
        }

        // Vtables: the qword before one holds a locator's address.
        var primaryVtable = new Dictionary<long, long>();
        foreach (var section in sections.Where(s => !s.Code))
        {
            var first = section.RawOffset + (8 - section.VirtualAddress % 8) % 8;
            for (var at = first; at + 16 <= section.RawOffset + section.RawSize; at += 8)
            {
                var value = BinaryPrimitives.ReadInt64LittleEndian(image.AsSpan((int)at, 8));
                if (value > imageBase && locators.TryGetValue(value - imageBase, out var locator) && locator.Offset == 0)
                {
                    var vtable = section.VirtualAddress + at - section.RawOffset + 8;
                    if (!primaryVtable.TryGetValue(locator.Descriptor, out var known) || vtable < known)
                    {
                        primaryVtable[locator.Descriptor] = vtable;
                    }
                }
            }
        }
        var hierarchyOf = locators.Values.Where(l => l.Offset == 0)
            .GroupBy(l => l.Descriptor).ToDictionary(g => g.Key, g => g.First().Hierarchy);

        IReadOnlyList<string> BasesOf(long descriptor)
        {
            // Class hierarchy descriptor: base count at +8, base class array's offset at +0x0C; each base class
            // descriptor starts with its type descriptor's offset, and the first base is the class itself.
            if (!hierarchyOf.TryGetValue(descriptor, out var hierarchy) || OffsetOf(hierarchy) is not { } chd)
            {
                return [];
            }
            var count = Int32(image, chd + 8);
            if (count is < 1 or > 256 || OffsetOf(Int32(image, chd + 0x0C)) is not { } array)
            {
                return [];
            }
            var bases = new List<string>();
            for (var i = 1; i < count; i++)
            {
                if (OffsetOf(Int32(image, array + 4 * i)) is { } bcd &&
                    descriptors.TryGetValue(Int32(image, bcd), out var name))
                {
                    bases.Add(name);
                }
            }
            return bases;
        }

        return descriptors.Where(d => d.Value.EndsWith(suffix, StringComparison.Ordinal))
            .GroupBy(d => d.Value, StringComparer.Ordinal)
            .Select(g => g.OrderBy(d => primaryVtable.ContainsKey(d.Key) ? 0 : 1).ThenBy(d => d.Key).First())
            .Select(d => new TypeInfoClass(
                d.Value, d.Key, primaryVtable.TryGetValue(d.Key, out var v) ? v : null, BasesOf(d.Key)))
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static int Int32(byte[] image, long at) =>
        at >= 0 && at + 4 <= image.Length ? BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan((int)at, 4)) : 0;

    private static (long ImageBase, IReadOnlyList<Section> Sections) Headers(byte[] image)
    {
        var pe = Int32(image, 0x3C);
        if (image.Length < 0x40 || image[0] != 'M' || image[1] != 'Z' || pe <= 0 || Int32(image, pe) != 0x4550)
        {
            throw new InvalidDataException("not a PE image");
        }
        var sectionCount = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(pe + 6, 2));
        var optionalSize = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(pe + 20, 2));
        var optional = pe + 24;
        if (BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(optional, 2)) != 0x20B)
        {
            throw new InvalidDataException("not a PE32+ (64-bit) image");
        }
        var imageBase = BinaryPrimitives.ReadInt64LittleEndian(image.AsSpan(optional + 24, 8));
        var sections = new List<Section>();
        for (var i = 0; i < sectionCount; i++)
        {
            var header = optional + optionalSize + 40 * i;
            sections.Add(new(
                (uint)Int32(image, header + 12), (uint)Int32(image, header + 8), (uint)Int32(image, header + 20),
                (uint)Int32(image, header + 16), ((uint)Int32(image, header + 36) & ExecuteFlag) != 0));
        }
        return (imageBase, sections);
    }
}
