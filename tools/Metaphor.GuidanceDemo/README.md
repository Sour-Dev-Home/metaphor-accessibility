# Metaphor.GuidanceDemo

The mod's guidance on a made-up map, as a JSON API (#2408): the first step of the "try it blind" demo, where a web page
guides a visitor to a door with the mod's own route planner, beep and spoken lines. A dev-only library, never shipped in
the mod.

It runs the production code unchanged: `NavRoutePlanner` and `JumpOffGraphs` from `Metaphor.Core`, `Beacon` and
`CuePlacement` from `Metaphor.Features.Field`, with a made-up level standing in for the game's reads. Where it differs
from the mod's own wiring is listed on `GuidanceSession`: no prop, ledge or prompt-box planners (they read the game's
data, which a made-up level has none of), routes planned inline rather than on a worker thread, and no next-step hint,
heartbeat or log.

The WebAssembly host that exports this API to the browser is not in the repository yet: its generated JS interop needs
`AllowUnsafeBlocks`, which [architecture rule 2](../../docs/coding-standards.md#architecture-rules) allows only in the
hook layer, so it waits on the maintainer (#2408).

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

Made-up only: nothing in a level comes from the game's files. `levels/courtyard.json` is the example: a wall to walk
round, a tower platform reached only by a ladder, and a spot that drops you off a ledge. `levels/courtyard-walk.json` is
a visitor walking it, who turns to the beep, walks on and takes the ladder when told.

- `map`, `origin`, `cellSize`: the map id, where cell (0, 0) starts, and a cell's width in units.
- `floors`: each `{"height", "rows"}`, a row per cell along +Z, a character per cell along +X, `.` walkable. Floors join
  only by the world model's crossings and ladders. At most 255 cells each way.
- `world`: one field in the world model's shape (`data/fields/maps/`), named `f_NNNN_NNN`: its `doors`, `crossings`
  (a kind 6 without `landArea` is a spot routes keep out of) and `ladders`.
- `things`: `{"id", "kind", "name", "at"}`, `kind` a `FieldKind` (`Door`, `Chest`, `Person`, ...).
- `start`: `{"at", "heading"}`.

The floors become a `.NAV` file that the mod's own reader parses (`NavFileWriter`), so routes run on the real walk graph.

## Tests

`GuidanceDemoTests` (in `Metaphor.Features.Field.Tests`) build the planner and the beacon directly and check the API
gives the same routes, beeps and lines on every tick of the example walk; they also check the floors are the walk
graph's cells.

```sh
dotnet test tests/Metaphor.Features.Field.Tests -c Release --filter FullyQualifiedName~GuidanceDemoTests
```
