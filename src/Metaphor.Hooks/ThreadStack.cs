using System.Runtime.InteropServices;

namespace Metaphor.Hooks;

/// <summary>A copy of this thread's own stack above the caller's frame (#93, #253): the frames of whoever called into
/// the mod, the game's among them. It only reads, between here and the stack's top as Windows reports it, through
/// <see cref="ModuleMemoryReader"/>.</summary>
internal static class ThreadStack
{
    // The current thread's stack bounds: low is the lowest address it may reach, high its top (exclusive).
    // https://learn.microsoft.com/windows/win32/api/processthreadsapi/nf-processthreadsapi-getcurrentthreadstacklimits
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern void GetCurrentThreadStackLimits(out nuint lowLimit, out nuint highLimit);

    /// <summary>Up to <paramref name="maxBytes"/> of this thread's stack from just below the caller's frame upward,
    /// a multiple of 8 long; empty when it can't be read.</summary>
    public static byte[] Read(int maxBytes)
    {
        var here = Here();
        GetCurrentThreadStackLimits(out _, out var high);
        var available = (long)high - here;
        if (available <= 0)
        {
            return [];
        }
        var stack = new byte[(int)Math.Min(available, maxBytes) & ~7];
        return ModuleMemoryReader.ReadBytes((nint)here, stack) ? stack : [];
    }

    // An address in this method's own frame, rounded up to 8: everything from here to the stack's top is the frames of
    // this thread's callers, the game's among them. Taking a local's address reads nothing.
    private static unsafe long Here()
    {
        long marker = 0;
        return ((long)&marker + 7) & ~7L;
    }
}
