namespace Metaphor.Core.Menus;

/// <summary>A feature that hears a member gain an archetype (#625): an awakening, a class learned at the Akademeia, or
/// New Game Plus's carry-over, which all go through the learn function <c>LearnClass</c>
/// (docs/findings/archetype-learned-slots-and-awakening-static.md). A feature provides one; the hook finds it.</summary>
public interface IArchetypeLearnObserver
{
    /// <summary><paramref name="member"/> (the unit number, 1 the protagonist) gained <paramref name="classId"/>, which
    /// it didn't have; heard before the game stores it, on a game thread.</summary>
    void Learned(int member, int classId);
}
