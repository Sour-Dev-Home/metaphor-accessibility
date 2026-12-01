using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Metaphor.Core;
using Metaphor.Core.Battle;
using Reloaded.Hooks.Definitions;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace Metaphor.Hooks;

/// <summary>The battle target cursor's focus (#253): <c>void (UUIC_Battle_TargetCursor* this, uint slot)</c>, slot 4 of
/// the cursor's vtable, at <c>0xf26ec0</c> in <c>.ecode</c> on build 548ddc95… (Steam build 18330018). It is thirteen
/// bytes, too short to detour, and reached only through the vtable, so this hook swaps the vtable's slot instead (the
/// maintainer's decision of 2026-11-23 on #253): a behaviour-changing hook written the long way (ADR 0007,
/// architecture rule 14's exception). The vtable is at rva <c>0x2250280</c> in <c>.udata</c>, read-only data; its
/// constructor isn't in analysed code, so the rva is this build's, and nothing is written unless the loader's build
/// check passed, the slot-4 signature matched once, slot 4 holds that signature's address and the vtable's RTTI names
/// <c>UUIC_Battle_TargetCursor@ui@app</c> (docs/findings/battle-target-cursor-index-static.md). The one write is the
/// slot's 8 bytes, through <c>WriteProcessMemory</c>, which fails instead of faulting. That call alone is refused on the
/// read-only page (error 998 in game, 2026-11-24), so <see cref="ReadOnlyPageWrite"/> makes the page writable with
/// <c>VirtualProtect</c> around it and puts the old protection back (the maintainer's decision of 2026-11-24 on #253);
/// it is read back, and the original pointer goes back on any failure and when the process exits
/// (<see cref="VtableSwap"/>). The mod can't be unloaded (<c>CanUnload</c> is false). Every call hands the slot to the
/// feature and then calls the original function, always. Nothing in <c>.text1</c> is read as code or touched.</summary>
[GameHook(GameBuilds.Steam18330018)]
[SuppressMessage("Design", "CA1031", Justification = "An exception must never cross back into the game.")]
internal sealed class BattleTargetCursorHook : IGameHook, IChangesBehaviour
{
    // Both pointer-sized (rule 9): the slot's upper half passes on as the game left it.
    private delegate nint Function(nint cursor, nint slot);

    private const long VtableRva = 0x2250280;
    private const int FocusSlot = 4;
    private const string CursorClass = "UUIC_Battle_TargetCursor@ui@app";
    private const int LongestClassName = 128;
    private const int LayoutAt = 0x18;
    private const int MeshesAt = 0x68;

    private static readonly nint CurrentProcess = -1;

    private readonly IBattleTargetObserver observer;
    private readonly MessageLog? log;
    private readonly Function callback;
    private readonly CallerAddress module = new();
    private Function? original;
    private IReverseWrapper<Function>? wrapper;
    private VtableSwap? swap;
    private nint lastCursor;
    private int lastSlot = -1;

