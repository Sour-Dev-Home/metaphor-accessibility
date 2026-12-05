# `CSD_` is a camera cut: eye position, yaw, pitch, roll and field of view; `MSD_` places actors in the same space

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`; opening the shipped executable in a disassembler as-is, accepting that
  protected parts may be unreadable
- **Sources:** [`evttool-command-layouts-2026-12-05.md`](../raw-sources/evttool-command-layouts-2026-12-05.md),
  [`atlus-evt-ecs-format-community-2026-11-24.md`](../raw-sources/atlus-evt-ecs-format-community-2026-11-24.md),
  [`field-position-camera-session6-2026-11-17.md`](../raw-sources/field-position-camera-session6-2026-11-17.md)
  (units); builds on [event-and-scene-data-static.md](event-and-scene-data-static.md) and
  #1626's story flag graph (`story-order-from-scripts-static.md` and `tools/Metaphor.StoryFlags`, open on branch
  `feat/story-flag-graph` when this was written)
- **Functions:**
  - unnamed, at 0x4055d0 | 0x4055d0 | .ecode | Dialogue | known only | The `.debug` command table's pointer for `CSD_`: a jump stub into `.text1`. | finding
  - unnamed, at 0x3f8bb0 | 0x3f8bb0 | .ecode | Dialogue | known only | The table's first pointer for `MSD_`: a jump stub into `.text1`. | finding
  - unnamed, at 0x409a10 | 0x409a10 | .ecode | Dialogue | known only | The table's pointer for `MLa_`: a jump stub into `.text1`. | finding
  - unnamed, at 0x3f5a60 | 0x3f5a60 | .ecode | Dialogue | known only | Walks a scene's objects and handles types `0x01000101`, `0x00040101`, `0x02000101` and `0x03000101` alike. | finding
  - unnamed, at 0x4574e0 | 0x4574e0 | .ecode | Dialogue | known only | Maps an EVT object type to a one-letter string, `E`, `F` or `B`. | finding

Item 5 of #1619, for #1563's scene cards and the audio-description work. Every `CSD_` is an instant camera set (a cut):
a flag word, the camera's eye position, yaw, pitch and roll in degrees, and a vertical field of view with the focal
length and film height it comes from. The layout is EvtTool's P5 one, 16 bytes longer, and three checks across all
6,813 `CSD_` (in 766 of the 783 EVTs) back it. `MSD_` puts an actor at a position in the same space, and `MLa_`
probably names the object looked at. Type `0x00040101` is a character-like model. The handlers themselves are in protected code and weren't read.
A scene index for chapter 1 is [`data/scenes/chapter1-scenes.json`](../../data/scenes/chapter1-scenes.json).

## For the audio-description work

- **Camera cuts:** one `CSD_` a cut, at its start frame (duration always 1, object always 0). Read the eye at data
  `+0x04`/`+0x08`/`+0x0C` (x, height, z), yaw `+0x10`, pitch `+0x14`, roll `+0x18`, field of view `+0x1C`.
  The camera looks along (−sin yaw, −cos yaw) in x and z; positive pitch looks up. `EvtTimeline.Cameras` reads them.
- **Actor positions:** `MSD_` on an object: position at data `+0x00`/`+0x04`/`+0x08` (height in the middle), rotation
  in degrees at `+0x0C`/`+0x10`/`+0x14`, from its start frame. An actor's place at a cut is its last `MSD_` at or before
  the cut. Moves between (`MMD_`, `MRot`) aren't decoded.
- **Who looks at whom:** `MLa_` on an object; data `+0x18`, when non-zero, is probably the target's object id, else
  the point at `+0x0C`..`+0x14` is the target; both `[NEEDS VERIFICATION]` (evidence below).
- **`0x00040101`:** a model that takes the character commands; list it with the cast.

## Evidence

**The handler table leads into protected code.** Each `.debug` table entry is a code, then pointers: `CSD_` at RVA
`0x279e858` points at `0x1404055d0`, `MSD_` at `0x279da88` at `0x1403f8bb0` and `0x1403f9b90`, `MLa_` at `0x279ee08`
at `0x140409a10`. `ghidra.ps1 decompile` shows each of the three firsts as a one-call stub into `.text1` (`0x489f360`,
`0x47383d0`, `0x49806f0`); `disasm 0x489f360` prints nothing. The project doesn't analyse `.text1`
([ADR 0010](../adr/0010-text1-hooks-stay-opt-in.md)), and decoding it would mean working around the protection
(rule 5), so the layout below comes from the data alone.

**Size and timing.** All 6,813 `CSD_` carry 96 bytes of data (`0x60`; P5's are `0x50`), all have duration 1 and
object id 0. `+0x58` and `+0x5C` are always 0.

**The layout matches EvtTool's, field by field:**

| Data | Meaning | Values across 6,813 | Confidence |
|---|---|---|---|
| `+0x00` | Flag word | 16 (3,021), 0 (1,494), 17 (1,074), 272 (558), 1 (274), 273 (154), 19 (124), 18 (86), 275, 274, 3, 2 | Bits below |
| `+0x04`, `+0x08`, `+0x0C` | Eye position x, height, z | Height median 157.7; x and z from about −48,000 to 73,000 and −57,000 to 230,000 | High (aim check) |
| `+0x10` | Yaw, degrees | −180 to 180 | High (aim check) |
| `+0x14` | Pitch, degrees, up positive | 5th to 95th percentile −23.9 to 16.6, median −2.4 | Medium (aim check) |
| `+0x18` | Roll, degrees | 0 in 6,038 | Medium (range only) |
| `+0x1C` | Vertical field of view, degrees | 6 to 76, median 37 | High (formula, one by-ear shot) |
| `+0x20` | Focal length, mm | 15.4 to 229, median 35.9 | High (formula) |
| `+0x24` | Film height, mm | 24.0 in every one | High (formula) |
| `+0x28` | A distance, maybe focus | 0 to 22,019, median 448 | Low `[NEEDS VERIFICATION]` |
| `+0x2C`..`+0x54` | Unknown; `+0x2C`/`+0x30`/`+0x44` hold values up to ±9,999 or 19,998, `+0x34`/`+0x38` 0 to 1 | | `[NEEDS VERIFICATION]` |

- **The formula.** In 6,637 of 6,813 (97.4%) the field of view is 2·atan(24 / (2·focal length)) within 0.5°: the
  35 mm film's 24 mm height, so `+0x1C` is vertical and `+0x20`/`+0x24` are the lens. A camera's height of about 158
  fits eye level in the centimetre-like units the field uses ([raw source](../raw-sources/field-position-camera-session6-2026-11-17.md),
  units `[NEEDS VERIFICATION]` there).
- **One shot seen in game (fits vertical better; doesn't settle it).** In the 2026-12-05 by-ear session the
  maintainer marked (F8, mark 8) a shot of `e01_004_001` with the protagonist at the frame's left edge, close and
  blurred. The logs hold no live camera or actor position (the trail's field position is the field's, and its `evt`
  line has no camera), so the shot was placed from the logs' message order and projected from the EVT. The frame is
  taken as 16:9 and screen-right as (cos yaw, −sin yaw) in x and z, both `[NEEDS VERIFICATION]` (the render size has
  no read, #1634). The message log shows six message windows before the mark, with voice cues 0, 1, 2, 3, 5 and 7,
  and the last still open at the mark. Taking cue n as the message file's nth voiced entry (an inference from the
  order), the sixth window is the `Msg_` at frame 320; counting windows against `Msg_` frames instead gives 305.
  Either way it is the last cut (frames 295 to 365): eye (10783.9, 102.1, −69.7), yaw 27.91, pitch 1.54, `+0x1C`
  16.07, focal 85. The protagonist (object 3, resource 1, last `MSD_` (10700, −32, −170)), taken at the eye's height
  of 102, lies 12.0° left of the axis at a depth of 128 (at the `MSD_` point itself: 12.35°, depth 124).
  - As vertical, the half-width is 14.09°: his centre line is 7.6% in from the left edge (6.4% at the `MSD_` point),
    part of him out of frame.
  - As horizontal, the half-width is 8.04°: his centre line is a quarter of the frame's width past the left edge
    (25.4%, or 27.6%), so only his near side could show.

  Both put him at the left edge, so this shot alone doesn't exclude horizontal. It fits vertical better, beside the
  formula. Object 4 (resource 11, the speaker of that line), at 209, projects to 64% across and 11% up from the bottom
  as vertical. As horizontal its root is below the frame, though that root's height (85, set at frame 240 after −15
  before) is `[NEEDS VERIFICATION]`. `+0x28` is 223 there and 263 in the cut before, where object
  4 is 268 away, so `+0x28` may be the focus distance, which would blur the nearer protagonist `[NEEDS VERIFICATION]`.
- **The aim check.** For each `CSD_` with an `MSD_`-placed object in its scene (6,796), the yaw was compared with the
  direction from the eye to each object's last `MSD_` position at or before the cut (or its first `MSD_`, when that
  comes later), keeping the closest. With yaw = atan2(−dx, −dz), 85% are within 10° of an object (96% within 20°,
  median 2.9°); the four other conventions tried reach 14% to 28%. Counting only objects placed at or before the cut
  (6,784 cuts) gives the same picture: 84.8%, 96.1%, median 3.0°, others 13% to 27% (the reviewer's re-run). Of those
  within 10°, pitch minus the elevation to a point 140 above the object is within 10° in 71% (median −4.5°); with the
  sign flipped, 40%. The camera-to-object distance has a median of about 450 to 480, depending on the variant. So
  `+0x04`..`+0x0C` is the eye, not a look-at point, and `MSD_` positions share its space.
- **Flag bits.** `0x100` (730 cuts) goes with `+0x40` non-zero in 99% (1% without) and `+0x54` in 79% (0% without);
  `0x1` (1,644) with `+0x44` non-zero in 87% (14% without). No field tracks `0x10` (5,035) or `0x2` (238). What any bit
  does on screen is `[NEEDS VERIFICATION]`.

**`MSD_`** (20,690, all 64 bytes): `+0x04` is 0 in 5,742 and has median 0, so it is height (actors stand on the
floor); `+0x10` spreads over −180 to 180 (5th to 95th percentile −88 to 86) while `+0x0C` and `+0x14` are 0 in about
9,750 each and otherwise mostly ±180, so `+0x10` is the yaw. `+0x18` is 1 in 14,118, an animation index going by the
wiki's P5 note, `[NEEDS VERIFICATION]`. Which way yaw 0 faces an actor is `[NEEDS VERIFICATION]`.

**`MLa_`** (26,842, all 64 bytes): `+0x00`..`+0x08` are pairs of 16-bit values (`0x00020000` in 19,146 of `+0x00`),
EvtTool's three ints, perhaps its interpolation modes `[NEEDS VERIFICATION]`. `+0x18` is non-zero in 7,953, and 7,943 of
those match the id of an object in the same EVT. That alone proves little: object ids are small and dense, so a random
id in range matches 97.8% of the time. The types do say more: 7,532 of the matches are characters (about 95%, against
about 54% for random ids), 176 are `0x301`, 167 are `0x00040101`, and 68 are other types (fields, envs, items). 60 name
their own object, and one holds `0x3f800000` (1.0f). So "target object id" is likely but `[NEEDS VERIFICATION]`. The
target point at `+0x0C`..`+0x14` holds world-sized values. `+0x1C` is 1 in 7,555 `[NEEDS VERIFICATION]` (a bone?).

**Object type `0x00040101`.** 436 objects in 82 EVTs; resources 115 (136 of them, minor ids 1 to 3), 7024 (44),
116 (30), 2 (23), 99 (20), 3, 4, 5. Commands sent to them are the character family: `MFb_` 1,826, `MAB_` 1,517, `MSD_`
712, `MRgs` 541, `MLa_` 424, `MCPr` 63, `MScl` 58, `MIc_` 51, `MPg_` 47, `MAt_` 35. In the code, `0x3f5a60` tests an
object's type against `0x01000101`, `0x00040101`, `0x02000101` and `0x03000101` together before reading its transform; `0x4574e0` returns `"E"` for `0x01000101`,
`0x01000201`, `0x01000301` and `0x02000101`, `"F"` for `0x00040101` and `0x02000201`, and `"B"` for `0x301` and
`0x03000101`. Character model files end in the same letters (`COMMON/model/character/0001/c_0001_001_E.GFS`, `_F`,
`_B`). Every `0x00040101` object's resource and minor id name an existing `c_<resource>_<minor>_E.GFS` (436 of 436) and
109 an `_F`; every `0x01000101` names an `_F` (4,934) and 2,635 an `_E`. So the letter picks a model variant, but which
file each type loads is `[NEEDS VERIFICATION]`. EvtTool's P5 list has no such type
([raw source](../raw-sources/evttool-command-layouts-2026-12-05.md)). For a scene card, list it with the characters.

**Chapter 1's scene index.** `tools/Metaphor.ScriptTable scene-index` writes, per scene the story flag graph plays
(#1626, 229 nodes) and every `e00_*`/`e01_*` EVT: length in frames (header `+0x1C`, equal to the last command's end in
611 of 783 EVTs), frame rate, speaker ids, characters and `0x00040101` models with resource ids, a count per command
code, the `CSD_` count and frames, the `Msg_` count, and the flags of the nodes playing it. 144 scenes: 120 with an
EVT, holding 1,097 camera cuts and 2,133 `Msg_`; 24 without (movies such as `e01_002_001` or lines-only scenes); 16
with an `0x00040101` model. A scene played by several nodes gets their flags merged. Lengths run from 85 to 9,364
frames (median 528), all at rate 30. No text: ids, counts and frames.

## Steps

.NET SDK 9.0, Python 3.12, Ghidra 12.2 per [query the Ghidra project](../contributors/how-to/query-the-ghidra-project.md),
2026-12-05, repository at the commit adding this note; `METAPHOR_GAME_EXE` set to the game exe.

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- list base.cpk`, then `... -- extract base.cpk
   --out extracted/1619-5 <paths>` for every `COMMON/event/**/*.EVT` and `.ECS`, every `.cnut` under
   `COMMON/field`, `COMMON/event` and `COMMON/scheduler`, and every `.hittbl` (3,815 files, 150 paths a call).
