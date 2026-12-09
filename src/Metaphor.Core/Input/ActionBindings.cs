using System.Globalization;
using System.Text;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Input;

/// <summary>One input action's current binding in the game's live map (#1229): its pad mask (the game's 16-bit mask, or
/// a negative stick sentinel), its mouse button and its key's virtual-key code (10000 when unbound).</summary>
public readonly record struct ActionBinding(int Pad, int Mouse, int Key);

/// <summary>The game's live action-binding map (#1229): an MSVC <c>unordered_map</c> from input-action ID to its
/// binding, which the game's input code and button glyphs read and Key Configuration's OK writes. Its list head pointer
/// is at <c>map+0x8</c> and its size at <c>map+0x10</c>; each node holds the next node at <c>+0x0</c>, the action at
/// <c>+0x10</c> and the pad mask, mouse and key at <c>+0x14</c>, <c>+0x18</c>, <c>+0x1c</c>. Game build 548ddc95…
/// (Steam build 18330018): docs/findings/live-action-bindings-static.md.</summary>
public static class ActionBindings
{
    /// <summary>The most nodes the walk follows: the game seeds about 60 actions; more means a bad read.</summary>
    public const int MostActions = 256;

    /// <summary>An unbound action's key code (docs/findings/live-action-bindings-static.md, the input readers' test).
    /// </summary>
    public const int Unbound = 10000;

    private const int HeadOffset = 0x8;
    private const int SizeOffset = 0x10;
    private const int ActionOffset = 0x10;
    private const int PadOffset = 0x14;
    private const int MouseOffset = 0x18;
    private const int KeyOffset = 0x1c;

    /// <summary>Each action's binding in the map at <paramref name="map"/>, read through <paramref name="readAddress"/>
    /// and <paramref name="readValue"/> (a pointer and a 32-bit value at an address); null when a read fails, the size
    /// is out of range, or the list doesn't close on its head within the size.</summary>
    public static IReadOnlyDictionary<int, ActionBinding>? Walk(
        long map, Func<long, long?> readAddress, Func<long, int?> readValue)
    {
        ArgumentNullException.ThrowIfNull(readAddress);
        ArgumentNullException.ThrowIfNull(readValue);
        if (readAddress(map + HeadOffset) is not { } head || head == 0 ||
            readValue(map + SizeOffset) is not { } size || size is < 0 or > MostActions)
        {
            return null;
        }
        var bindings = new Dictionary<int, ActionBinding>(size);
        var node = readAddress(head);
        for (var count = 0; node != head; count++)
        {
            if (count == size || node is not { } at || at == 0 ||
                readValue(at + ActionOffset) is not { } action || readValue(at + PadOffset) is not { } pad ||
                readValue(at + MouseOffset) is not { } mouse || readValue(at + KeyOffset) is not { } key)
            {
                return null;
            }
            bindings[action] = new ActionBinding(pad, mouse, key);
            node = readAddress(at);
        }
        return bindings;
    }

    /// <summary>The map as one probe line for the dev-mode log: each action in order as
    /// <c>id=pad:0x… (buttons) mouse:n key:0x…</c>, a negative pad value and an unbound key (10000) left as numbers.
    /// </summary>
    public static string ProbeLine(IReadOnlyDictionary<int, ActionBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        var line = new StringBuilder();
        foreach (var (action, binding) in bindings.OrderBy(pair => pair.Key))
        {
            if (line.Length > 0)
            {
                line.Append("; ");
            }
            line.Append(CultureInfo.InvariantCulture, $"{action}=pad:{Pad(binding.Pad)} mouse:{binding.Mouse} ");
            line.Append(binding.Key is >= 0 and <= 0xFF
                ? string.Create(CultureInfo.InvariantCulture, $"key:0x{binding.Key:x2}")
                : string.Create(CultureInfo.InvariantCulture, $"key:{binding.Key}"));
        }
        return line.ToString();
    }

    private static string Pad(int mask) => mask < 0
        ? mask.ToString(CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture,
            $"0x{mask:x4}{(BindingNames.SpokenButtons(mask) is { } said ? $"({said})" : "")}");
}
