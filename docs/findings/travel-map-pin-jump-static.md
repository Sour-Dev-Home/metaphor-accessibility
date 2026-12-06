# The mod can put the travel map's pin on a chosen place through the game's own place-the-pin, from the per-frame pointer step

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable
- **Sources:** [`travel-map-route-select-and-days-static.md`](travel-map-route-select-and-days-static.md),
  [`world-map-destination-panel-static.md`](world-map-destination-panel-static.md),
  [`action-default-keys-by-log-2026-12-01c.md`](../raw-sources/action-default-keys-by-log-2026-12-01c.md)
- **Functions:**
  - TravelMapPointerStep | 0xcd4670 | .ecode | Menus | hooked | Each frame of the free pin: hit-tests it against the map's places and shows the one under it. | finding; src/Metaphor.Hooks/TravelMapPinHook.cs
  - TravelMapPinPlace | 0xccdcc0 | .ecode | Menus | known only | Puts the pin on a place by region and id, then turns the map's input on; the mod calls it. | finding; src/Metaphor.Hooks/TravelMapPinHook.cs
  - SortieMapUI_MoveAutoCursor | 0x911be0 | .ecode | Menus | known only | Script function: asks the layout to glide the pin to a place (state 4). | finding
  - unnamed, at 0xccc6e0 | 0xccc6e0 | .ecode | Menus | known only | The glide request: stores the target and sets the layout's state to 4. | finding
  - unnamed, at 0xcc1d70 | 0xcc1d70 | .ecode | Menus | known only | State 4's step: moves the pin toward the target, then sets state 6. | finding

For #1579. **Yes, the pin can be moved.** `0xccdcc0 (Main* layout, u32 kind, u8 id)` places it at once on a place,
the call the travel map's input class makes when the map opens, and turns input on; the next pointer step hit-tests
it and shows the place's panel as a hand move would. The mod calls it from a hook on that step (`0xcd4670`), on the
game's thread, only in the free-pin state with input on. `SortieMapUI_MoveAutoCursor` is not used: its glide ends in
state 6, which nothing but a script's later call leaves, so the pin would stay stuck. A region's places, their map
positions, quest counts and names are inline arrays in the layout, read with no call. Not found: days per place,
routes, and which place is the story objective's.

## Evidence

All offsets are from the layout (`sortie::map::Main`, the `owner` of the earlier notes).

- **Place-the-pin.** `0xccdcc0` takes `kind` and `id`. For `kind` under 5 it picks region `kind` of the
  `fw::StaticArray<MapInfoItem, 5>` at `+0x43d250` (vtable `0x17f5908`, items inline at `+0x43d260`, `0x5c70` bytes
  each); 5 to `0x3c` use the item at `+0x45a090`. `0xcc8350(item, out, id)` finds `id` in the item's list at `+0x57b0`,
  then returns the position stored for `id` in the list at `+0x52f0`, or 0 when either lacks it. `0xccdcc0` adds the
  map's offset (`+0x45ff20`), maps it through `+0x45ff10`, stores it as the pin (`+0x45ff18`), moves the pin's part
  (`0x141f360` on `+0x140`), and calls `0xcd06f0`, which sets the state (`+0x45fef8`) to 1 unless it is 2 or 3, clears
  the shown flag (`+0x45ff04`) and sets input on (`+0x460005` = 1). Its callers include `fclSortieTownMap::vf2`
  (`0x4e91b0`, nine calls) and `0x4e8ef0`, the route-select start. Its entry is a real prologue (`48 89 5C 24 10 …`,
  `--bytes`), and its signature matches once (`tools/Metaphor.SignatureCheck/travel-map-pin-probes.json`).
