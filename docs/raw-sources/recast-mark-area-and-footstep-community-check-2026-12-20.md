# Recast's area marking calls and timer labels, and what is published on the game's footstep materials (#2219)

- **Source:** one GitHub repository and one web search; nothing downloaded into the repository, built or run.
  - `recastnavigation/recastnavigation` (Zlib licence) at `9f4ce64458dfae86e1239c525ddc219c4e9e06f1`, the commit
    [`recast-tile-cache-set-and-atl-header-2026-11-21.md`](recast-tile-cache-set-and-atl-header-2026-11-21.md) read:
    `Recast/Include/Recast.h`, read through the GitHub API
    (`gh api repos/recastnavigation/recastnavigation/contents/Recast/Include/Recast.h?ref=<sha>`); nothing built or run.
  - A web search (2026-12-20) for `Metaphor ReFantazio modding footstep sound collision material colmat`, results read
    as search summaries.
- **Saved:** 2026-12-20.
- **Game build:** none (upstream code and what others have written).

## Upstream: timer labels

`enum rcTimerLabel` lists, from 0: `RC_TIMER_TOTAL`, `RC_TIMER_TEMP`, `RC_TIMER_RASTERIZE_TRIANGLES`,
`RC_TIMER_BUILD_COMPACTHEIGHTFIELD`, `RC_TIMER_BUILD_CONTOURS`, `RC_TIMER_BUILD_CONTOURS_TRACE`,
`RC_TIMER_BUILD_CONTOURS_SIMPLIFY`, `RC_TIMER_FILTER_BORDER`, `RC_TIMER_FILTER_WALKABLE`, `RC_TIMER_MEDIAN_AREA`,
`RC_TIMER_FILTER_LOW_OBSTACLES`, `RC_TIMER_BUILD_POLYMESH`, `RC_TIMER_MERGE_POLYMESH`, `RC_TIMER_ERODE_AREA`,
`RC_TIMER_MARK_BOX_AREA`, `RC_TIMER_MARK_CYLINDER_AREA`, `RC_TIMER_MARK_CONVEXPOLY_AREA`, ... So
`RC_TIMER_MARK_BOX_AREA` is 14 (`0xe`) and `RC_TIMER_MARK_CONVEXPOLY_AREA` is 16 (`0x10`).

## Upstream: area marking

- `void rcMarkBoxArea(rcContext* context, const float* boxMinBounds, const float* boxMaxBounds, unsigned char areaId,
  rcCompactHeightfield& compactHeightfield);`: "Applies an area id to all spans within the specified bounding box."
- `void rcMarkConvexPolyArea(rcContext* context, const float* verts, int numVerts, float minY, float maxY,
  unsigned char areaId, rcCompactHeightfield& compactHeightfield);`: "Applies the area id to the all spans within the
  specified convex polygon."
- `RC_NULL_AREA = 0` ("considered to no longer be assigned to a usable area"); `RC_WALKABLE_AREA = 63` ("the default
  area id used to indicate a walkable polygon. This is also the maximum allowed area id").
- `rcRasterizeTriangles` takes `triAreaIDs`, "The area id's of the triangles. [Limit: <= #RC_WALKABLE_AREA]".

## What is published on this game

Nothing. The search found general pages on other games (footsteps chosen from a collision mesh's material in
Bethesda games, a materials file in Half-Life SDKs) and general pages on this game's mods (MetaphorFix, texture and
ReShade mods); no page names this game's footstep sounds, collision materials or `colmat` names. The earlier check
for `.COL` and `.MCL` is [`col-mcl-collision-community-check-2026-12-18.md`](col-mcl-collision-community-check-2026-12-18.md).
