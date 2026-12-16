using Metaphor.Core.Menus;

namespace Metaphor.Hooks;

/// <summary>Whether the area map is open (#2025): the field's scene is of class <see cref="Scene"/> from the map's
/// opening until it closes, on game build 548ddc95… (Steam build 18330018)
/// (docs/findings/area-map-is-field-scene-large-map.md). Read only, through <see cref="FieldSceneClass"/>.</summary>
internal sealed class AreaMapMemory(FieldSceneClass scene) : IAreaMap
{
    /// <summary>The field scene the map is open in.</summary>
    public const string Scene = "fldScene_LargeMap@fld@app";

    public bool Open() => scene.Is(Scene);
}
