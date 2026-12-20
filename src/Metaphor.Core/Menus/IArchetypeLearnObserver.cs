namespace Metaphor.Core.Menus;

/// <summary>A feature that hears a member gain an archetype (#625): the script function <c>AcquireClass</c>, a bond's
/// rank-up or the royal catch-up, which all go through the learn function <c>LearnClass</c>, the last two once per
/// member in one loop; and the story's awakenings, through the script function <c>FldPresetCharaArchitype</c>
/// (docs/findings/archetype-gain-paths-static.md). A feature provides one; the hooks find it.</summary>
public interface IArchetypeLearnObserver
{
    /// <summary><paramref name="member"/> (the unit number, 1 the protagonist) gained <paramref name="classId"/>, which
    /// it didn't have; heard on a game thread, before the game stores it (<c>LearnClass</c>) or just after
    /// (<c>FldPresetCharaArchitype</c>).</summary>
    void Learned(int member, int classId);
}
