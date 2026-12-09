using System.Globalization;
using Metaphor.Core;
using Metaphor.Features.Menus;

namespace Metaphor.Hooks;

/// <summary>The Story entry pop-up's per-frame update (#1454), <c>UUIC_Common_Story</c>'s vtable slot 13:
/// <c>void (window*)</c>, in <c>.ecode</c>. After each run it hands the window's entry id, page and whether it is
/// showing to <see cref="StoryPopups"/>, which speaks the pop-up as it opens and each page it turns to. In a run with the
/// message log on it also logs those fields whenever they change, up to <see cref="MaxRecords"/>, for the by-ear check
/// of the id's meaning.</summary>
/// <remarks>The window's fields are our reading of the update <c>0xf968d0</c> and the Story menu's <c>0x4c9b90</c> in
/// Ghidra 12.2 on build 548ddc95 (docs/findings/story-popup-window-static.md): the state at <c>+0x18</c> (0 showing,
/// 2 closed), the page at <c>+0x1c</c>, the page count at <c>+0x20</c>, the list's chosen id at <c>+0x24</c> and the
/// layout at <c>+0x28</c>, whose flag byte at <c>+0x8</c> has bit 2 set once it is ready (the window's own
/// <c>vf1</c>). The update does nothing until the layout is ready, so neither does this. The window is the game's own
/// argument, as the update itself reads it; the layout is read through the guarded reader.</remarks>
[GameHook(GameBuilds.Steam18330018)]
internal sealed class StoryWindowUpdateHook : IGameHook, IObserves4WithResult
{
    /// <summary>The most records one run writes.</summary>
    public const int MaxRecords = 500;

    private const int StateAt = 0x18;
    private const int PageAt = 0x1c;
    private const int CountAt = 0x20;
    private const int IdAt = 0x24;
    private const int LayoutAt = 0x28;
    private const int LayoutFlagsAt = 0x8;
    private const byte LayoutReady = 0x4;
    private const int Showing = 0;

    private readonly IStoryPopups popups;
    private readonly MessageLog? log;
    private readonly Lock gate = new();
    private (long Window, int State, int Page, int Count, int Id, bool Ready) last;
    private int records;

    public StoryWindowUpdateHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        popups = services.StoryPopups;
        log = services.Log;
    }

    public string SignatureName => "StoryWindowUpdate";

    public void Observe(nint window, nint unused2, nint unused3, nint unused4, nint result)
    {
        if (ModuleMemoryReader.ReadInt32(window + StateAt) is not { } state ||
            ModuleMemoryReader.ReadInt32(window + PageAt) is not { } page ||
            ModuleMemoryReader.ReadInt32(window + CountAt) is not { } count ||
            ModuleMemoryReader.ReadInt32(window + IdAt) is not { } id)
        {
            return;
        }
        var ready = Ready(window);
        popups.WindowUpdated(window, id, page, shown: state == Showing && ready && count > 0);
        if (log is not null)
        {
            LogChange(log, (window, state, page, count, id, ready));
        }
    }

    private static bool Ready(nint window)
    {
        // An array, not stackalloc: a stack buffer's loads are raw-memory reads outside the reader (rule 10).
        var flags = new byte[1];
        return ModuleMemoryReader.ReadPointer(window + LayoutAt) is { } layout && layout != 0 &&
            ModuleMemoryReader.ReadBytesAvoidingGuardPages(layout + LayoutFlagsAt, flags) &&
            (flags[0] & LayoutReady) != 0;
    }

    private void LogChange(MessageLog to, (long Window, int State, int Page, int Count, int Id, bool Ready) now)
    {
        lock (gate)
        {
            if (now == last || records >= MaxRecords)
            {
                return;
            }
            last = now;
            records++;
        }
        to.TutorialSeen("story", string.Create(CultureInfo.InvariantCulture,
            $"window=0x{now.Window:x} state={now.State} ready={(now.Ready ? 1 : 0)} page={now.Page} count={now.Count} id={now.Id}"));
    }
}