2. A throwaway Python script (not kept) found `CSD_`, `MSD_` and `MLa_` in the exe's `.debug` section from the PE
   section table and printed the 8-byte pointers after each. `pwsh scripts/dev/ghidra.ps1 decompile 0x4055d0`,
   `0x3f8bb0`, `0x409a10`, and `disasm 0x489f360`.
3. Throwaway Python (not kept) over the 783 EVTs: every command's data per code, each 4-byte field's spread as an int
   and as a float; the formula check; the aim check (atan2 of the eye-to-object vector against `+0x10` under five sign
   and axis orders, then pitch against atan2 of the height difference to 140 above the object over the flat distance,
   both signs); flag bits against non-zero fields; object types against the commands sent to them and `MLa_`'s `+0x18`.
4. The bytes `01 01 04 00` after a `cmp` or `mov` opcode in `.ecode` gave 8 sites; `decompile 0x3f5b39`, `0x457541`
   and `0x484cc3`; the strings behind the three pointers `0x4574e0` reads (RVAs `0x27a0c10`, `0x27a0c18`, `0x27a0c20`)
   were read from the exe; model files from step 1's list.
5. PR #1626's `tools/Metaphor.StoryFlags` (branch `feat/story-flag-graph`), built from a `git archive` copy in `out/`:
   `-- extracted/1619-5/COMMON --out out/story-flags` gave 229 nodes, 88 edges, as #1626 reports.
