using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Metaphor.CpkExtract;

/// <summary>The path an open file handle really points at, asked of the operating system about the handle itself, so a
/// folder swapped for a junction after the file was opened shows up (#983).</summary>
internal static class HandlePath
{
    /// <summary>The final path of <paramref name="handle"/> (with no <c>\\?\</c> prefix), or null when the system
    /// can't say.</summary>
    public static string? Of(SafeFileHandle handle)
    {
        if (OperatingSystem.IsWindows())
        {
            var buffer = new char[1024];
            var length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, 0);
            if (length == 0 || length >= buffer.Length)
            {
                return null;
            }
            var path = new string(buffer, 0, (int)length);
            return path.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + path[8..]
                : path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path[4..]
                : path;
        }
        if (OperatingSystem.IsLinux())
        {
            try
            {
                return new FileInfo($"/proc/self/fd/{handle.DangerousGetHandle()}").LinkTarget;
            }
            catch (IOException)
            {
                return null;
            }
        }
        return null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, char[] path, uint size, uint flags);
}
