namespace Metaphor.Features.Field;

/// <summary>What a nearby thing is (#181): the game's unit list it came from, which is its class
/// (docs/raw-sources/field-actors-2026-11-16.md).</summary>
public enum FieldKind
{
    Person,
    Door,
    Chest,
    Enemy,
    /// <summary>A gather point (<c>fldGmcGather</c>), said as an item (#949).</summary>
    Pickup,
    /// <summary>An object (<c>fldGmcObject</c>), said as something to examine (#949).</summary>
    Examinable,
}

/// <summary>The unit manager's lists a field read leaves out unless their setting is on (#1127, #949), read only by
/// <see cref="OptInListsGate"/>.</summary>
[Flags]
public enum OptInLists
{
    None = 0,
    /// <summary>The gather points (<see cref="FieldKind.Pickup"/>, <see cref="FieldFeature.Pickups"/>).</summary>
    Pickups = 1,
    /// <summary>The objects (<see cref="FieldKind.Examinable"/>, <see cref="ExamineFeature.ExamineObjects"/>).</summary>
    Objects = 2,
}

/// <summary>One unit of the field, copied out of the game as plain values on the press that asked for it: no game
/// pointer outlives the read.</summary>
/// <param name="Kind">Its list.</param>
/// <param name="X">Its position, in the game's units: <c>X</c> and <c>Z</c> across the ground, <c>Y</c> up.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its other ground axis.</param>
/// <param name="Name">The name the game gives it, or null when none was read.</param>
/// <param name="Raw">The ids read for it, for the development log only (numbers, no game text).</param>
/// <param name="Id">Its object id on the map for the names table (#687), such as <c>npc-2-17</c>, or null when it has
/// none the mod reads.</param>
/// <param name="Called">The kind a names-table row gives it, or null to go by its list.</param>
/// <param name="Stunned">For an enemy, whether it is stunned (#772): its break byte, which the game's
/// <c>FldEnemyIsBreak</c> returns (docs/findings/enemy-stun-break-and-battle-condition-static.md); false when unread.
/// </param>
/// <param name="AiState">For an enemy, its controller's current AI state index (#649,
/// docs/findings/field-enemy-awareness-static.md); null when unread. Read in every build since #1704.</param>
/// <param name="AiRequested">For an enemy, the AI state index its controller has been asked to change to, while that
/// request is pending; null otherwise, as <paramref name="AiState"/>.</param>
/// <param name="Hp">For an enemy, its current HP (#696): the <c>u32</c> at <c>[enemy+0x34e0]+0xc</c>, which
/// <c>FldEnemyIsDead</c> tests against 0 (docs/findings/field-enemy-strikes-and-notice-static.md, high confidence in
/// code; the strike callouts passed by ear on 2026-11-24); null when unread. Read in every build.</param>
/// <param name="Taken">Whether the game says the thing is used up (#950): a pickup's taken bit, read in memory on
/// 2026-11-29 (docs/findings/field-gather-points-and-taken-state-static.md). A chest is never taken: an opened one keeps
/// its hitbox, so it is <paramref name="Opened"/> instead. The nearby list and the sonar leave a taken unit out.</param>
/// <param name="Sight">For an enemy, its sight zone 1 (#693, <see cref="SightZoneWarning"/>); null when unread. Read
/// in every build since #1704, as <paramref name="AiState"/>.</param>
/// <param name="Opened">For a chest, whether the game says it is opened (#1306): its bit in the treasure bank
/// (<see cref="Metaphor.Core.TreasureBox"/>), seen only while <see cref="ExamineFeature.OpenedChests"/> is on
/// (<see cref="OpenedChestsGate"/>). An opened chest is said as a plain <see cref="NearbyKind.Obstacle"/>.</param>
/// <param name="TalkPrompt">For a person, whether the game's talk prompt is on them (#1168): their byte at
/// <c>+0x3748</c>, which the person's update sets once the prompt is theirs, so only someone the game lets the player
/// talk to, there and then (docs/findings/field-npc-talk-prompt-flag-static.md, static; [NEEDS VERIFICATION] in
/// memory). False when unread.</param>
/// <param name="CheckPrompt">For a person, whether the game prompts the player to check them rather than talk (#949),
/// such as a shop's igniter: their prompt type isn't the talk prompt's (<see cref="Metaphor.Core.NpcPrompt"/>), seen
/// only while <see cref="ExamineFeature.CheckPrompts"/> is on (<see cref="CheckPromptsGate"/>). Said as something to
/// examine. False when unread.</param>
/// <param name="NameKey">For a person or a door, the MD5 of the label the game's own tables name it by (#687,
/// <see cref="Metaphor.Core.FieldNameKeys"/>), 32 upper-case hex digits; said only while its setting is on
/// (<see cref="GameNamesGate"/>). Null when it has none or is unread.</param>
/// <param name="ListenPrompt">For a person, whether the game prompts the player to listen to them, overhearing, rather
/// than talk (#1455, <see cref="Metaphor.Core.NpcPrompt.Listen"/>), seen only while
/// <see cref="ExamineFeature.CheckPrompts"/> is on (<see cref="CheckPromptsGate"/>). Still a person, said with "listen".
/// False when unread.</param>
/// <param name="Door">For a door, the state the game holds for it (#2056), each part null when unread; null for anything
/// else.</param>
/// <param name="Encounter">For an enemy, the <c>u16</c> at <c>+0x3634</c> that <c>FldEnemyIdOf</c> reads as the row of a
/// <c>0x1c</c>-byte table, its <c>+0x8</c> the first enemy id (docs/findings/field-nearby-unit-names-static.md, game
/// build 548ddc95…, Steam build 18330018): <c>Encount.TBL</c>'s row size and layout, so taken as the encounter a strike
/// starts (#2211, docs/findings/field-enemies-static.md); one logged battle agrees, the rest is [NEEDS VERIFICATION].
/// Null when unread or not an enemy.</param>
public sealed record FieldUnit(
    FieldKind Kind, float X, float Y, float Z, string? Name = null, string Raw = "", string? Id = null,
    NearbyKind? Called = null, bool Stunned = false, int? AiState = null, int? AiRequested = null, int? Hp = null,
    bool Taken = false, Metaphor.Core.EnemySight? Sight = null, bool Opened = false, bool TalkPrompt = false,
    bool CheckPrompt = false, string? NameKey = null, bool ListenPrompt = false,
    Metaphor.Core.DoorState? Door = null, int? Encounter = null)
{
    /// <summary>What a person is called with their prompt (#1455): "Igniter Shopper, listen" for one to listen to,
    /// else their name or kind word.</summary>
    public string Spoken => (Name ?? Nearby.KindWord(Says)) + (ListenPrompt && Says == NearbyKind.Person ? ", listen" : "");

    /// <summary>The kind it is spoken and sorted as: a plain object once opened (#1306), else the names table's, else
    /// something to examine for a person to check (#949), or its list's.</summary>
    public NearbyKind Says => Opened ? NearbyKind.Obstacle
        : Called ?? (CheckPrompt ? NearbyKind.Examine : Nearby.KindOf(Kind));
}

