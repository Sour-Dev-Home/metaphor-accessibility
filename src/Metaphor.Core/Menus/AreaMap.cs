namespace Metaphor.Core.Menus;

/// <summary>Reads whether the field's large map, such as a town's area map, is open (#2025).</summary>
public interface IAreaMap
{
    /// <summary>Whether the map opened from the field is up; false when it isn't or the read failed.</summary>
    bool Open();
}
