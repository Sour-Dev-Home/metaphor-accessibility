namespace Metaphor.Hooks;

/// <summary>Whether the field's current scene, <c>[[[fldScene_Root]+0x10]+0x10]</c>, is of a class, on game build
/// 548ddc95… (Steam build 18330018) (docs/findings/royal-virtues-screen-is-field-scene-4-static.md). Nothing is hooked,
/// called or written; every read goes through <see cref="ModuleMemoryReader"/>. The scene's class is read from its type
/// information once per vtable (<see cref="ClassNames"/>), so a read each input frame costs a few pointer reads.
/// </summary>
internal sealed class FieldSceneClass(FieldGlobal sceneRoot)
{
    private const int SceneHolder = 0x10;
    private const int CurrentScene = 0x10;

    private readonly ClassNames classes = new();

    /// <summary>Whether the scene now is of class <paramref name="name"/>; false when any read fails.</summary>
    public bool Is(string name) =>
        sceneRoot.Object() is { } root &&
        ModuleMemoryReader.ReadPointer(root + SceneHolder) is { } holder && holder != 0 &&
        ModuleMemoryReader.ReadPointer(holder + CurrentScene) is { } scene && scene != 0 &&
        string.Equals(classes.Of(scene), name, StringComparison.Ordinal);
}