/// <summary>What the nearby list calls a thing (#687): its list's kind, or a finer one a names-table row gives.</summary>
public enum NearbyKind
{
    Person,
    Door,
    Exit,
    Chest,
    Item,
    Enemy,
    Examine,
    /// <summary>A thing there is nothing to do with but walk around, such as an opened chest (#1306).</summary>
    Obstacle,
}

/// <summary>The field around the player on one press (#181), as plain values.</summary>
/// <param name="X">The player's position, as <see cref="FieldUnit"/>'s.</param>
/// <param name="Y">The player's height.</param>
/// <param name="Z">The player's other ground axis.</param>
/// <param name="Heading">The way the player faces, in radians counter-clockwise from above, so left is +π/2, measured
/// as <c>atan2(x, z)</c> of a direction (docs/findings/field-position-facing-map-static.md).</param>
/// <param name="Units">The units of the lists read.</param>
/// <param name="DoorReachValue">The field database's value that picks the doors' reach (1 or 2: 150, else 300), or null
/// when it wasn't read.</param>
/// <param name="MapId">The map's id, or null when it wasn't read.</param>
/// <param name="CameraHeading">As <see cref="FieldPose.CameraHeading"/>; the nearby list's directions are from it
/// (#686).</param>
/// <param name="CameraPitch">As <see cref="FieldPose.CameraPitch"/>.</param>
/// <param name="WholeArea">Whether the units are the whole area's (<see cref="IFieldReads.ReadArea"/>, #2526) rather than
/// those within <see cref="Nearby.MaxRadius"/>.</param>
public sealed record FieldView(
    float X, float Y, float Z, double Heading, IReadOnlyList<FieldUnit> Units, int? DoorReachValue = null,
    int? MapId = null, double? CameraHeading = null, double? CameraPitch = null,
    bool WholeArea = false)
{
    /// <summary>Where the player stands and faces, and the camera, as a pose.</summary>
    public FieldPose Pose => new(X, Y, Z, Heading, CameraHeading, CameraPitch);
}

