using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field's walking: auto-walk, the map cursor and its options, scan by direction, and the route
/// planner's testing options (#2185), each with its own on/off key in the settings file. Split from
/// <see cref="FieldFeature"/> to keep that file short, as <see cref="ExamineFeature"/> was; the keys, their order and
/// their defaults are unchanged. A new walking setting goes here.</summary>
public enum WalkFeature
{
    /// <summary>Routes over the gaps between areas to stairs or a drop into the target's area (#1580).</summary>
    [SettingKey("field", "routeGapBridges", "Routes to a ledge past other areas", Testing = true, Order = 2147,
        Description = "When the guidance beep's target is on a ledge or floor reached only by stairs or a drop the " +
        "walking map leaves out, and you're in an area further away, the route leads on through the areas between " +
        "and down or up to it, instead of saying there's no path and pointing straight.")]
    RouteGapBridges,

    /// <summary>Routes over the game's own spots that cross a break in the floor (#2054), and over a narrow hole in it
    /// (#1580).</summary>
    [SettingKey("field", "routeCrossings", "Routes across breaks in the floor", Order = 2148,
        Description = "When a break in a dungeon's floor is the only thing between you and the guidance beep's target, " +
        "the route leads to the spot where the game lets you cross. There the mod says \"" + Beacon.CrossingText +
        "\", or that it's a jump up or down, the beep plays from the other side, and guidance carries on once you're over. If the break is only a narrow " +
        "gap in level floor, the beep leads straight on over it, with nothing to press.")]
    RouteCrossings,

    /// <summary>With <see cref="RouteCrossings"/>, routes climb the game's ladders between their two ends (#2224).
    /// </summary>
    [SettingKey("field", "routeLadders", "Routes up and down ladders", Testing = true, Order = 2148,
        Description = "When a ladder is the way to the guidance beep's target, such as between the warship's decks, " +
        "the route leads to its end, as it does across a break in the floor. There the mod says \"" + Beacon.LadderText +
        "\", the beep plays from the other end, and guidance carries on once you're there. A ladder the story has shut " +
        "isn't used.")]
    RouteLadders,

    /// <summary>With <see cref="RouteCrossings"/>, routes go through the walk-in stairs and warps that move the player
    /// within a map, each with one back (#2438, <see cref="Metaphor.Core.Navigation.FieldLinks.Moves"/>).</summary>
    [SettingKey("field", "routeMoves", "Routes through stairs that move you", Testing = true, Order = 2148,
        Description = "When stairs or a warp that move you elsewhere on the same map are the way to the guidance " +
        "beep's target, as on the optional side dungeons' floors, the route leads into them, as it does across a " +
        "break in the floor. There the mod says \"" + Beacon.MoveText + "\", and the beep plays from where you come " +
        "out. Only stairs and warps with a way back are used.")]
    RouteMoves,

    /// <summary>Routes round the boxes and props the walking map leaves walkable (#2189).</summary>
    [SettingKey("field", "routeAroundProps", "Routes round boxes", Testing = true, Order = 2149,
        Description = "Routes and auto-walk go round the boxes, crates and other props standing in dungeons, which " +
        "the game's walking map leaves out, keeping clear of them. When that finds no way, the route goes over the " +
        "map alone, as before.")]
    RouteAroundProps,

    /// <summary>Routes round spots that blocked bumps showed are blocked (#2198).</summary>
    [SettingKey("field", "routeAroundBumps", "Routes round spots you bumped", Testing = true, Order = 2150,
        Description = "For testing the mod only: when testing, the mod writes down where you bump into something the " +
        "walking map and the box list miss. A spot you bump into from two directions at least 60 degrees apart is " +
        "then kept clear of by routes and auto-walk, as boxes are. Needs `routeAroundProps` on. Delete, or RB with A on " +
        "the pad, clears the spots near you and says how many.")]
    RouteAroundBumps,

    /// <summary>Routes that keep a step back from ledges (#2218).</summary>
    [SettingKey("field", "routeAroundLedges", "Routes keep off ledges", Testing = true, Order = 2151,
        Description = "Routes and auto-walk keep a step back from the edges of ledges you could fall off, instead of " +
        "running along their lip. The game's own drops and jumps the route needs are still taken, and a narrow path " +
        "with no wider way, or a route much longer off the edge, goes as before.")]
    RouteAroundLedges,

    /// <summary>The beacon's beep on the farthest corner of its route a straight walk reaches (#2457).</summary>
    [SettingKey("field", "beaconStraightAim", "Beep as far as you can walk straight", Testing = true, Order = 2151,
        Description = "The guidance beep plays from the farthest point along its route you can walk to in a straight " +
        "line: across open ground the place itself, and where the way bends, the bend. Leaving the route while you " +
        "still get closer doesn't pull the beep back to it. One sound throughout; where it plays is the only signal.")]
    BeaconStraightAim,

