namespace Metaphor.Core.Menus;

/// <summary>A feature that hears a member gain an archetype (#625): the script function <c>AcquireClass</c>, a bond's
/// rank-up or the royal catch-up, which all go through the learn function <c>LearnClass</c>; the last two call it once
/// per member in one loop (docs/findings/archetype-gain-paths-static.md). A feature provides one; the hook finds it.
/// </summary>
public interface IArchetypeLearnObserver
{
    /// <summary><paramref name="member"/> (the unit number, 1 the protagonist) gained <paramref name="classId"/>, which
    /// it didn't have; heard before the game stores it, on a game thread.</summary>
    void Learned(int member, int classId);
}
