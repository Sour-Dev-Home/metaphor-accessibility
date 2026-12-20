# Fit the objective markers

"Guide me to the objective" (`O`, #652) places each marker from the map's own minimap record, read from the player's
`base.cpk`; no fit is needed. This page covers the one live check, an override for a field whose record turns out
wrong, a hand-written waypoint for an objective with no marker, and the Debug trail of where you went. The overrides
and waypoints are two JSON files under `data/objectives/`. The conversion, `x = Ox − s × px`, `z = Oz − s × py`, is in
[the minimap finding](../../findings/minimap-data-converts-map-points-to-world.md); the markers are in
[the icon-points finding](../../findings/objective-map-icon-points-static.md).

## 1. Confirm a marker live

1. Deploy the mod and start a session ([run a game session](run-a-game-session.md)); it turns the testing
   setting `objectiveGuidance` on.
2. Load a save on map 1 (`f_0001_001`) whose current objective is row 11, the shared exit marker at point
   `(1045, 295)`. Its record (`18807, 21899, 18`) puts it at world `(−3, 16589)`.
3. Walk onto the marker and press `L`. The message log gets a line like:

   ```text
   objective place map=1 field=f_0001_001 player=(-3,24,16589) row=11 flag=0x1177 conversion=minimap:1(18807,21899,18) waypoints=0 variants=0 points=(1045,295 k=4 i=11) ... world=(1045,295)->(-3,16589)r=4
   ```

   `world=` gives each of the row's markers as `(point)->(world x, z)` and `r=`, its distance to the nearest walkable
   cell (`?` while the walk graph loads, `far` past 32 cells). `conversion=` names the record, `override` for a field in
   `map-to-world.json`, `none` for a map with no record, `loading` while the tables are read. Press `O` too: its
   `objective key` line is the same record.
4. It passes when `player`'s `x` and `z` are within a few metres (about 100 units) of the marker's world point. A map
   whose floors have different records says `floors=<n>differ` after the record: the floor is picked by the player's
   height `[NEEDS VERIFICATION]`, so note the `player` `y` on those (maps 14, 15 and 114).

## 2. Override a field that's wrong

When a field's markers land off by more than a few metres, fit it by hand from two stops on markers of that field, as
far apart as you can, with the markers' `(x, y)` and your `player` `x` and `z`:

- `scaleX = (worldX2 - worldX1) / (x2 - x1)` and `originX = worldX1 - scaleX × x1`;
- `scaleZ = (worldZ2 - worldZ1) / (y2 - y1)` and `originZ = worldZ1 - scaleZ × y1`.

Check a third stop lands within about 100 units, then add the field to `data/objectives/map-to-world.json`, which wins
over the record:

```json
{
  "maps": [
    { "field": "f_0001_001", "originX": 18807, "originZ": 21899, "scaleX": -18, "scaleZ": -18 }
  ]
}
```

That row is map 1's record in this file's terms (`world = origin + scale × point`). A scale can't be 0. If the third
stop is still off, the map is turned or its axes swap, which this file can't say: report it.

## 3. Add a waypoint where there is no marker

For a row with no marker on a field (chapter 1's are a checklist in
[the gaps finding](../../findings/objective-guidance-gaps-chapter-1-static.md)), stand where the player should go in a
dev session and press `F9` (`field.recordWaypointKey`, dev mode only; without it the key goes to the game). It says
"Waypoint logged" and writes a line to the report log and the message log, like this one with made-up numbers:

```text
waypoint map=1 field=f_0001_001 row=1 flag=0x1166 dungeonFlags=none player=(120.5,7,-340.2) entry={ "field": "f_0001_001", "row": 1, "x": 120.5, "z": -340.2 }
```

Paste what follows `entry=` into `data/objectives/waypoints.json`. With no objective row, field or position it says
"No waypoint logged" and ends `entry=none`. `dungeonFlags` are the top set flags of the dungeon mission table
(`DungeonMissionFlags`): two spots with the same `row` and different `dungeonFlags` are two steps of one objective.

When walking onto a trigger starts a scene before you can press `F9`, look for the scene's `waypoint-candidate` line in
the same two logs. Dev mode writes one, silently, whenever an event scene's `message/event/<scene>.msg` compiles,
from the last spot you stood in free roam before it:

```text
waypoint-candidate why=scene scene=e01_004_001 age=120 map=1 field=f_0001_001 row=1 flag=0x1166 dungeonFlags=none player=(120.5,7,-340.2) entry={ "field": "f_0001_001", "row": 1, "x": 120.5, "z": -340.2 }
```

`age` is how many milliseconds before the compile that spot was read (`?` with none yet); a large one means you
weren't in free roam just before, so check the spot before pasting its entry. The compile isn't specific
([the event-start finding](../../findings/event-start-and-voice-end-signals.md)): a save load or a skipped movie
compiles one too, and a scene with no `.msg` of its own gives none, so press `F9` where you can.

Without `F9`, take the `field`, `row` and `player` `x` and `z` (and `y` for a route over floors)
of an `L` record:

```json
{
  "waypoints": [
    { "field": "f_0001_001", "row": 1, "x": -2269.4, "z": 8609.8 }
  ]
}
```

A waypoint may also give `y`, the `player` height, so `O` aims for that floor and a route knows which floor a point
is on, and `build`, the game build it was logged on (`"548ddc95"`, lower-case hex); every shipped waypoint names its
build. `O` guides to the nearest marker, or to a route's next waypoint (below), for the row. The field tests check
both files' schema (`ObjectiveDataTests`), and the dev log names a file the mod left out. A draft (below) that breaks
the schema is left out on its own, named in the dev log, so the rest still guide; the field tests still fail on it
(#2354).

A waypoint mined from the game's data rather than walked is marked `"draft": true` (#1097), and may cover a run of
rows with `lastRow` (a shop's way out is the same at every row). A draft guides like any waypoint, but a hand-placed
waypoint on the same field and row replaces it, the game's marker for the row wins over it, and the travel map's
look-ahead ignores it. To confirm one, walk it as its finding says
([draft waypoints](../../findings/objective-draft-waypoints-chapter-1-static.md)), then drop `"draft"`, or record the
right spot with `F9` for that row.

### Lead along a route

The open waypoints of one row on one field are a route, in the file's order: `O` leads to the point after the last
one the player reached (within 300 units across the ground and, with a `y`, 200 up or down), not to the nearest, so a
climb leads stair by stair (#1582). Reaching a later point skips the ones before; walking back onto an earlier one
leads on from there. Log the route with `F9` at each turn, in walking order, and leave out side trips. The fort
(`f_0150_002`, row 5) has two routes split by the door's scene: up the stairs to the door while `0x3c0f` is the top
flag, then from past the door to the objective once `0x3c10` is set.

### Lead through rooms no ground joins

Where the game moves the player between rooms of one map, as in the inn (`f_0011_001`), being near a point says nothing
about the room. So a waypoint may name the part of the map it serves, `"within": [least x, least z, greatest x,
greatest z]`, and is open only while the player is there (#2109). Give every room its own waypoint: the way on from it,
and last in the file the objective itself. `O` leads to the point of the player's room and, when the player gets to
another, on to that room's. A way on is walked through, so nothing is said there; only the last is reached. Put a way on
a little beyond the door or volume, in line with it, and the objective more than 150 units from where the player lands.

### Gate a target by the story's step

One row can need several targets on one map, one per step: on the burning fort (`f_0150_002`, row 5) the game's door
marker, then the route up the stairs after dungeon flag `0x3c0f`, then the route past the door after `0x3c10`
(#1582). So a waypoint may carry
`after` (guide to it once that flag is set) and `before` (until that flag is set), and an optional `markers` list gates
the game's own markers for a field and row the same way:

```json
{
  "waypoints": [
    { "field": "f_0150_002", "row": 5, "x": 1198.1, "y": 0, "z": 9910.4, "after": "0x3c0f", "before": "0x3c10", "build": "548ddc95" }
  ],
  "markers": [
    { "field": "f_0150_002", "row": 5, "before": "0x3c0f" }
  ]
}
```

Each flag is a dungeon mission flag as a hex string, `"0x3c0c"` to `"0x3c98"`: copy it from the `dungeonFlags` of the
`F9` or `L` line at that step, where the new top flag is the step's. Or it is one of two calendar flags: `"0x1c2a"`, on at
night, and `"0x914"`, on while the runner's activities pass the time (#2111). `after` and `before` must differ, and a marker
gate needs one of them, or `"off": true` alone, which leaves the row's markers on that field out whatever the flags: for
a marker far off the walkable ground, such as row 23's building icon on `f_0001_003`, so the field's waypoint (even a
draft) guides instead (#1871). A flag that can't be read leaves its target open. The open waypoints form the route above,
and the nearest of its next point and the open markers leads. Leave out a spot the player can skip: the
fort's fire-scene spot (`457.8, 5418`, also `after 0x3c0f`) was nearer than the stairs door, so `O` kept guiding to it
after the fight there, which can be skipped; it was dropped (#1698, by-ear run of 2026-12-05). The shipped
points were logged with `F9` in a by-ear session on game build `548ddc955c176867…` (Steam 18330018, 2026-12-04, #1582):
`f_0011_007` row 3 on the "Join the queue" spot, and the fort's stairs door, since replaced by the fort's two routes
logged on the same build on 2026-12-08 (with the campfire on `f_0150_006` row 5: that run's Debug log reads row 5 from arriving on the field until the
campfire's scene, then row 6; one run only, so `[NEEDS VERIFICATION]` by ear,
and the spot before `f_0151_001`'s exit, row 7, since replaced by the exit's own volume, #2049). The `f_0150_004` row 1 point is the last route
position before that road's scene, not yet checked to be on the trigger's side `[NEEDS VERIFICATION]`.

### Say which menu advances a row

A row that advances through a menu action, not a place, such as row 7 on the rest area (`f_3020_001`, whose safe-room
menu opens on arrival), has no target for `O` to lead to. List it in `waypoints.json`'s optional `menus` and `O` says
"Use the rest menu" there, with the Objective story triggers setting on (#1863):

```json
{ "menus": [ { "field": "f_3020_001", "row": 7, "menu": "rest", "build": "548ddc95" } ] }
```

`menu` is the menu's name in lower-case letters and spaces, at most 32 characters. A marker or waypoint for the row wins.

### Say that the time is free

On some rows the game names no place and days pass as the player likes, such as row 19 in the capital. List each field
of such a row in the optional `free`, and `O` says "Your time is free; no set place to go" there and leads nowhere, not
even by a draft (#2111):

```json
{ "free": [ { "field": "f_0030_001", "row": 27, "after": "0x914", "build": "548ddc95" } ] }
```

`after` is optional; with it the row is free only while that flag reads on. A game marker or a hand-placed waypoint for
the row wins. List a row only when the scripts show that nothing in the field ends it
([how that was read](../../findings/objective-free-days-and-night-static.md)): a row with no target that isn't listed
is a gap, and `O` says so.

## 4. Read the trail of where you went

Dev mode also keeps `trail.txt` beside `message-log.txt` in the mod's folder, to map other areas, secrets and items
later. Each run adds to it, after a `"why":"start"` line. It is one JSON object a line:

```json
{"ms":5123456,"why":"move","map":1,"field":"f_0001_001","row":1,"flag":"0x1166","dungeonFlags":"0x3c98,0x3c10","x":120.5,"y":7,"z":-340.2}
```

- `why` is `move` after you walk more than `limits.field.trailSteps` steps (3 by default, 1 to 50; a step is 100 game
  units) from the last line's spot in free roam, `map` on the first spot of a new map, and for each interaction the mod
  sees: `reach` (a door, chest, person or thing to examine said in reach, named in `what`), `item` (the item-get
  window: a chest's, a scripted event's or a won battle's items), `f9`, and `scene` (the scene in `what`).
- An interaction's line is at the last free-roam spot, with `age`: the milliseconds from reading that spot to the
  interaction.
- `ms` is the system's uptime clock, so lines from one run sort in order; `null` is a value the mod couldn't read.

Playthrough events (#1586) are lines of their own, with details in a `data` object of text values:

| `why` | When | `what` and `data` |
|---|---|---|
| `map` | the first spot on a new map | `from`: the map left; `exit`: its last spot, `x,y,z` |
| `flags` | the objective's row, flag or dungeon flags changed, seen at the next free-roam spot | `fromRow`, `fromFlag`, `fromDungeonFlags` |
| `pickup` | an item name in the item-get banner, the notice on or off | the item; `from`: `field` or `window` |
| `battle` | a battle's start wipe | `ambush` or `not-ambush`; `wipe`: its animation |
| `enemies` | a battle's first enemy list | `count`; `rows`: each `Enemy.TBL` row, `?` unread |
| `results` | the results screen | `exp`, `archetypeExp`, `money`, `mag`, `items` |
| `talk` | a speaker's line, once a minute each | the speaker; a typed name is `<name>` |
| `f7` | F7, the "interesting" mark: a secret or side path; says "Marked as interesting, no recording", as only F8 saves one | |
| `f8` | F8's problem mark | its number |
| `place` | the travel map's pin moves onto a place (#1593) | `region`, `place`: the place's region and point id |

With the probes' opt-in (`-OptIn playthrough-probes`, #1598, dev mode only), the trail also has:

| `why` | When | `what` and `data` |
|---|---|---|
| `story` | a scene start (`what`: the scene) or a map change (`map`) | `set`, `cleared`: each story flag that changed since the last of these, in hex; `more`: past 64 |
| `quest` | a quest record's state or progression changed, read once a second | the quest id; `from`, `state` (`obtained`, `accepted`, `ready`, `completed`, `expired`), `progression` |
| `chest` | a chest on the map read opened, in free roam | `opened`; `at`: the chest's `x,y,z` |
| `chests` | leaving a map where chests were read | `unopened`; `from`: the map; counts `unopened`, `opened`; `at`: each unopened one, `;` between; `more`: past 64 |
| `bgm` | the BGM object's cue, its player's playback id or its player's cue changed, read 4 times a second (#1615); the first read says what plays | the new cue; `from`, `fromPlayback`: the last read's cue and playback id (empty on the first); `playback`; `playerCue`: the cue its CRI player holds |
| `area` | entering a map, once settled: 2 s on, in free roam, the unit count steady on two reads (#1619) | the map; `units`: the count read; per kind (`person`, `door`, `chest`, `enemy`, `pickup`, `examinable`) each unit as `id@x,y,z`, `;` between, the id the mod keys it by or its first raw id; `<kind>More`: past 32 |
| `screen` | a menu cursor enters on another screen class (#1619) | the screen class; `name`: the screen's name, if the mod knows it |
| `evt` | a scene's message file compiles (#1619) | the EVT id; `map`; `cameraHeading`, `cameraPitch`: the field camera, in radians, when read |
| `storyflag` | a flag `data/objectives/row-setters.json` names changed, read 4 times a second (#1870) | the flag; `on` (`1`, `0`); `last`: the last `talk`, `evt`, `pickup`, `chest` or `battle` raised, as `kind:name`; for a set that ends a row, `row`, `predicted` (the setters' `field:trigger`) and `verdict`: `field` (on a setter's field), `mismatch` (on none of them), `unplaced` (the setters name no field) |

The playback status itself is read only by calling the game's `.text1` code, which the probe doesn't do, so `playback`
(the player's `+0x10`, read as the CRI playback id `[NEEDS VERIFICATION]`) stands in: a new one marks a new start
([the finding](../../findings/bgm-cue-and-start-static.md)). Apart from `bgm`, the first read of each is the baseline
and says nothing. Where these live is in
[the probes' finding](../../findings/story-flags-and-quests-for-the-trail-static.md).

`area` lists only what the nearby list and the sonar read, so pickups and objects only with their settings on. `screen`
stands in for the prompt bar: the likely bar (`GuideLayout`) is filled in `.ecode` and the mod has no read of it
([the finding](../../findings/button-prompt-guide-bar-static.md)). `evt` has no frame: the timeline writes it to a
context's `+0xd0` ([the finding](../../findings/event-first-box-hold-static.md)), and no path from a global to that
context is known `[NEEDS VERIFICATION]`. Units past 32 of a kind can't match in `verify`, so they show as missing.

Not logged, since the mod doesn't read them: a first strike, a noticed start or a Squad Battle told apart, and whether a
speaker gives a quest (a `quest` line just after a `talk` line is the nearest sign).

Lines are buffered and written every 5 seconds, an interaction's at once, so the last few seconds before a crash can
be missing. Like the other logs, never commit it.

To read a session, the trail map tool writes the map-link graph (each crossing's exit, arrival and count) and each
map's points and events as Markdown:

```sh
dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- captures/trail.txt --out captures/trail-map.md
```

With the probes' `bgm` lines, `music` writes the cue-to-area map (#1615): each cue, its total time, each play's length
and the fields where it played, longest first. A cue plays from its `bgm` line to the next, the trail's end or a
restart.

```sh
dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- music captures/trail.txt --out captures/music.md
```

With the `area` lines, `verify` compares each map's last snapshot with `data/fields/*.json` (#1619): per kind, how many
were logged, how many the data places, matched (by id, such as `door-4` against a door `id` of 4, else by spot within
200 units), missing and extra. With `--cues` and the BGM cue tool's `bgm-cues.csv`, it also says which `bgm` cues are
ids in the table and how often the object's cue matched its player's.

```sh
dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- verify captures/trail.txt --cues out/bgm-cues/bgm-cues.csv --out captures/verify.md
```

## 5. Propose waypoints and place links from a trail

The same tool proposes targets from a playthrough (#1593), for review: it never writes `waypoints.json` or
`places.json`; paste what holds up.

```sh
dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- propose captures/trail.txt --out captures/proposals.md
dotnet run --project tools/Metaphor.TrailMap -c Release -v q -- places captures/trail.txt --out captures/places.md
```

- `propose`: the last stop (10 seconds in one spot) or interaction (`reach`, `item`, `scene`, `pickup`, `talk`)
  in the 2 minutes before each `flags` line becomes a waypoint, and so does each `f9`. Each is gated `after` the dungeon flag gained
  last on its row and `before` the one its own step set; a row change clears both. Ordered by time, with the `f7` and
  `f8` marks in the same table and the entries as JSON. A stray `f9` is proposed too: drop it.
- `places`: a `place` line followed by a `map` line with no `move` between is a travel; the field it arrived on
  belongs to that place. Closing the map and stepping straight through a door within 3 steps writes no `move`, so
  check each row against where you went. Rows for `data/objectives/places.json`: `{ "field": "f_0150_002", "region": 0, "place": 1 }`,
  one a field, region 0 to 4 and place 0 to 49; a file outside that is left out and said in the dev log. The map's own
  place data names no field ([pin note](../../findings/travel-map-pin-jump-static.md), "Not found"), so the links are
  learned, not read. The shipped row is the Northern Border Fort, from the 2026-12-04c session (game build 548ddc95):
  its `map panel kind=0 index=1` record, then the next field reached was `f_0150_002`.

The look-ahead rule uses both: when the objective's row has no marker where you are, such as "Choose a destination",
the travel map's `O` jumps the pin to the place of the first of the next 3 rows with a target (a waypoint, a marker
gate, or a marker on a field read so far), and in the field the exit fallback prefers the exit into that row's field.
