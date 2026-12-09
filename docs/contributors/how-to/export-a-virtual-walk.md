# Export a virtual walk

Write one virtual walk (#1871) to a single JSON file, to replay it outside the tool, for example in a demo page. The
export takes only the hand-made test maps in `tools/Metaphor.FieldWalk/TestMaps.cs`; it refuses any other map name, so
no game map, text or data leaves in one.

1. List the test maps:

   ```sh
   dotnet run --project tools/Metaphor.FieldWalk -- list
   ```

2. Export a walk, with the follow-the-mod player unless `--player route` is given:

   ```sh
   dotnet run --project tools/Metaphor.FieldWalk -- export bend-broken out/bend-broken.json
   ```

   It prints the summary and exits 0 when the walk reached its target, 1 when it didn't, and 2 for a refused map.

The file holds:

- `layout`: the start, each map's ground rectangles (`ramp` for stairs), walls (ground edges with no ground beyond),
  doors, exits, examine points and triggers, the mod's route points and the objective target.
- `transcript`: each line with its time in milliseconds, position and heading; `said` lines, `cue` lines with a `sound`
  (`play` or `hold`, the cue or channel, the pitch in hertz for a held tone, the pan from -1 left to 1 right) and the
  player's `act` lines.
- `path`: the player's pose at least every 100 ms, with both poses on each side of a door.
- `summary`: as `--json` gives it. The `--json` transcript also carries each line's `heading` and `sound`.

Positions are in game units. Heading is in radians as the mod measures it, `atan2(x, z)` of a direction: 0 faces +Z,
π/2 faces +X, the player's left ([finding](../../findings/field-position-facing-map-static.md)), so a top-down view
with +Z up draws +X to the left.
