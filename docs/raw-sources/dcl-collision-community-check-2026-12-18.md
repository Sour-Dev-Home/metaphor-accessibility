# Placed models' `.DCL` collision files: what the community documents (#2189)

- **Source:** a web search for `Metaphor ReFantazio ".DCL" collision file format field model` (2026-12-18), with
  the results' Amicitia Wiki pages `Metaphor:_ReFantazio` (its file-type list) and
  `Metaphor:_ReFantazio/base.cpk/COMMON/model/field/object`, and GameBanana tutorial 18173 (model editing), read as
  search summaries; nothing downloaded or run. In the repository: the findings and tools listed below.
- **Saved:** 2026-12-18.
- **Game build:** none (what others have written; nothing here is pinned to a build).

## What was found

- The Amicitia Wiki's file-type list for the game names ACB/AWB, APK, CNUT, CPK, DDS, ENV, EPL, EVT, GAP and others,
  and no `.DCL`, `.DSP`, `.MCL` or `.COL`. Its field/object page says field and object models share the GMD format.
- The GameBanana tutorial covers model files under `COMMON/model`, not collision.
- No search result describes the `.DCL` layout.

## In this repository

- `docs/findings/field-navmesh-and-path-queries-static.md` names the exe's string
  `COMMON/model/field/collision/o_%04d_%03d_%02d.COL` and PhysX; `field-navmesh-files-tile-cache-static.md` counts
  2,252 files in that folder "with no common magic", not read further.
- No reader in `src/` or `tools/` read `.DCL` before #2189.

So the `.DCL` reading in `docs/findings/prop-footprints-from-dcl-boxes-static.md` is our own.
