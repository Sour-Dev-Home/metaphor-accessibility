# OpenGFD's task system: the task, the engine's task lists and the global that holds them

- **Source:** `rirurin/opengfd` at `167739405d2e1f0520980186b7ad6fbcf3f9e559` (2026-03-19),
  <https://github.com/rirurin/opengfd>, LGPL-3.0 (its `LICENSE`). Read in a clone; nothing built or run. Described in
  our words; no code copied.
- **Saved:** 2026-12-16.
- **Game build:** none. OpenGFD lists its own hashes for Metaphor: ReFantazio 1.02, 1.03, 1.09 and 1.011 on Steam, and
  its offsets are not checked here against any of our builds.

## Which game it describes

- `opengfd/Cargo.toml:48-55`: the `v1-core` feature is for Persona 5 Royal, the `v2-core` feature, the default, for
  Metaphor: ReFantazio.
- `opengfd-globals/build.rs`: `v1-core` takes `globals_xrd744.rs`, `v2-core` takes `globals_xrd759.rs`.
- `opengfd-reloaded/data/hashes.toml`: the `XRD759_STEAM_*` and `XRD759_UWP_*` hashes, under a comment that links
  Reloaded's entry for Metaphor ReFantazio. `metaphor.opengfd/ModConfig.json` supports `metaphor.exe`.

So `xrd759` is Metaphor and `xrd744` is Persona 5 Royal.

## The task (`opengfd/src/kernel/task.rs:18-111`)

In order: a 32-bit state (1 begin, 2 update, 3 shutdown), 32-bit flags, an update and a render priority (32 bits each),
a name, a start and a shutdown timer (32 bits each), the update, render and end functions, the work pointer, one more
pointer in Persona 5 Royal only, the parent, child and sibling links, four pairs of previous and next links (idle,
update, render, pad), a detach link, and a 64-bit id.

The name (`opengfd/src/utility/name.rs:35-49`) is 32-bit flags, a pointer to the characters, a 32-bit length and a
32-bit hash.

With 8-byte pointers and natural alignment, our arithmetic puts the name at `+0x10` (its characters' pointer at
`+0x18`), the timers at `+0x28`, the functions at `+0x30`, `+0x38` and `+0x40`, the work pointer at `+0x48`, the links at
`+0x50`, the idle pair at `+0x68`, the update pair at `+0x78`, the render pair at `+0x88`, the pad pair at `+0x98`, the
detach link at `+0xa8` and the id at `+0xb0`.

## The lists (`opengfd/src/kernel/global_common.rs:61-78`)

In order: flags, then head and tail pairs for the begin, update, render, end and release lists, a 32-bit count, the pad
pair, the detach list, the current task, and a lock. `global_xrd759.rs:57-98` puts this block in the engine's global
after its graphics and physics state.

- The update, begin and find walks start at a list's tail and follow the previous links (`task.rs`, the iterators and
  `exists`, lines 489-507).
- `task.rs:509-516` names the search by name `gfdTaskFindByName`: the update list, then the begin list. Lines 524-531
  name the search by id, `gfdTaskFindByUID`.
- An update function returns 0 to go on and all ones to end its task (`task.rs:71-76`).

## Where it finds the global (`opengfd-reloaded/src/graphics.rs:14-31`)

By the pattern `F7 05 ?? ?? ?? ?? 00 00 00 02`, a test of one bit in the graphics state's flags, which are at `+0x18` of the
global. Its comment says it was checked with Steam 1.02 and 1.011 and UWP 1.011.
