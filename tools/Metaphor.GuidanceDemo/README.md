# Metaphor.GuidanceDemo

The mod's guidance on a demo level, as a JSON API (#2408): the first step of the "try it blind" demo, where a web page
guides a visitor to a door with the mod's own route planner, beep and spoken lines. A dev-only library, never shipped in
the mod.

It runs the production code unchanged: `NavRoutePlanner` and `JumpOffGraphs` from `Metaphor.Core`, `Beacon` and
`CuePlacement` from `Metaphor.Features.Field`, with a level (made up, or traced from a real map) standing in for the
game's reads. Where it differs from the mod's own wiring is listed on `GuidanceSession`: no prop, ledge or prompt-box
planners (they read the game's data, which a level has none of), routes planned inline rather than on a worker thread,
and no next-step hint, heartbeat or log.

The browser page that runs this API is [`Metaphor.GuidanceDemo.Web`](../Metaphor.GuidanceDemo.Web/README.md), a
Blazor WebAssembly app calling it through `[JSInvokable]` methods.

## API

`GuidanceApi` takes numbers and strings and returns JSON text, and `{"error": "..."}` instead of throwing, for a level
that doesn't read, an unknown thing or a number that isn't finite. Positions are in game units, `X` and `Z` across the
ground, `Y` up; a heading is in radians, 0 facing +Z and growing toward +X. Times are the caller's clock in milliseconds.
One level at a time.

| Call | Gives |
| --- | --- |
| `Load(levelJson)` | `{"map", "start": {"at", "heading"}, "things": [{"id", "kind", "name", "at"}]}` |
| `Plan(x, y, z, id)` | the route to thing `id`: `{"outcome", "corners": [[x, y, z]], "crossings": [{"corner", "reach", "kind"}], "edge"}`; a crossing's landing is the corner after it |
| `Guide(id, ms)` | starts the beep toward thing `id`: `{"lines": [{"text", "interrupt"}]}` |
| `Tick(ms, x, y, z, heading)` | one tick: `{"active", "pulse", "silenced", "bearing", "distance", "intervalMs", "lines"}` |
| `Stop(ms)` | stops guiding: `{"lines"}` |

Call `Tick` at least every 50 ms, the beacon's poll. `pulse` is null except on the tick a beep starts:
`{"hertz", "pan", "volume", "muffled", "hrtf", "bearing", "elevation"}`, as the mod's mixer gets it; it sounds until a
tick says `silenced`. `intervalMs` is the gap between beeps at the current distance. `lines` are the spoken lines;
`interrupt` says whether a line cuts off the one before. At a ladder the beacon says so and waits: the caller moves the
visitor to the landing, the corner after the crossing.

Settings are a by-ear session's: the defaults with the features still being tested on, so routes take ladders.
`GuidanceTranscript.Run(level, walk)` makes a scripted walk's calls and returns one answer per line, for comparing two
builds of the API.

## Levels

`levels/courtyard.json` is made up: a wall to walk round, a tower platform reached only by a ladder, and a spot that
drops you off a ledge. `levels/courtyard-walk.json` is a visitor walking it, who turns to the beep, walks on and takes
the ladder when told.

The hero levels are simplified outlines traced from real maps, with plain names and no game text:

| File | Map | Start, targets | Size |
| --- | --- | --- | --- |
| `cistern.json` | 187 (#2369): a long upper walkway, ladders down to the lower channel and up to a far landing | `door` (two ladders, 102 s), `chest` (one ladder, 58 s) | 27 KB |
| `ships-deck.json` | 215 (#2384), a stealth map: the upper deck's narrow gangway, a ladder to the lower deck | `far-door` (79 s), `door` (one ladder, 106 s) | 17 KB |
| `jump-path.json` | 223 (#2387): platforms one above the next, joined by auto-jumps, edges with jump-off spots | `exit` (nine jumps, 151 s) | 46 KB |

The times are a walk along the planned route at the page's pace (200 units a second). The levels are generated; change
them only through the generator, which reads each map's `.NAV` from the game's archive (`METAPHOR_GAME_EXE`) and its
entry in `data/fields/maps/`, from the repository root:

```sh
dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --demo-levels base.cpk
```

What it does is in `DemoLevelExport` and the levels' choices in `DemoLevelsRun.Levels`: each kept area's cells coarsened
to the level's cell size, the crossable gaps between areas of one floor drawn in, each floor kept to its largest piece,
flat at its cells' median height (the map's own heights). Ladders and jumps between kept areas, and the jump-off spots
on them (each side widened by three quarters of a cell, so it covers every cell its real box touches), are moved onto
the floors, with their flags dropped. The level's `climb` is raised past the rise between floors near each other: the
planner takes a rise over the climb and no steeper than 45° within 15 cells for missing stairs (#1580), a step on the
real 20-unit cells but, on coarse ones, a false way from a walkway to the floor below it in place of the ladder. On a
level of flat floors the climb gates nothing else. Pinned to game build 548ddc95; each file names the build and the
generator. A check can't regenerate them without the game, so `HeroLevelTests` checks each file is there and pinned, and
walks every route.

The format:

- `map`, `origin`, `cellSize`: the map id, where cell (0, 0) starts, and a cell's width in units.
- `climb`, optional: the agent's climb in units (40 when left out).
- `floors`: each `{"height", "rows"}`, a row per cell along +Z, a character per cell along +X, `.` walkable; a row
  shorter than the others is wall to the end. Floors join only by the world model's crossings and ladders. At most 255
  cells each way.
- `world`: one field in the world model's shape (`data/fields/maps/`), named `f_NNNN_NNN`: its `doors`, `crossings`
  (a kind 6 without `landArea` is a spot routes keep out of) and `ladders`.
- `things`: `{"id", "kind", "name", "at"}`, `kind` a `FieldKind` (`Door`, `Chest`, `Person`, ...).
- `start`: `{"at", "heading"}`.
- `about`, and for a generated level `source` and `build`: read by people, not the API.

The floors become a `.NAV` file that the mod's own reader parses (`NavFileWriter`), so routes run on the real walk graph.

## Tests

`GuidanceDemoTests` (in `Metaphor.Features.Field.Tests`) build the planner and the beacon directly and check the API
gives the same routes, beeps and lines on every tick of the example walk; they also check the floors are the walk
graph's cells. `HeroLevelTests` plan from each hero level's start to every target and walk the route one tick at a
time, at the page's pace, sliding along walls, kept off jump-off spots and jumping at auto-jumps as the page does, until
the beacon says the visitor has arrived; an auto-jump the route didn't plan fails it, and map 223's walk keeps out of
its jump-off spots. `DemoLevelExportTests` trace a made-up map.

```sh
dotnet test tests/Metaphor.Features.Field.Tests -c Release --filter "FullyQualifiedName~GuidanceDemoTests|FullyQualifiedName~HeroLevelTests|FullyQualifiedName~DemoLevelExportTests"
```