/// <summary>Where the player stands and faces, as <see cref="FieldView"/>'s: a value, so the beacon (#183) reads it on
/// every poll without allocating.</summary>
/// <param name="X">The player's position.</param>
/// <param name="Y">The player's height.</param>
/// <param name="Z">The player's other ground axis.</param>
/// <param name="Heading">The way the player faces, as <see cref="FieldView.Heading"/>.</param>
/// <param name="CameraHeading">The way the field camera looks across the ground (from its eye to its look-at point),
/// measured as <paramref name="Heading"/>, or null when it can't be read
/// (docs/raw-sources/field-position-camera-session6-2026-11-17.md).</param>
/// <param name="CameraPitch">How far the camera looks up from level, in radians, negative looking down: the angle of its
/// look-at point above its eye (#828), or null when it can't be read. Moving the camera up and down moves only the eye's
/// height (same source).</param>
public readonly record struct FieldPose(
    float X, float Y, float Z, double Heading, double? CameraHeading = null, double? CameraPitch = null);

/// <summary>What the field controls read from the game, on the thread that called them.</summary>
public interface IFieldReads
{
    /// <summary>Whether the player roams the field freely: no menu, no dialogue, the field's idle scene.</summary>
    bool InFreeRoam();

    /// <summary>Whether the player's input-lock word is non-zero (#702); false when it can't be read. Only
    /// <see cref="InputLockGate"/> calls it, and only while <see cref="FieldFeature.LockPause"/> is on.</summary>
    bool InputLocked() => false;

    /// <summary><see cref="InputLocked"/>, or null when the lock word couldn't be read: for a caller that must not take
    /// an unread lock for an open one (#2055).</summary>
    bool? InputLockState() => InputLocked();

    /// <summary>The field around the player, or null when it can't be read; the <see cref="OptInLists"/> are left out
    /// (#1127).</summary>
    FieldView? Read();

    /// <summary>As <see cref="Read"/>, with every unit of the map's lists however far (<see cref="FieldView.WholeArea"/>,
    /// #2526): <see cref="Read"/> stops at <see cref="Nearby.MaxRadius"/>, 60 steps, which left far doors and chests out
    /// of the area overview. It names every person of a town, so it is for a key press or once per map, not for a poll.
    /// </summary>
    FieldView? ReadArea() => Read();

    /// <summary>The units of <paramref name="lists"/> (pickups #949, #950; objects #949) around
    /// <paramref name="around"/>, a view <see cref="Read"/> returned, in the order of the flags. Only
    /// <see cref="OptInListsGate"/> calls it, and only for the lists whose setting is on, so with a setting off none of
    /// its list's memory is read (#1127). The one exception is dev mode's <see cref="WorldModelCompare"/> (#1869),
    /// which reads both lists once a map has settled.</summary>
    IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => [];

    /// <summary>The map's id, or null when it can't be read.</summary>
    int? MapId();

    /// <summary>The player's position and facing alone, or null when they can't be read; allocates nothing.</summary>
    FieldPose? ReadPose();

    /// <summary>The player's input-lock count and action flags as text for the log (#702's probe), or null when
    /// they can't be read or without dev mode.</summary>
    string? PlayerLocks() => null;
}
