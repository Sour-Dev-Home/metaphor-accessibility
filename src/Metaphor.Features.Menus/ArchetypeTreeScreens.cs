using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus;

/// <summary>The Archetype Tree's own choice and the screens of its visit, for <see cref="ArchetypeTreeFocus"/>.</summary>
internal static class ArchetypeTreeScreens
{
    // The tree's own choice, which tells no cursor (docs/findings/archetype-tree-scene-and-choice-static.md).
    private const string TreeClass = "AcademiaClassSelectChoice@ope@ui@app";
    internal static readonly ScreenEvent OnTheTree = new(ScreenChange.FocusMoved, null, TreeClass, 0, null);

    // The screens of the tree's visit: the pick, and the details and class change it opens
    // (docs/findings/follower-and-archetype-tree-screen-classes-static.md). The tree's own fetches come while one of
    // them is the last screen told.
    internal static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        ArchetypeTreeFocus.CharacterPick.ScreenClass,
        TreeClass,
        CursorScreens.AcademiaDetailsClass,
        "AcademiaClassDetailLearnChoice@ope@ui@app",
        ArchetypeChangeFocus.Screen.ScreenClass,
    };

}
