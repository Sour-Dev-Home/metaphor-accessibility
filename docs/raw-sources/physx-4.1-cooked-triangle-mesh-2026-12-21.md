# PhysX 4.1's cooked triangle mesh stream (`NXS` `MESH`) (#2461)

- **Source:** `NVIDIAGameWorks/PhysX` on GitHub, branch `4.1`, commit `a2c0428acab643e60618c681b501e86f7fd558cc`, files
  read through the GitHub API (`gh api repos/NVIDIAGameWorks/PhysX/contents/<file>?ref=4.1`); nothing built or run:
  `LICENSE.md` (BSD-3-Clause, "Copyright (c) 2021 NVIDIA Corporation"),
  `physx/source/geomutils/src/GuMeshFactory.cpp`, `physx/source/geomutils/src/mesh/GuMeshData.h`,
  `physx/source/geomutils/src/GuSerialize.cpp`, `physx/source/physxcooking/src/mesh/TriangleMeshBuilder.cpp`.
  Also a web search for the header's names (2026-12-21): NVIDIA's API reference and forum pages came up, none giving the
  stream's layout.
- **Saved:** 2026-12-21.
- **Game build:** none (the library's source). The game's `PhysXCooking_64.dll`, `PhysX_64.dll` and
  `PhysXCommon_64.dll` report file version 4.1.0.0 (Windows file properties, build 548ddc95).

## The layout, in our words

`physx::writeHeader` (`GuSerialize.cpp`) writes a four-byte chunk `N`, `X`, `S` and a byte that is the writer's
endianness (1 for little-endian), then a four-byte chunk name, then a `u32` version.

`loadMeshData` (`GuMeshFactory.cpp`), for the name `MESH`, reads in order:

1. from version 14, a `u32` midphase id (which BVH follows);
2. a `u32` of serial flags; for versions up to 12, a float that is no longer used;
3. a `u32` vertex count and a `u32` triangle count;
4. the vertices, three floats each;
5. three indices a triangle: `u8` when the flags hold `IMSF_8BIT_INDICES`, `u16` for `IMSF_16BIT_INDICES`, else `u32`;
6. then, by flags, material indices, a face remap and adjacencies; then the midphase tree, a geometry epsilon, the
   bounds, and per-triangle edge data. We read none of these.

`GuMeshData.h` gives the flags: "`IMSF_8BIT_INDICES = (1<<2)`, //!< if set, the cooked mesh file contains 8bit indices
(topology)"; `IMSF_16BIT_INDICES` is the next bit (`1<<3`), `IMSF_MATERIALS` `1<<0` and `IMSF_FACE_REMAP` `1<<1`.

Versions up to 9 are refused by the loader.
