# The game files hold 783 event scenes and 148 movies; the story data places 406 of them in a chapter

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's own data archive (`base.cpk`) offline with our read-only tool
  (`tools/Metaphor.ScriptTable scene-list`), and the story events `tools/Metaphor.StoryFlags --events` wrote from the
  game's scripts (git-ignored `out/sf/`)
- **Sources:** none, see Steps; builds on [`event-and-scene-data-static.md`](event-and-scene-data-static.md),
  [`story-events-from-scripts-static.md`](story-events-from-scripts-static.md) and
  [`chapters-whole-game-static.md`](chapters-whole-game-static.md)
- **Functions:** none

For #1019 (part of #1013). `data/scenes/scene-list.json` lists every scene the files hold, ids and numbers only: the
`.EVT` files under `COMMON/event/` (in-engine scenes) and the `.usm` files under `COMMON/movie/` (pre-rendered
movies). The coverage page
[`scene-coverage.md`](../contributors/reference/scene-coverage.md) counts them per chapter against the scene cards.
Nothing here has been seen or heard in the game.

## Evidence

1. **Counts.** 783 event scenes and 148 movies. The movies by folder under `COMMON/movie/`: `event` 40 (the story
   movies; ids such as `e01_005_001`, so the same id as an event's message file), `wipe` 93, `field` 9, `ui` 6. That the
   `wipe`, `field` and `ui` movies are transitions and interface clips, not story, is read from their file names and
   folders only `[NEEDS VERIFICATION]`.
2. **Length.** An event's length is its EVT header's frame count at `+0x1c` over the rate at `+0x20`
   ([`event-and-scene-data-static.md`](event-and-scene-data-static.md)); the 783 events total 397.5 minutes. Whether a
   timeline frame is 1/30 s is `[NEEDS VERIFICATION]` there, so the seconds (also in the JSON) repeat that assumption. A movie's length
   isn't read: a `.usm` is large and its header isn't read here `[NEEDS VERIFICATION]`.
3. **Chapter.** A chapter is a main mission ([`chapters-whole-game-static.md`](chapters-whole-game-static.md)). A story
   event that plays a scene needs or sets some of the 166 `SNR_PROGRESS_*` flags; the event's chapter is that of the
   newest flag it needs on (flags stay set), else the oldest it sets, and a scene takes the earliest chapter of the
   events that play it. That puts 232 events and 19 movies in a chapter (`flag`). 36 events and 1 movie with no such flag
   take their field's chapter when every flagged event on that field is in one (`field`). 110 events and 8 movies are
   `eNN` scenes whose neighbours in id order, either side, are in one chapter (`series`). Across the flagged `eNN`
   scenes the chapters rise with the id inside each series but for four pairs (`e07_033`/`e07_034`, `e08_061`,
   `e08_067`/`e08_068`, `e14_018`/`e14_036`), so `series` is an inference: `[NEEDS VERIFICATION]`. The four pairs come from a one-off read of the list's flagged `eNN` scenes in id order (not a saved script); the `field` basis is also inference `[NEEDS VERIFICATION]`. The other 405 events
   and 12 story movies have no chapter: mostly the quest (`q`), daily (`d`) and follower (`f`) scenes, which the story
   events place by calendar or by a field, not by a story step. They are listed under "none found", not guessed.
4. **Map.** An event's fields are those of the story events that play it; its map numbers are those the world model's
   index gives those fields (`data/fields/maps/index.json`). 281 events have one (a coincidence with the 281 `msg-only` scenes below: unrelated sets).
5. **Scenes with lines but no event.** The script table found 281 `msg-only` scenes (message file, no EVT and no
   movie); they are in neither list. Chapter 1's scene index (144 scenes) counts them, so its total is larger than this
   list's chapter 1.

## Steps

1. `story-flags --events <extracted folder> --out out/sf` (for `story-events.json`).
2. `dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- scene-list --story-events out/sf/story-events.json --out data/scenes/scene-list.json`
   with `METAPHOR_GAME_EXE` set.
3. `... -- scene-coverage --scene-list data/scenes/scene-list.json --out docs/contributors/reference/scene-coverage.md`.
