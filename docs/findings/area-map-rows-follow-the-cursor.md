# The area map's rows are named by the fetches just before each cursor input, five to a view

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading our own Reloaded-II mod's message logs of 2026-12-06 and 2026-12-30, kept locally
- **Sources:** builds on [the area map's scene](area-map-is-field-scene-large-map.md)
- **Functions:** none

For #2525. While the field's scene is `fldScene_LargeMap`, the shared cursor (class RVA `0x22045e8`, no screen class)
moves over the map's rows: `count` is all of them, `row` the first on view, `top` plus `row` the focus. Which name is on
which row follows from the `MapName.msg` serials fetched with flags 14.

## Evidence

| Log | Rows | First input (ms) | Index, first on view | Names fetched before it |
|---|---|---|---|---|
| 2026-12-06, map 20 | 15 | 295208 | 13, 10 | 1057, 1058, 1079, 1043, 1078, then 547 |
| 2026-12-30, map 2 | 6 | 635903 | 1, 0 | 545, 546, 547, 1058, 1079 |

- **Five rows are on view.** The first input's fetches are the view's names, top first. On 2026-12-06 a sixth followed,
  547, which was later fetched alone as row 3 came on view, so it isn't one of the five.
- **A move fetches only what the map doesn't hold.** A step past the view's end fetched one name; some moves fetched all
  five, some four of them (660830 ms), some one that was known (659870 ms), some none, a wrap among them. So a batch's
  position can't be told from its first name alone.
- **The rule.** Of a batch's first five names, those not placed yet go in the rows on view not placed yet, in order, when
  the two are as many. It places all 15 rows and all 6 with no batch left over in either log.
- **On 2026-12-30 the map opened on the street the player was in**: index 1, name 546, the heading's (flags 6).
- The first input came 0.5 s after the heading's fetch on 2026-12-30.

`[NEEDS VERIFICATION]` by ear: that a name said is the row highlighted, and that a list opened between two known
stretches keeps the rule: a batch that leaves out a name still held and brings one that is no row's could be
placed wrongly until the map closes. A row whose name isn't placed is said by its number.

What adds a shop's row, and where the map holds its icons, isn't known `[NEEDS VERIFICATION]`: on 2026-12-30 the player
saw icons of shops that had no row, not having been in them.

## Steps

1. In each `message-log.txt`, between the first and last cursor input with `class=0x22045e8` and that count: the
   `resolve … flags=14` lines with serials 543 to 1081, and the `cursor` lines whose `cmd` isn't `0x14` to `0x17`.
2. Apply the rule in order; list rows left without a name (none).
3. `dotnet run --project tools/Metaphor.Replay -c Release -- recording-mark-4.mrec --said` on the changed mod: the
   opening line, then every settled row of the 2026-12-30 map by its name and place, none by its place alone.