6. `dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- scene-index --story-graph
   out/story-flags/story-graph.json --scenes "e00_*,e01_*" --out data/scenes/chapter1-scenes.json`.
7. The shot check (same build, 2026-12-05): `scripts/dev/session-marks.sh` on the session folder and its report log for
   mark 8; the report log's and message log's lines from the `e01_004_001` scene start to the mark (message windows,
   voice cues); step 1's tool for `COMMON/event/chapter01/e01_004_001.EVT` and `EN/message/event/e01_004_001.msg` (its
   entries' order and voice tags only). Throwaway Python (not kept) listed the EVT's commands with their data and
   projected each actor's last `MSD_` (and the protagonist's also at the eye's height) through the cut: forward (−sin yaw·cos pitch, sin pitch, −cos yaw·cos pitch),
   right (cos yaw, 0, −sin yaw), half-heights tan(`+0x1C`/2) as vertical or tan(`+0x1C`/2)·9/16 as horizontal.

## To confirm next

- Item 7 of #1619: a probe logging the live camera at a cut against the `CSD_` it starts from, which pins the units,
  pitch sign and roll. No existing safe read reaches the scene camera, its frame or the render size (#1634), so no
  probe line can capture them at an F8 mark yet.
- A by-ear shot that settles the field of view: an actor wholly inside the frame under one reading and wholly outside
  under the other (its angle off the axis between the two half-widths, with room for its body).
- A reader for `MSD_` and `MLa_` beside `EvtTimeline.Cameras`, once the facing of yaw 0 and the `MLa_` target are
  pinned; today only this note decodes them.
- What flag bits `0x1`, `0x10`, `0x100` do; `+0x28`..`+0x54` (depth of field is a guess).
- Which model file `0x00040101` loads, and who resources 115 and 7024 are (`CharaID.bin` or `Character.dat`).
