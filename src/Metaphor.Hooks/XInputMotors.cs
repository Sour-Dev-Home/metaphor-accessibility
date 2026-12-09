using System.Runtime.InteropServices;
using Metaphor.Core.Input;

namespace Metaphor.Hooks;

/// <summary>Drives the pads' motors with XInput's <c>XInputSetState</c> from System32's <c>xinput1_4.dll</c> (#915),
/// the DLL and function the game itself imports; no game code is patched or called
/// (<c>docs/findings/pad-rumble-pipeline-static.md</c>). The signature, the user indices 0 to 3 and the return codes
/// are quoted in <c>docs/raw-sources/xinput-set-state-2026-12-09.md</c>.</summary>
internal sealed class XInputMotors : IPadMotors
{
    // XUSER_MAX_COUNT in Xinput.h (Windows SDK 10.0.26100.0).
    private const uint UserCount = 4;

    /// <summary>Sets both motors on each of the four user indices; an index with no pad answers
    /// ERROR_DEVICE_NOT_CONNECTED, which is ignored.</summary>
    public void Drive(ushort low, ushort high)
    {
        var vibration = new Vibration { LeftMotorSpeed = low, RightMotorSpeed = high };
        for (uint user = 0; user < UserCount; user++)
        {
            _ = XInputSetState(user, ref vibration);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Vibration
    {
        public ushort LeftMotorSpeed;
        public ushort RightMotorSpeed;
    }

    [DllImport("xinput1_4.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint XInputSetState(uint userIndex, ref Vibration vibration);
}