    public BattleTargetCursorHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        observer = services.BattleTarget;
        log = services.Log;
        callback = OnCall;
    }

    public string SignatureName => "BattleTargetCursorFocus";

    public void Activate(IReloadedHooks hooks, nint address)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        // The original and the wrapper the slot will point at are stored before the slot changes (rule 11).
        original = hooks.CreateWrapper<Function>(address, out _);
        wrapper = hooks.CreateReverseWrapper(callback);
        swap = new VtableSwap(
            CursorClass, module.ModuleBase, module.ModuleSize,
            at => ModuleMemoryReader.ReadPointer((nint)at),
            at => ModuleMemoryReader.ReadInt32((nint)at),
            at => ModuleMemoryReader.ReadAnsiString((nint)at, LongestClassName),
            WritePointer);
        var result = swap.Swap(module.ModuleBase + VtableRva, FocusSlot, address, wrapper.WrapperPointer);
        if (result != VtableSwapResult.Swapped)
        {
            // The loader logs the hook as not installed.
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture, $"target cursor vtable slot not swapped: {result}"));
        }
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Restore();
    }

    private void Restore()
    {
        try
        {
            swap?.Restore();
        }
        catch (Exception)
        {
        }
    }

    // https://learn.microsoft.com/windows/win32/api/memoryapi/nf-memoryapi-writeprocessmemory
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteProcessMemory(nint process, nint address, byte[] buffer, nuint size, out nuint written);

    // https://learn.microsoft.com/windows/win32/api/memoryapi/nf-memoryapi-virtualprotect
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool VirtualProtect(nint address, nuint size, uint protection, out uint old);

    // One aligned pointer into the vtable the swap has checked, never an address from the game: its page is made
    // writable only for the write.
    private static bool WritePointer(long address, long value) =>
        ReadOnlyPageWrite.WritePointer(address, value, Protect, WriteBytes);

    private static uint? Protect(long address, uint protection) =>
        VirtualProtect((nint)address, sizeof(long), protection, out var old) ? old : null;

    private static bool WriteBytes(long address, long value)
    {
        var bytes = new byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        return WriteProcessMemory(CurrentProcess, (nint)address, bytes, (nuint)bytes.Length, out var written) &&
            written == (nuint)bytes.Length;
    }

    // The Debug line comes first and in its own try (#253): a feature that throws must not hide that the game called.
    private nint OnCall(nint cursor, nint slot)
    {
        var index = (int)(uint)slot;
        try
        {
            if (log is not null)
            {
                Log(cursor, index);
            }
        }
        catch (Exception)
        {
        }
        try
        {
            observer.Focused(cursor, index);
        }
        catch (Exception e)
        {
            LogFailure(e);
        }
        return original!(cursor, slot);
    }

    // Debug builds: the exception's type only, no game text.
    private void LogFailure(Exception e)
    {
        try
        {
            log?.Requested(SignatureName, "observer threw " + e.GetType().Name);
        }
        catch (Exception)
        {
        }
    }

    // Debug builds: each change of cursor or slot, with how many meshes the cursor's layout has (6 or 10), for the
    // by-ear check of which enemy a slot is.
    private void Log(nint cursor, int index)
    {
        if (cursor == lastCursor && index == lastSlot)
        {
            return;
        }
        (lastCursor, lastSlot) = (cursor, index);
        var meshes = ModuleMemoryReader.ReadPointer(cursor + LayoutAt) is { } layout && layout != 0
            ? ModuleMemoryReader.ReadInt32(layout + MeshesAt)
            : null;
        log!.Requested(SignatureName, string.Create(CultureInfo.InvariantCulture,
            $"cursor=0x{cursor:x} slot={index} meshes={(meshes is { } m ? m.ToString(CultureInfo.InvariantCulture) : "?")}"));
    }
}

/// <summary>A Debug probe for #253: the target cursor layout's focus, <c>0xaea700</c> in <c>.ecode</c> on build
/// 548ddc95… (Steam build 18330018), <c>void (TargetCursorLayout* layout, uint index)</c>, the function
/// <see cref="BattleTargetCursorHook"/>'s slot 4 jumps to. Its one analysed caller is that slot, but a reference from
/// <c>.xcode</c> also names it, and in play (2026-11-24 and 2026-11-30) the swapped slot never fired, so this logs every
/// change of layout or index with the layout's class, its mesh count and the calling code: if it fires on a target move,
/// the focus reaches the layout without slot 4 (docs/findings/battle-target-cursor-index-static.md). A full function
/// body, no relative operand in its first 16 bytes. Only reads: the loader's adapter calls the original unchanged
/// (rule 14). Never installs in a Release build.</summary>
[GameHook(GameBuilds.Steam18330018, DevOnly = true)]
internal sealed class TargetCursorLayoutFocusListener : IGameHook, IObserves3
{
    private const int MeshesAt = 0x68;

    private readonly MessageLog? log;
    private readonly ClassNames names = new();
    private readonly CallerAddress caller = new();
    private readonly Lock gate = new();
    private nint lastLayout;
    private int lastIndex = -1;

    public TargetCursorLayoutFocusListener(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        log = services.Log;
    }

    public string SignatureName => "TargetCursorLayoutFocus";

    /// <summary>Observed before the focus runs; only <paramref name="layout"/> and the low half of
    /// <paramref name="index"/> are arguments, the third is whatever the register held.</summary>
    public void Observe(nint layout, nint index, nint third)
    {
        if (log is null)
        {
            return;
        }
        var slot = (int)(uint)index;
        lock (gate)
        {
            if (layout == lastLayout && slot == lastIndex)
            {
                return;
            }
            (lastLayout, lastIndex) = (layout, slot);
        }
        var meshes = ModuleMemoryReader.ReadInt32(layout + MeshesAt);
        log.Requested(SignatureName, string.Create(CultureInfo.InvariantCulture,
            $"layout=0x{layout:x} class={names.Of(layout) ?? "?"} index={slot} meshes={(meshes is { } m ? m.ToString(CultureInfo.InvariantCulture) : "?")} {caller.Find()}"));
    }
}
