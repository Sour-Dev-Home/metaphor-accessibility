using Metaphor.Core;

namespace Metaphor.Hooks;

/// <summary>Reads one of the field's singletons (#181): the pointer held at a global the loader locates by a
/// <c>mov reg,[rip+disp32]</c> (7 bytes) in an <c>.ecode</c> function that reads it, which it never hooks or calls. Game
/// build 548ddc95… (Steam build 18330018); the loads are in docs/findings/field-nearby-reads-static.md. Only read,
/// through <see cref="ModuleMemoryReader"/>.</summary>
internal sealed class FieldGlobal : IReadsGlobal
{
    // Set once by the loader before any hook goes live; a pointer-sized field is read and written whole.
    private nint global;

    private FieldGlobal(GlobalSpec spec) => Global = spec;

    /// <summary><c>fldWorld</c> (<c>0x2ee7510</c>), loaded at <c>+0x17</c> of the free-roam navmesh snap.</summary>
    public static FieldGlobal World() => new(new(
        "field world", [GameBuilds.Steam18330018], "FieldNavmeshSnap",
        LoadOffset: 0x17, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the nearby list"));

    /// <summary><c>fldScene_Root</c> (<c>0x2ee7348</c>), loaded at <c>+0xd</c> of a scene-state reader.</summary>
    public static FieldGlobal SceneRoot() => new(new(
        "field scene", [GameBuilds.Steam18330018], "FieldSceneRootRead",
        LoadOffset: 0xd, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the field keys"));

    /// <summary><c>fldDatabase</c> (<c>0x2ee7368</c>), loaded at <c>+0x9</c> of a door-kind check.</summary>
    public static FieldGlobal Database() => new(new(
        "field database", [GameBuilds.Steam18330018], "FieldDatabaseRead",
        LoadOffset: 0x9, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "the map id for where am I"));

    /// <summary><c>fldFollowerLayout</c> (<c>0x2ee73f0</c>), loaded at <c>+0x9</c> of a kind-5 person's follower-row
    /// lookup (#1404; docs/findings/field-follower-layout-names-kind-5-static.md).</summary>
    public static FieldGlobal FollowerLayout() => new(new(
        "field follower layout", [GameBuilds.Steam18330018], "FieldFollowerLayoutRead",
        LoadOffset: 0x9, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "names for follower-table people"));

    /// <summary><c>fldQuestNpcLayout</c> (<c>0x2ee73e8</c>), loaded at <c>+0xe</c> of a kind-1 person's quest-row lookup
    /// (#687; docs/findings/field-quest-npc-layout-names-kind-1-static.md).</summary>
    public static FieldGlobal QuestNpcLayout() => new(new(
        "field quest npc layout", [GameBuilds.Steam18330018], "FieldQuestNpcLayoutRead",
        LoadOffset: 0xe, DisplacementOffset: 3, InstructionLength: 7, TurnsOff: "names for quest-table people"));

    public GlobalSpec Global { get; }

    public void Locate(nint address) => global = address;

    /// <summary>The singleton, or null when the global is unknown, not made yet or unreadable.</summary>
    public nint? Object() =>
        global != 0 && ModuleMemoryReader.ReadPointer(global) is { } instance && instance != 0 ? instance : null;
}