    /// <summary>A blocked bump while guided marks the spot ahead blocked for the area visit (#2462).</summary>
    [SettingKey("field", "routeAroundStuck", "Routes round where you got stuck", Testing = true, Order = 2152,
        Description = "While the guidance beep guides, pushing into something the walking map misses, so the blocked " +
        "bump plays, marks the spot just ahead as blocked until you leave the area, and the route goes round it. " +
        "Pushing into a wall the map knows marks nothing.")]
    RouteAroundStuck,

    /// <summary>Scan by direction: RB and the right stick, or the scan key (#701).</summary>
    [SettingKey("field", "stickScan", "Scan by direction", Order = 2220, Description = "Hold RB " +
        "and push the right stick: the nearest thing that way is said, such as \"Left: Chest, 3 steps left\", and " +
        "the camera stays still. U says the nearest thing ahead, left, right and behind, only the ways that have " +
        "something, or \"Nothing around\" when none has.")]
    StickScan,

    /// <summary>Auto-walk toward the guidance beep (#184).</summary>
    [SettingKey("field", "autoWalk", "Auto-walk", Order = 2230, Description = "H, or LB " +
        "with Y on the pad, walks you to the thing picked on the nearby list (else what the beep guides to, else the " +
        "objective) with the beep, pushing the left stick; the right stick turns the camera. A button, key or left " +
        "stick stops it, as do arriving, a line, a menu, a battle or a new area. No pad: needs `keyboardWalk`.")]
    AutoWalk,

    /// <summary>Auto-walk along the guidance route's corners, recovering when stuck (#2143).</summary>
    [SettingKey("field", "autoWalkRoute", "Auto-walk follows the route", Testing = true, Order = 2232,
        Description = "Auto-walk steers along the guidance route, turning at each corner instead of cutting toward " +
        "the next one. When it stops making progress, such as against something the walking map leaves out, it " +
        "backs off, steps aside and plans the route around the spot, three tries before it says \"Auto-walk " +
        "stuck\". Off, or with no route, it heads where the beep points.")]
    AutoWalkRoute,

    /// <summary>Auto-walk with no controller sending the game's movement keys (#1502).</summary>
    [SettingKey("field", "keyboardWalk", "Auto-walk by keyboard", Order = 2235, Description = "With " +
        "no controller connected, auto-walk presses the game's movement keys for you (W, A, S and D unless " +
        "`field.moveUpKey`, `moveLeftKey`, `moveDownKey` and `moveRightKey` name others), one or two at a time " +
        "toward the beep; a movement key you hold wins. Off, auto-walk with no controller says \"Auto-walk needs a " +
        "controller\".")]
    KeyboardWalk,

    /// <summary>The map cursor with bookmarks (#877): a cursor the player moves over the map to hear what is where.
    /// </summary>
    [SettingKey("field", "mapCursor", "Map cursor", Order = 2240, Description = "Hold V and use " +
        "the arrow keys, or hold LB and push the right stick, to move a cursor over the map 5 steps at a time: it " +
        "says what is there, open floor or wall, and how far and which way it is from you. Let go and it is back on " +
        "you. While it is out, B (LB with R3) bookmarks the spot for this map, K and J (LB with D-pad Right and Left) " +
        "jump to this map's bookmarks, and Y (LB with D-pad Down) guides you there with the beep.")]
    MapCursor,

    /// <summary>The map cursor moves on the map's compass axes, not the camera's (#1028).</summary>
    [SettingKey("field", "cursorNorthUp", "Map cursor north up", Testing = true, Order = 2290, Description = "The " +
        "map cursor's arrow keys move it north, west, south and east whatever the camera does, and it says which " +
        "way it is from you as a compass point.")]
    CursorNorthUp,

    /// <summary>The sonar and the wall tones heard from the map cursor (#1028).</summary>
    [SettingKey("field", "cursorListener", "Hear from the map cursor", Testing = true, Order = 2300, Description =
        "While the map cursor is out, the sonar and the wall tones sound as if you stood where it is.")]
    CursorListener,

    /// <summary>Walls stop the map cursor (#1028).</summary>
    [SettingKey("field", "cursorWalls", "Walls stop the map cursor", Testing = true, Order = 2310, Description = "A " +
        "map cursor move stops just short of a wall on the walking map and says Wall first.")]
    CursorWalls,

    /// <summary>Auto-walk to the map cursor (#1028).</summary>
    [SettingKey("field", "cursorWalk", "Auto-walk to the map cursor", Testing = true, Order = 2320, Description =
        "While the map cursor is out, the auto-walk key H (or the auto-walk chord) starts the guidance beep toward " +
        "the cursor and walks you there. Needs auto-walk on, and with no controller `keyboardWalk` too.")]
    CursorWalk,

    /// <summary>The dev-mode map jump (#2055, ADR 0036, <see cref="MapJumpControl"/>): off even in a session that turns
    /// the testing features on, so only someone who means to use it has it.</summary>
    [SettingKey("field", "mapJump", "Map jump", Testing = true, OnlyByHand = true, Order = 2495, Description = "For " +
        "testing the mod only: it does nothing in a player's install, even when on.")]
    MapJump,
}
