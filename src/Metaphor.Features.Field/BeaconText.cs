using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>What <see cref="Beacon"/> says apart from its targets' names (#690, #1581, #2021, #2054): the lines for a
/// route that isn't whole, for the spots that cross a break in the floor, and for guidance ending by itself. The
/// constants of the same names on <see cref="Beacon"/> forward here.</summary>
internal static class BeaconText
{
    /// <summary>What is said, once per start, when a route was asked for and none found (#690).</summary>
    public const string NoPathText = "No path found, pointing straight";

    /// <summary>What is said, once per start, when no route reaches the target but one leads part of the way (#2021:
    /// map 143's walkable cells break between the player and the marker); <see cref="NearestText"/> follows at its end.
    /// </summary>
    public const string PartWayText = "No full path found, guiding part of the way";

    /// <summary>What is said, before the target's name, once the player is as near as the walkable cells go to a target
    /// past them (#1871: an inn's door, its marker inside); the beep goes on.</summary>
    public const string NearestText = "Nearest walkable point to ";

    /// <summary>What is said on coming to one of the game's own spots that cross a break in the floor (#2054): the beep
    /// then plays from the landing, and the game's press that talks to a person uses the spot once the player faces
    /// that way (docs/findings/field-action-spots-join-areas-static.md) [NEEDS VERIFICATION by ear].</summary>
    public const string CrossingText = "Crossing here. Face the beep and interact to go across";

    /// <summary><see cref="CrossingText"/> at a spot whose action is a jump up (#2102, <see cref="CrossingKind.JumpUp"/>).
    /// </summary>
    public const string JumpUpText = "Jump up here. Face the beep and interact";

    /// <summary><see cref="CrossingText"/> at a spot whose action is a jump down.</summary>
    public const string JumpDownText = "Jump down here. Face the beep and interact";

    /// <summary><see cref="CrossingText"/> at a spot that jumps the player by itself once they are in it (#2387,
    /// <see cref="CrossingKind.AutoJump"/>): no press, no facing (docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md).
    /// The route reaches the spot only inside its volume, so the line comes as the jump starts: it says what happened and
    /// what to do next [NEEDS VERIFICATION by ear].</summary>
    public const string AutoJumpText = "Jumping. Walk on toward the beep";

    /// <summary><see cref="CrossingText"/> at a ladder's end (#2224, <see cref="CrossingKind.Ladder"/>): the press there
    /// climbs it (docs/findings/ladders-join-the-warship-decks-static.md) [NEEDS VERIFICATION by ear].</summary>
    public const string LadderText = "Take the ladder here. Face the beep and interact";

    /// <summary><see cref="CrossingText"/> at a walk-in volume that moves the player within the map (#2438,
    /// <see cref="CrossingKind.Move"/>): no press, as <see cref="AutoJumpText"/>; the line comes as the player walks in
    /// (docs/findings/optional-side-dungeons-static.md) [NEEDS VERIFICATION by ear].</summary>
    public const string MoveText = "Going through. Walk on toward the beep";

    /// <summary>What is said at a crossing's spot, by what using it does.</summary>
    public static string TextFor(CrossingKind kind) => kind switch
    {
        CrossingKind.JumpUp => JumpUpText,
        CrossingKind.JumpDown => JumpDownText,
        CrossingKind.AutoJump => AutoJumpText,
        CrossingKind.Ladder => LadderText,
        CrossingKind.Move => MoveText,
        _ => CrossingText,
    };

    /// <summary>What is said when guidance ends by itself after a scene or on another map (#1581).</summary>
    public const string OffText = "Guidance off";
}
