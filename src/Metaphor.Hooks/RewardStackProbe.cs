using System.Text;
using Metaphor.Core;

namespace Metaphor.Hooks;

/// <summary>A development-only probe of the field reward stack (#544), run from <see cref="LayoutAnimationListener"/>
/// when <see cref="RewardStackLayout.Opens"/> says the stack opened; <see cref="RewardStackLayout"/> cites where it sits.
/// It checks the stack's class, then logs the strings <see cref="StdStringScan"/> finds in its first
/// <see cref="RewardStackLayout.Length"/> bytes as it opens and again <see cref="LaterMilliseconds"/> later (class
/// checked again), so a session can tell whether the notice's text sits in the stack and where. Whether it does is
/// <c>[NEEDS VERIFICATION]</c>. Only reads, through <see cref="ModuleMemoryReader"/>'s guard-page-safe copy, as nothing
/// vouches for the addresses; Debug builds only, as only they have a message log.</summary>
internal sealed class RewardStackProbe(MessageLog log, ClassNames names)
{
    private const int Chunk = 0x1000;
    private const int MaxStrings = 64;
    private const int LaterMilliseconds = 1000;

    /// <summary>Probes the stack that owns <paramref name="part"/>, now and once more later.</summary>
    public void Opened(nint part)
    {
        var stack = (nint)RewardStackLayout.StackOf(part);
        if (!IsStack(stack, part))
        {
            return;
        }
        Scan(stack, "open");
        _ = Task.Delay(LaterMilliseconds).ContinueWith(_ =>
        {
            if (IsStack(stack, part))
            {
                Scan(stack, "later");
            }
        }, TaskScheduler.Default);
    }

    private bool IsStack(nint stack, nint part)
    {
        try
        {
            var className = names.Of(stack);
            if (className == RewardStackLayout.StackClass)
            {
                return true;
            }
            log.UiProbed(RewardStackLayout.PartClass, part,
                $"stack=0x{stack:x} class={className ?? "?"} (not the reward stack)");
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            log.UiProbed(RewardStackLayout.PartClass, part, $"class check failed: {error.GetType().Name}");
        }
        return false;
    }

    private void Scan(nint stack, string moment)
    {
        try
        {
            // Copied a page at a time; a page that doesn't copy whole is cleared, so it adds nothing.
            var block = new byte[RewardStackLayout.Length];
            for (var at = 0; at < block.Length; at += Chunk)
            {
                var page = block.AsSpan(at, Chunk);
                if (!ModuleMemoryReader.ReadBytesAvoidingGuardPages(stack + at, page))
                {
                    page.Clear();
                }
            }
            var found = StdStringScan.Find(block, ReadText, MaxStrings);
            var capped = found.Count == MaxStrings ? " (capped)" : "";
            log.UiProbed(RewardStackLayout.StackClass, stack, $"scan={moment} strings={found.Count}{capped}");
            foreach (var (offset, text) in found)
            {
                log.UiProbed(RewardStackLayout.StackClass, stack,
                    $"scan={moment} +0x{offset:x} text=\"{text.Replace('"', '\'')}\"");
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // A probe must never take the game down; it says it failed instead.
            log.UiProbed(RewardStackLayout.StackClass, stack, $"scan={moment} failed: {error.GetType().Name}");
        }
    }

    private static string? ReadText(long address, int size)
    {
        var bytes = new byte[size];
        return ModuleMemoryReader.ReadBytesAvoidingGuardPages((nint)address, bytes)
            ? Encoding.UTF8.GetString(bytes)
            : null;
    }
}
