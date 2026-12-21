# Metaphor.GuidanceDemo.Web

The guidance demo in the browser (#2408): a page that walks you round a made-up courtyard while the mod's own route
planner and beacon, running in .NET WebAssembly, beep you toward a place and say the mod's lines. A prototype for the
"try it blind" demo, local only: never shipped in the mod and not deployed anywhere.

It's a standalone Blazor WebAssembly app with no Blazor components. `GuidanceInterop`'s `[JSInvokable]` static methods
forward to [`GuidanceApi`](../Metaphor.GuidanceDemo/README.md#api) unchanged, and `wwwroot/demo.js` calls them with
`DotNet.invokeMethodAsync`. Blazor's JS interop needs no unsafe code and no `partial` class, so the project keeps
[architecture rule 2](../../docs/coding-standards.md#architecture-rules); `[JSExport]` needed both (compiler errors
SYSLIB1075 and SYSLIB1071, reported on #2408 when its host was tried for #2412).
No workload is needed: the Blazor WebAssembly SDK ships with the .NET SDK, and its two packages are pinned in
`Directory.Packages.props`.

## Run it

From the repository root:

```sh
dotnet run --project tools/Metaphor.GuidanceDemo.Web -c Release --urls http://127.0.0.1:5288
```

Then open `http://127.0.0.1:5288/`. Publishing gives the static files, the bundle measured below:

```sh
dotnet publish tools/Metaphor.GuidanceDemo.Web -c Release -o out/guidance-web
```

`out/guidance-web/wwwroot` works from any static web server, but the toolchain has none of its own, so `dotnet run` is
the way to serve it here.

## The page

- **Guide me to** picks a place from the level (the tower door, up a ladder, or the chest); **Guide** or G starts the
  beep, **Stop** or S stops it.
- The courtyard is one focusable area (`role="application"`, so a screen reader passes the keys through): Up and Down
  walk forward and back, Left and Right turn, Space climbs a ladder you stand at, W says where you are (degrees
  clockwise from the start's heading). Walls stop you with a low bump.
- Every 50 ms the page calls `Tick` with the visitor's position and heading. A `pulse` starts a beep at its pitch and
  volume, placed by its `pan`, or with Web Audio's HRTF panner from its `bearing` and `elevation` when `hrtf` is set,
  and low-passed at the mod's muffle (`CueWave.MuffleHertz`) when `muffled`; it stops when a tick says `silenced`. The
  gap between beeps is the API's. The mod's finer distance low-pass and head shadow aren't in the pulse, so the page
  doesn't play them: it sounds close to the mod, not the same.
- Every spoken line goes into an `aria-live` log and, with the box ticked, to the browser's `speechSynthesis`; a line
  marked `interrupt` cancels the one speaking. With a screen reader on, each line is heard twice (the voice and the
  log) until the box is unticked, which also stops what's queued.
- The top-down canvas is hidden from screen readers. It's drawn with +Z up and +X to the left, so a turn on screen
  matches the beep: the API's bearing is left positive. A ring round the visitor shows each beep, except with
  `prefers-reduced-motion`.

The only level is the made-up `tools/Metaphor.GuidanceDemo/levels/courtyard.json`, built into the app and given to the
page by `ExampleLevel`.

## Bundle size

Published with SDK 9.0.319 (Release; Blazor trims the framework on publish), measured on 2026-12-20 with `find` over
`wwwroot/`:

| Files | Size |
| --- | --- |
| Uncompressed | 17.4 MB |
| Gzip (the precompressed `.gz` files publish writes beside them) | 4.8 MB |
| Brotli (`.br`) | 3.9 MB |

`Metaphor.Core` is 8.2 MB of that uncompressed (1.3 MB Brotli) and `Metaphor.Features.Field` 2.4 MB (0.35 MB), most of
it the game-derived data they embed for the mod (below); the .NET runtime is 3.0 MB (`dotnet.native.wasm`) and the core
library 1.6 MB. A server sends the smaller sizes only if it serves the precompressed files or compresses as it goes.

## Game-derived data in the bundle

Only the level is made up. The bundle carries `Metaphor.Core` and `Metaphor.Features.Field` whole, and with them the
data the mod embeds: about 6.5 MB in Core (the field world models, edges, footprints and crossings under
`data/fields/`, `hook-signatures.json`, `bgm-tempo.json`) and 1.6 MB in the field feature (people placements,
schedule, quests, ambient sounds, mechanisms, area descriptions, stealth sections), counted with
`Assembly.GetManifestResourceNames` on the Release build. The page never reads it: `GuidanceSession` hands the planner
and beacon the level's own floors and world model, and none of the readers that open those resources is built. That's
from reading the code, not a runtime trace. **So the bundle must not be hosted publicly as it is**; that waits on the
maintainer's choice of a code/data split (#2408).

## Observed with SDK 9.0.319

Steps behind this project's comments, on 2026-12-20 (Windows 11, Chrome):

- A `wwwroot` file linked from another folder (`<Content Link="wwwroot\...">`) publishes, but `dotnet run`'s server
  answers it with 200 and an empty body, so the level is an embedded resource instead.
- With no Blazor components, `Blazor.start()` resolves before `Program.cs` runs, and a `DotNet.invokeMethodAsync` made
  then fails with "There is no loaded assembly with the name 'Metaphor.GuidanceDemo.Web'"; hence `guidanceDemoReady`.
- `dotnet workload list` shows no workloads, and the app builds and publishes.
- The WebAssembly pack's version is set by the newest mono toolchain workload manifest in `sdk-manifests/9.0.100`
  (`_RuntimePackInWorkloadVersionCurrent` in its `WorkloadManifest.targets`), not by the SDK itself: CI's runner, on the
  same SDK 9.0.319, asked for 9.0.23 against the lock file's 9.0.21 and locked restore failed (NU1004, #2415). The
  project pins the WebAssembly pack, the Mono runtime pack and the targeting pack to the SDK's own
  `BundledNETCoreAppPackageVersion`; passing `-p:_RuntimePackInWorkloadVersionCurrent=9.0.23` reproduces the failure
  without the pin.

## Tests

`tests/Metaphor.GuidanceDemo.Web.Tests`: the `[JSInvokable]` methods give `GuidanceApi`'s JSON byte for byte on the
example walk and on bad input, every API call has one, `demo.js` calls only those, the app publishes the page and the
runtime with no loose data file, and a locked restore holds when a newer workload manifest is installed. The page's
own logic (walking, drawing, sound) has no test: there's no JS test runner in the toolchain, so it was checked by hand
in Chrome. #2412's Node comparison isn't ported: Blazor's loader needs a browser page, and running it in Node would
need a DOM package.

```sh
dotnet test tests/Metaphor.GuidanceDemo.Web.Tests -c Release
```