- **The pointer step.** `Main::vf1` (`0xcd8550`) switches on the state: 1 to 3 call `0xcd4670(layout, float)`, 4
  calls `0xcc1d70`. `0xcd4670` returns at once while the camp menu is open or input is off (`+0x460005` = 0), then
  hit-tests the pin and, on a change of the shown pair (`+0x45fefc` kind, `+0x45ff00` id), shows it through `0xcd05f0`
  (the panel hook's caller). A hit in the regions gives `kind` = region; one in the `+0x45a090` item gives `0xffff`.
  The 2026-12-04c by-ear log's `map panel` records were `kind=0`, ids 0 and 1, so the travel map's places are region 0's
  there. Its entry (`40 55 57 48 8B EC …`) keeps the frame time in `xmm1` (`C5 F8 28 F1`).
- **States 2 and 3 (2026-12-05).** `0xcd2be0` (reached only through its thunk `0xcd7900` and a data reference) sets
  state 2 when the state is 1 and it is handed a non-empty list (it shows four parts and draws items of `0x820` bytes
  from `+0x421340`), and sets 1 again from 2 or 3 when handed an empty one. Case 2 of `vf1`, and `0xcc1cb0`, set 3 once
  none of those items is still running, then run the pointer step; `0xcce2c0` also sets 2. So the pointer step, and
  with it the pin's hand moves, runs in 2 and 3 as in 1, and place-the-pin's `0xcd06f0` leaves 2 and 3 unchanged. That the list is the hovered place's route is `[NEEDS VERIFICATION]`. The by-ear
  run of 2026-12-05 (Debug at main 2ef4a4cc) had U and Y do nothing, unlogged, with the pin on a place, while the list
  asked for state 1 only; that the state was 2 or 3 then is the likely cause, `[NEEDS VERIFICATION]`. The mod now
  takes input in 1 to 3, and its report log names the state when a key is dropped.
- **The glide.** `SortieMapUI_MoveAutoCursor` → `0xf36920` → `0xccc6e0`, which stores `kind` and `id` at
  `+0x45ff94`/`+0x45ff90`, a timer and 1300.0, and sets state 4. `0xcc1d70` steps the pin toward the place's position;
  on arrival it sets state 6, which `vf1` has no case for: only `0xcd06f0` sets 1 again. `0xccc3f0` (state = 4) backs
  the script's "still moving" check (`0xf368e0`).
- **The places.** A `MapInfoItem` (its destructor `0x4e13c0`) holds `StaticArray<PointListInfoItem, 50>` at `+0x0`
  (count `+0x8`, items `+0x10`, `0xd0` bytes; vtable `0x17f5818`, whose data getter `0x4eb180` is `lea rax,[rcx+0x10]`),
  `StaticArray<PathListInfoItem, 50>` at `+0x28b0` (`0xd8` bytes), and two `CollisionInfoItem` lists of 50 at `+0x52f0`
  and `+0x57b0` (`0x18` bytes, id byte at `+0x10`; `0x4c0` apart, so inline at `+0x10`). The point filler `0x4de360`
  writes id `+0x0`, position `+0x8` (two floats, which the glide steers to), a type `+0x10`, a weather array `+0x18`,
  `StaticArray<datQuestID, 3>` at `+0x38` (count `+0x40`, ids `+0x48`, filled by `0x4df160` with ids under `0x87`),
  detail `+0x58`, name `+0xac` and flags `+0xc8`. `0x4dccf0` appends every point it fills. The mod counts a place as
  pickable when its id is in both collision lists, since `0xcc8350` needs both to place the pin; that this is what
  keeps a locked place out is `[NEEDS VERIFICATION]` by ear.
- **Where you are.** The filler reads counters `0x1e` and `0x1f` (`0xf2f1f0`, `0xf2f210` → `CounterGet`) beside the
  region and id; that they are the current region and place is `[NEEDS VERIFICATION]`. The mod uses the place the pin
  is on when the map opens instead: the 2026-12-04c log's first panel was Grand Trad, the royal capital the run set
  out from (`[NEEDS VERIFICATION]` that this holds on every opening).
- **Not found.** Days per place: `+0x34` of the travel map component is the chosen route's days
  ([route note](travel-map-route-select-and-days-static.md)); whether it follows the hovered place is
  `[NEEDS VERIFICATION]`. Routes: `+0x3c` is their count; their stops weren't read. The story objective's place:
  `SortieMapUI_Open_SelectDestinationPoint` (`0x911e00` → `0xf36ae0`) passes `id`, `initPoint`, `isSelectDistMode` and
  `selectableZoneID` to the map, and the point flags at `+0xc8` (bits 2 and 4) come from story checks
  (`0x4de360`); neither was tied to the objective. Nothing in the field objective notes names a travel-map place.
- **Keys.** The design's K and J are game defaults (J actions 15 and 32, K 30,
  [default keys](../raw-sources/action-default-keys-by-log-2026-12-01c.md)); O, P, U, Y and Z are the only letters no
  action uses.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1 batch`), build above, 2026-12-04.

1. `decompile` `0x911be0`, `0xf36920`, `0xccc6e0`, `0xcc1d70`, `0xcd8550`, `0xcd4670`, `0xcd06f0`, `0xccdcc0`,
   `0xccdb60`, `0xcc8350`, `0xcc9d00`, `0xcda4e0`, `0xcda450`, `0xf33a60`, `0xf368e0`, `0x4de360`, `0x4df160`,
   `0x4dccf0`, `0xf2f1f0`, `0xf2f210`, `0x911e00`, `0xf36ae0`.
2. `offset` `0x45ff90`, `0x45ff94`, `0x45fef8`, `0x45ff18`, `0x43d250`, `0x43d258`, `0x28b8`; `callers` `0xf36920`,
   `0xccc6e0`, `0xcd06f0`, `0xccdcc0`, `0xccdb60`, `0x4de360`; `disasm` `0xcc3d60`, `0x4e13c0`, `0x4eb140`,
   `0x4eb180`; `vtable` `0x17f58e0`, `0x17f5908`, `0x17f5818`, `0x17f5868`, `0x17f5890`, `0x17f5930`.
3. `tools/Metaphor.SignatureCheck --bytes <exe> 0xcd4670 64` and `0xccdcc0 64`; `--probes` with
   `travel-map-pin-probes.json`: one match each.
4. 2026-12-05, same project: `decompile` `0xcd2be0`, `0xcce2c0`, `0xcc1cb0`; `callers` of each; `offset` `0x45fef8`
   again for every writer of the state.
5. The `map panel` records of the maintainer's 2026-12-04c by-ear session (Debug at main 500e91b0, the session
   #1579 was filed from; its `message-log.txt` is local and not committed): kinds and ids.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled. Unchecked in play: the jump itself, the pickable test, and
that the pin's first place is where you are; the PR's by-ear steps check them.
