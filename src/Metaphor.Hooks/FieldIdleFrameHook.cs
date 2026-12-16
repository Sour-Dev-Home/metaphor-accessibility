using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Metaphor.Core;
using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>The field's free-roam frame (#955): <c>fldScene_Idle::vf3</c>, <c>(scene* this, float seconds)</c> at
/// <c>0x5f0310</c> in <c>.ecode</c>, a whole function body that scales the frame's time by the scene-speed slots before
/// it updates the field's units (docs/findings/field-pause-byte-setter-and-free-slot-static.md, game build 548ddc95…,
/// Steam 18330018). Observed before the original runs, on the game's own thread, each frame hands
/// <see cref="SettingsFieldPause"/> the field's scene-speed setter, <c>0x5e6a50(slot, float rate, byte force)</c>, also a
/// whole <c>.ecode</c> body and not a jump stub into <c>.text1</c> (ADR 0010), which it calls as
/// <c>(4, rate, force)</c>. The frame's own float travels in <c>xmm1</c>, which the shape passes on untouched.
/// <para>The setter comes through <see cref="Calls"/>, so the loader hands it over only on a game build this hook's
/// <c>[GameHook]</c> names and only where both signatures matched exactly once (ground rule 2, <c>HookPlanner</c>); on
/// any other build the hook isn't installed and nothing is ever called. The frame itself passes through unchanged: the
/// call is the only effect on a player's run, made through the game's own setter rather than a write, so it keeps the
/// shape's guarded pass-through (rule 14) instead of hooking the frame itself.</para>
/// <para>In dev mode only (ADR 0034), the frame also writes the story jump's pending flag change (#1919,
/// <see cref="StoryFlagWrites"/>) into the story flag table, on this same thread before the field updates: each dword
/// read, its bits set and cleared, and written back through <c>WriteProcessMemory</c>, which fails instead of faulting.
/// The table and its bit order are the flag test's (docs/findings/story-flags-and-quests-for-the-trail-static.md); that
/// a plain write is all the game's own <c>BitOn</c> and <c>BitOff</c> do is in
/// docs/findings/story-flag-write-static.md. Without dev mode the builder hands this hook no writes, so nothing is
/// written.</para>
/// <para>In dev mode only, with its own setting on, the frame also makes the map jump's one call (#2055, ADR 0036): the
/// game's own map request <c>0x522510(request*)</c>, a whole <c>.ecode</c> body that copies the <c>0x38</c>-byte request
/// and itself runs protected code twice, as it does on the game's readable map changes. ADR 0036 allows this call and no
/// other. The request comes from <see cref="MapJumps.Take"/>, which hands each over once
/// (docs/findings/script-function-calls-for-a-dev-jump-static.md). Without dev mode, or
/// with the setting off as the game starts, its signature isn't in <see cref="Calls"/>, so it is never looked for, the
/// pause doesn't depend on it, and a jump asked for later is refused.</para>
/// <para>The idea is Arcana's (<c>ChipsAhoiMcCoy/arcana</c>, Zlib licence, no commit pinned; CREDITS.md): its settings
/// menu pauses the game while exploring. Idea only, no code seen or taken.</para></summary>
[GameHook(GameBuilds.Steam18330018)]
internal sealed unsafe class FieldIdleFrameHook : IGameHook, IObserves2WithDouble
{
    private const string Setter = "FldSceneSpeedRateSet";

    private static readonly nint CurrentProcess = -1;

    private readonly ISettingsFieldPause? pause;
    private readonly IStoryFlagWrites? writes;
    private readonly IMapJumps? jumps;
    private readonly GameDataRead gameData;
    private readonly Action<double, bool> setRate;

    // (slot in ecx, rate in xmm1's low half, force in r8b): pointer-sized and double values, as rule 9 asks; the setter
    // reads only ecx, r8b and xmm1's low 32 bits (SettingsFieldPause.InLowHalf). It returns nothing.
    private delegate* unmanaged<nint, double, nint, void> setSpeedRate;

    // (request* in rcx), the request's id in eax: pointer-sized, as rule 9 asks.
    private delegate* unmanaged<nint, nint> fileMapRequest;

    public FieldIdleFrameHook(HookServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        pause = services.FieldPause;
        writes = services.DevMode.IsOn ? services.StoryFlagWrites : null;
        jumps = services.DevMode.IsOn ? services.MapJumps : null;
        gameData = services.GameData;
        setRate = SetRate;
    }

    public string SignatureName => "FldSceneIdleFrame";

    public IReadOnlyList<string> Calls => MapJumps.CallsWith(Setter, jumps);

    public void UseCalls(IReadOnlyDictionary<string, nint> calls)
    {
        ArgumentNullException.ThrowIfNull(calls);
        setSpeedRate = (delegate* unmanaged<nint, double, nint, void>)calls[Setter];
        if (calls.TryGetValue(MapJumps.Signature, out var request))
        {
            fileMapRequest = (delegate* unmanaged<nint, nint>)request;
        }
    }

    public void Observe(nint first, double second)
    {
        if (writes?.Take() is { } change)
        {
            change.Done(Write(change));
        }
        if (jumps?.Take() is { } jump)
        {
            FileMapRequest(jump);
        }
        pause?.FieldFrame(setRate);
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteProcessMemory(nint process, nint address, byte[] buffer, nuint size, out nuint written);

    // Every touched dword is located and read first, so a change the table can't hold writes nothing.
    private bool Write(StoryFlagChange change)
    {
        var planned = new List<(nint Address, int Value)>();
        foreach (var word in StoryFlagWord.Of(change))
        {
            if (gameData.StoryFlagWord(word.Index) is not { } address ||
                ModuleMemoryReader.ReadInt32(address) is not { } old)
            {
                return false;
            }
            planned.Add((address, word.Apply(old)));
        }
        var bytes = new byte[sizeof(int)];
        foreach (var (address, value) in planned)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            if (!WriteProcessMemory(CurrentProcess, address, bytes, (nuint)bytes.Length, out var written) ||
                written != (nuint)bytes.Length)
            {
                return false;
            }
        }
        return true;
    }

    // The one call ADR 0036 allows. The function copies the request before it returns, so it is pinned only for the
    // call; an array, as the hooks' other buffers (rule 10).
    private void FileMapRequest(MapJumpRequest jump)
    {
        if (fileMapRequest == null)
        {
            jump.Dropped("no-function");
            return;
        }
        var request = new byte[MapJumpRequest.Size];
        jump.Fill(request);
        int id;
        fixed (byte* at = request)
        {
            id = (int)fileMapRequest((nint)at);
        }
        jump.Called(id);
    }

    // The rate comes already encoded for xmm1 (SettingsFieldPause.InLowHalf), so it is passed on as it is.
    private void SetRate(double rateInXmm1, bool force)
    {
        if (setSpeedRate != null)
        {
            setSpeedRate(SettingsFieldPause.Slot, rateInXmm1, force ? 1 : 0);
        }
    }
}
