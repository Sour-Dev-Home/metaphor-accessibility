# Metaphor.GuidanceDemo.Web

The guidance demo in the browser (#2408): a page that walks you round a map while the mod's own route planner and
beacon, running in .NET WebAssembly, beep you toward a place and say the mod's lines. The "try it blind" demo: never
shipped in the mod. The maps are a made-up courtyard and three outlines traced from the game's hero maps
([levels](../Metaphor.GuidanceDemo/README.md#levels)).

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

- **Level** picks the map, a native `<select>` (Courtyard, Cistern, Ship's deck, Jump path), and **Open level** opens it
  (a button rather than on change, so arrowing through the list never loads each level on the way): it stops
  any guiding, puts you at its start, says so in the status line and fills **Guide me to** with its places. **Guide** or
  G starts the beep, **Stop** or S stops it.
- The map is one focusable area (`role="application"`, so a screen reader passes the keys through): Up and Down walk
  forward and back, Left and Right turn, Space climbs a ladder or takes a jump (kinds 1 to 3) you stand at, W says
  where you are (degrees clockwise from the start's heading, and which level counting up). Walls stop you with a low
  bump; walking into one at an angle slides along it. Stepping within a kind 6 jump's reach jumps you to its landing,
  as the game starts that jump on entry (docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md); a jump-off
  spot is an edge you're kept back from, with a bump and a spoken warning at most every 3 seconds.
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

The levels are `tools/Metaphor.GuidanceDemo/levels/<name>.json`, built into the app and given to the page by
`LevelList` and `Level`.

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
library 1.6 MB. The levels, built into the app's own assembly, add 91 KB uncompressed (cistern 27 KB, ship's deck
17 KB, jump path 46 KB, courtyard 2 KB; measured on the files, not re-published). A server sends the smaller sizes only
if it serves the precompressed files or compresses as it goes.

## Game-derived data in the bundle

The courtyard is made up; the other three levels are outlines traced from the game's maps (positions and plain names,
no game text). The bundle carries `Metaphor.Core` and `Metaphor.Features.Field` whole, and with them the
data the mod embeds: about 6.5 MB in Core (the field world models, edges, footprints and crossings under
`data/fields/`, `hook-signatures.json`, `bgm-tempo.json`) and 1.6 MB in the field feature (people placements,
schedule, quests, ambient sounds, mechanisms, area descriptions, stealth sections), counted with
`Assembly.GetManifestResourceNames` on the Release build. The page never reads it: `GuidanceSession` hands the planner
and beacon the level's own floors and world model, and none of the readers that open those resources is built. That's
from reading the code, not a runtime trace.

**Public hosting is accepted.** The bundle carries game-derived data the mod already ships, accepted for public
hosting by the maintainer on 2026-12-20, with no code/data split; the same decision made the hero levels outlines
traced from the game's maps, which are new derived data (positions only) beside it
([recorded on #2408](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2408#issuecomment-7902522109)).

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
