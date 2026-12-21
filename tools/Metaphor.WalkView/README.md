# Metaphor.WalkView

A dev-only tool (#2401, part of #1871) that shows **why a virtual walk fails** without reading logs. It draws each map a
walk visits, top-down with +Z up: the walkable floor shaded by height, what is placed on it, and the walk's path over it
with numbered stops. It is never shipped in the mod.

## Run it

1. Run a walk or the sweep with `--trace <dir>`. This writes one `<walk>.jsonl` per walk, a JSON line per step (map,
   position, event), and a `map-<id>.json` per map visited (its floor and things). `row` and `flag` take it too.

   ```sh
   dotnet run --project tools/Metaphor.FieldWalk -c Release -v q -- sweep --rows-only \
     --events out/sf/story-events.json --out out/coverage.md --trace out/walk-trace
   ```

   A sweep needs the story events and the game's archive (`METAPHOR_GAME_EXE`); see
   [the coverage page](../../docs/contributors/reference/field-walk-coverage.md).

2. Render it:

   ```sh
   dotnet run --project tools/Metaphor.WalkView -c Release -v q -- out/walk-trace [--data data/fields] [--out out/walk-view]
   ```

   Open `out/walk-view/index.html`. Walks not reached come first; each links to a page per map it visited
   (`<walk>-map-<id>.html`, with the same drawing as `<walk>-map-<id>.svg`). `--data` (default `data/fields`) adds the
   field data's markers, arrivals, ways on, objects and `mechanisms.json`'s lifts, jumps, drops, locks and switches.

The pages are derived from game data (the navmesh). They go only to `out/`, which is git-ignored: never commit them.

## Reading a page

- **Stops** are the walk's steps that are more than a move, numbered through the walk: `start`, `bump` (into a wall; a run
  within a second is one), `replan` (a sidestep, or asking the mod for the nearest door), `crossing` (a hop the walk
  assumed), `act`, `give-up`, `reached` (the goal's flag is set) and `end`. Each has its own shape and colour as well as
  its number, so none relies on colour alone.
- **The text list** under the drawing has every stop on that map: stop, step, time, position `(x, z)` and height, event,
  and the nearest named thing on the map. The page has a title, a `<desc>` and a caption for a screen reader.
- **Floor:** light is low, dark is high. A map with no navmesh shows its hand-made ground.
- A walk with an empty trace still gets its map drawn, and a map no walk visited gets a page of its own.

The colours are the Okabe-Ito set, chosen to stay apart for the common kinds of colour blindness.

The trace's format is `TraceStep`, `TraceMap` and `WalkTrace` in `tools/Metaphor.FieldWalk/WalkTrace.cs`. Tests:
`tests/Metaphor.Settings.Tests/WalkView` and `FieldWalk/WalkTraceTests.cs`, on made-up maps and traces.
