# Learn obstacles from blocked bumps

Some things block the player that neither the game's walking map nor the prop footprints
([finding](../../findings/prop-footprints-from-dcl-boxes-static.md)) list. In dev mode the mod writes down each blocked
bump that is news, and a spot bumped from two sides becomes an obstacle for routes and auto-walk (#2198). The setting is
`routeAroundBumps` (testing, off by default, needs `routeAroundProps` on).

## What is recorded

A blocked bump (move input held, no movement for 0.4 s, [`BlockedBump`](../../../src/Metaphor.Features.Field/BlockedBump.cs))
is written down only in dev mode, and only when the walking map has a floor cell under the player and no known prop
footprint covers the spot. A bump against a wall stands outside the map's cells, so it isn't kept. The log is
`bump-obstacles.json` in the mod's config folder: per field file, each bump's position, the way the player faced and the
time in Unix seconds. Nothing personal. A file that can't be read is kept as `bump-obstacles.json.bad` before the first
save, as `map-bookmarks.json` is.

## The rule

Bumps within 50 units of each other are one spot. A spot is an obstacle once two of its bumps faced at least 60° apart:
from two sides the same thing is in the way, where repeats from one side could be a person or a wall's corner. A
confirmed spot blocks the cells within 100 units of it, as a prop's grown footprint does. The numbers are our own
choice, not measured from the game (`[NEEDS VERIFICATION]`).

## Test by ear

Warn the user before this: it needs their screen reader on, and the game running.

1. Start a dev-mode session ([run a game session](run-a-game-session.md)), turn on **Routes round boxes** and **Routes
   round spots you bumped** in `F2`, and turn on the blocked-bump sound.
2. Walk into something the walking map misses until the thud sounds. Back off, come at it from another side (at least a
   quarter turn round), and bump it again.
3. Guide to a target past it: the route should now go round the spot. Auto-walk should too.
4. A wrong spot: stand near it and press `Delete`, or hold `RB` and press `A`. The mod says "Cleared 1 bump spot." or "No
   bump spots near." The key or `A` is not passed to the game.

## Share the spots

```text
dotnet run --project tools/Metaphor.FieldGeometry -c Release -v q -- --bump-spots <path to bump-obstacles.json>
```

writes `data/fields/bump-spots/<field>.json` for each field with a confirmed spot: positions and bump counts, no times
or facings. Review the files before committing; the log itself stays local, and nothing reads the exported files yet.
