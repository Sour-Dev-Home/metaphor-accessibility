# Field collision `.COL` and `.MCL` files: what is published (#2197)

- **Source:** a web search for `PhysX cooked triangle mesh serialization header "NXS" "MESH" readHeader`
  (2026-12-18), results read as search summaries: NVIDIA's PhysX guide pages *Serialization* and *Geometry*
  (docs.nvidia.com/gameworks/content/gameworkslibrary/physx/guide/Manual/), the PhysX API reference for
  `PxCooking.h` and `PxTriangleMesh.h`, and an NVIDIA developer forum thread "How to save cooked geometry data in
  PhysX?". Nothing downloaded or run. In the repository: the findings and raw sources listed below.
- **Saved:** 2026-12-18.
- **Game build:** none (what others have written; nothing here is pinned to a build).

## What was found

- NVIDIA's guide documents serialization through RepX (XML) and binary collections, and cooking as a step that
  turns a mesh into a stream the runtime loads; the forum thread says the cooked stream's layout isn't a documented
  format. No result gives the cooked stream's header or names `NXS` or `MESH` magic.
- No result describes Metaphor: ReFantazio's `.COL` or `.MCL` files.

## In this repository

- [`dcl-collision-community-check-2026-12-18.md`](dcl-collision-community-check-2026-12-18.md): the Amicitia Wiki's
  file-type list for the game names no `.COL` or `.MCL`.
- `docs/findings/field-navmesh-and-path-queries-static.md` names the exe's `o_%04d_%03d_%02d.COL` format string and
  PhysX.
- No reader in `src/` or `tools/` reads `.COL` or `.MCL`.

So what `docs/findings/field-edges-and-heights-static.md` says of those files is our own reading of their bytes.
