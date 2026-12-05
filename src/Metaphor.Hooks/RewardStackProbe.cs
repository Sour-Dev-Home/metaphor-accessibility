using System.Text;
using Metaphor.Core;

namespace Metaphor.Hooks;

/// <summary>A development-only probe of the field reward stack (#544), run from <see cref="LayoutAnimationListener"/>
/// when <see cref="RewardStackLayout.Opens"/> says the stack opened; <see cref="RewardStackLayout"/> cites where it sits.
/// Off the game's thread, it looks back from the part for the stack's vtable (<see cref="RewardStackLayout.FindStack"/>)
/// and checks the class there, then scans the stack's first <see cref="RewardStackLayout.Length"/> bytes for strings
/// (<see cref="StdStringScan"/>) <see cref="RewardStackLayout.ScanCount"/> times a second apart, logging each scan's
/// count and only the strings that changed, so a notice that shows after the open is caught. Whether the notice's text
/// sits in the stack is <c>[NEEDS VERIFICATION]</c>. Only reads, through <see cref="ModuleMemoryReader"/>'s
/// guard-page-safe copy, as nothing vouches for the addresses; Debug builds only, as only they have a message log.
/// </summary>
internal sealed class RewardStackProbe(MessageLog log, ClassNames names)
{
    private const int Chunk = 0x1000;
    private const int MaxFound = 4096;
    private const int MaxLogged = 64;

    /// <summary>Finds the stack that owns <paramref name="part"/> and scans it over the next seconds.</summary>
    public void Opened(nint part) => _ = Task.Run(async () =>
    {
        try
        {
            if (Find(part) is not { } stack)
            {
                return;
            }
            IReadOnlyList<(int Offset, string Text)> previous = [];
            for (var scan = 0; scan < RewardStackLayout.ScanCount; scan++)
            {
                if (scan > 0)
                {
                    await Task.Delay(RewardStackLayout.ScanIntervalMilliseconds).ConfigureAwait(false);
                }
                if (names.Of(stack) != RewardStackLayout.StackClass)
                {
                    log.UiProbed(RewardStackLayout.StackClass, stack, $"scan={scan} stack gone");
                    return;
                }
                previous = Scan(stack, scan, previous);
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // A probe must never take the game down; it says it failed instead.
            log.UiProbed(RewardStackLayout.PartClass, part, $"probe failed: {error.GetType().Name}");
        }
    });

    private nint? Find(nint part)
    {
        var start = part - RewardStackLayout.SearchWindow;
        var vtable = ModuleMemoryReader.MainModuleBase() + RewardStackLayout.StackVtableRva;
        var found = RewardStackLayout.FindStack(Copy(start, RewardStackLayout.SearchWindow), start, vtable);
        var className = found is { } at ? names.Of((nint)at) : null;
        if (className == RewardStackLayout.StackClass)
        {
            log.UiProbed(RewardStackLayout.PartClass, part, $"stack=0x{found:x} part=+0x{part - found:x}");
            return (nint)found!.Value;
        }
        log.UiProbed(RewardStackLayout.PartClass, part, found is null
            ? $"no {RewardStackLayout.StackClass} vtable in 0x{RewardStackLayout.SearchWindow:x} bytes before the part"
            : $"stack=0x{found:x} class={className ?? "?"} (not the reward stack)");
        return null;
    }

    private IReadOnlyList<(int Offset, string Text)> Scan(
        nint stack, int scan, IReadOnlyList<(int Offset, string Text)> previous)
    {
        // Found past the log's cap, so a string that shows late at a high offset still counts as changed.
        var found = StdStringScan.Find(Copy(stack, RewardStackLayout.Length), ReadText, MaxFound);
        var capped = found.Count == MaxFound ? " (capped)" : "";
        var changed = RewardStackLayout.Changed(previous, found);
        log.UiProbed(RewardStackLayout.StackClass, stack,
            $"scan={scan} strings={found.Count}{capped} changed={changed.Count}");
        foreach (var (offset, text) in changed.Take(MaxLogged))
        {
            log.UiProbed(RewardStackLayout.StackClass, stack, $"scan={scan} +0x{offset:x} text=\"{text.Replace('"', '\'')}\"");
        }
        return found;
    }

    // Copied a page at a time; a page that doesn't copy whole is cleared, so it adds nothing.
    private static byte[] Copy(nint start, int length)
    {
        var block = new byte[length];
        for (var at = 0; at < block.Length; at += Chunk)
        {
            var page = block.AsSpan(at, Math.Min(Chunk, block.Length - at));
            if (!ModuleMemoryReader.ReadBytesAvoidingGuardPages(start + at, page))
            {
                page.Clear();
            }
        }
        return block;
    }

    private static string? ReadText(long address, int size)
    {
        var bytes = new byte[size];
        return ModuleMemoryReader.ReadBytesAvoidingGuardPages((nint)address, bytes)
            ? Encoding.UTF8.GetString(bytes)
            : null;
    }
}
