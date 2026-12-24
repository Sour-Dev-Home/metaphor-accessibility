# Build the script table

The script table lists every cutscene line in order, with its speaker, its timeline frame and its voice clip. It is
stage 1 of the audio description pipeline (#1013, #1015): the aligner matches the video's speech to these lines, not to
a transcript. The tool is `tools/Metaphor.ScriptTable`. It reads the game's own `base.cpk` offline and read-only, like
[reading game data for findings](read-game-data-for-findings.md).

**The table is game content ([rule 4](../../../AGENTS.md#ground-rules)).** It is written to the git-ignored
`out/script-table/` and never committed. Don't paste its text or labels into an issue or PR; counts are fine.

## Run it

From the repository root, with `METAPHOR_GAME_EXE` set to the game exe as for the other dev scripts:

```sh
dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- --scenes "e00_*,e01_*"
```

- `--game <folder>` reads `base.cpk` from that folder instead of the one holding `METAPHOR_GAME_EXE`.
- `--extracted <folder>` reads files already extracted with `Metaphor.CpkExtract`, laid out as the archive names them.
- `--lang EN` picks the message language folder (`EN` by default; `FR`, `ES-419`, `JP`...).
- `--scenes` keeps scene ids matching any of its comma-separated patterns (`*` and `?` as wildcards). Leave it out for
  every scene; the whole game takes a few seconds.

It prints the summary and writes four files to `out/script-table/`, replacing the last run's:

- `script-table.jsonl`: one JSON object per line.
- `script-table.csv`: the same rows, with a header.
- `evt-timeline.jsonl`: every command of every `evt` scene's timeline, one JSON object per line ([below](#the-timeline)).
- `summary.txt`: the counts it printed.

## The columns

| Column | What it holds |
|---|---|
| `scene` | The scene id: the file name of its `.EVT` and `.msg`, such as `e01_007_001`. |
| `source` | `evt` (an in-engine scene with a timeline), `movie` (a `.usm` in `COMMON/movie/event/` with the same id) or `msg-only` (lines with no EVT and no movie). |
| `order` | The line's position from 1: timeline order for `evt`, then the `.msg` order for lines no timeline command shows; the `.msg` order for the other two. |
| `label` | The line's `MES_...` label. A timeline line index `n` names `MES_<scene>_<n in three digits>`. |
| `speakerId` | The `#SPEAKER_ID` before the line, or empty. |
| `speakerName` | The speaker as the mod names them: the character table's name for a character number, else the name the file stores. |
| `text` | The line cleaned as the mod cleans it for speech. A name or term tag the mod can't fill offline stays a tag. |
| `startFrame` | The timeline's `Msg_` start frame, or empty. |
| `voice` | The clip names of the line's `<VOICE>` tags, joined by `\|`, or empty. |

## The timeline

`evt-timeline.jsonl` (#1016) holds no game text: scenes in id order, each scene's commands in start-frame order.

| Field | What it holds |
|---|---|
| `scene` | The scene id, as in the table. |
| `order` | The command's position from 1 in start-frame order; equal frames keep the file's order. |
| `index` | The command's place in the EVT's command list, from 0. |
| `code` | The four-letter code, such as `Msg_`, `CSD_` or `Fd__` ([finding](../../findings/event-and-scene-data-static.md)). |
| `object` | The object id at command `+0x08`. |
| `startFrame` | The start frame at `+0x10`. |
| `duration` | The duration in frames at `+0x14`. |
| `line` | For a `Msg_`, its line index: the `n` of the table's `MES_<scene>_<n>` label; `null` otherwise. |

No camera or fade fields are in the timeline. `CSD_`'s camera fields are decoded in
[csd-camera-set-static.md](../../findings/csd-camera-set-static.md) and read by `EvtTimeline.Cameras`; `Fd__`'s are
`[NEEDS VERIFICATION]`.

## The scene index

`scene-index` writes one entry per scene, ids and counts only, so the file can be committed (#1619 item 5). It needs
the story flag graph that `tools/Metaphor.StoryFlags` writes (#1626):

```sh
dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- scene-index \
  --story-graph out/story-flags/story-graph.json --scenes "e00_*,e01_*" --out data/scenes/chapter1-scenes.json
```

Every scene a graph node plays is indexed, plus the EVT scenes `--scenes` keeps, in story order. Each entry holds the
length in frames and the frame rate, the speaker ids, the characters (`0x01000101`) and other models (`0x00040101`)
with their resource ids, a count per command code, the camera cuts (`CSD_`) and their frames, the `Msg_` count, and the
flags the nodes playing it need, need off, set and clear. `--out` must be under the repository's `data/` or `out/`; `--game`,
`--extracted` and `--lang` work as above.

## The description coverage report

`coverage` compares each chapter's scene index with the scene cards the mod plays (#1019), reading only:

```sh
dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- coverage \
  --index data/scenes/chapter1-scenes.json --cards data/scene-cards
```

Give `--index` once per chapter; the chapter is the number in `chapter<n>-scenes.json`. A card counts as described when
an entry has a `type` and a `brief` or `full` text, as the mod plays it. Per chapter it prints the scenes, how many are described and the share, then
the ids not described yet, and last any described scene no index lists. On 2026-12-23, chapter 1 had 144 scenes and
7 described; the eighth card, `e01_001_001`, is a movie the index doesn't list.

In dev mode the mod's message log shows each anchor firing as a play-through goes, as `capture` lines:
`scene-card scene=… kind=evt anchors=orientation,box:<label>:<showing>,…` when a card is chosen,
`scene-line scene=… line=005 showing=1 anchor=box:<label>:1` (or `anchor=-`) for each line of its scene, and
`scene-movie-over scene=… anchor=recap` when a movie ends. An anchor in the card with no `scene-line` naming it never
fired.

## Fix a flagged description

`description-flags` lists the scene descriptions a player flagged (#2494), from the `report-log.txt` they sent: the scene,
the entry's id in its card, its time in the movie when it has one, the last kind flagged, and the text from the
cards. A flag cleared again is only counted.

```sh
dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- description-flags \
  --log <report-log.txt>
```

The cards are the repository's `data/scene-cards` unless `--cards <folder>` names others. It prints to the console only:
a description retells the story, so don't paste its text into an issue or PR.

Edit the entry in that scene's `scene-card.json` in the mod's folder while the game runs, then play the scene again (load
a save before it): the mod reads a changed card as its scene starts. A scene already playing keeps the card it started
with. A file that can't be used, such as one half written, keeps the last good card and writes
`scene-card problem: <scene>/scene-card.json: <why>` to the report log. Make the same change in
`data/scene-cards`, since the next deploy replaces the mod folder's.

## Import the scene cards

The cards the mod ships are in `data/scene-cards/<scene>/scene-card.json` (#2493,
[ADR 0027](../../adr/0027-cutscene-descriptions-mapped-by-dialogue-anchors.md)). To add or correct some, point
`scene-cards` at a gpu-fleet export holding only the scenes the maintainer passed, then regenerate the coverage page:

```sh
dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- scene-cards --from <export folder>
dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- scene-coverage --scene-list data/scenes/scene-list.json --out docs/contributors/reference/scene-coverage.md
```

It keeps the fields the mod reads and each entry's `id`, with a summary's `room` (the scene's silent opening, in
seconds), and changes no text, time or importance. An entry of a type the mod doesn't play is left out and named. It replaces the exported scenes' cards and leaves the others; a
card with a missing field (a cue's time, a box's label, any text) is named and nothing is written.
Read the diff before you commit: the text is public, and none of it may be the game's own lines.

## The whole-game scene list

`scene-list` writes `data/scenes/scene-list.json` (#1019): every in-engine scene (`COMMON/event/*.EVT`) and every movie
(`COMMON/movie/**/*.usm`), with its id, kind, chapter and how that was found, fields, maps and an event's length. Ids and
numbers only, so it is committed; the method and its limits are in
[the finding](../../findings/cutscene-scene-list-static.md).

```sh
dotnet run --project tools/Metaphor.StoryFlags -c Release -v q -- --events <extracted folder> --out out/sf
dotnet run --project tools/Metaphor.ScriptTable -c Release -v q -- scene-list --story-events out/sf/story-events.json --out data/scenes/scene-list.json
```

`scene-coverage` turns the list and the cards in `data/scene-cards` ([imported](#import-the-scene-cards)) into [the coverage page](../reference/scene-coverage.md): per chapter and per id series, events and movies apart.
`--out <page.md>` writes it; `--check <page.md>` exits 1 when the page is stale. The unit test
`TheCommittedCoveragePageIsWhatTheCommittedListAndCardsGive` runs that check, so a new card or list fails the build until
the page is regenerated.

In dev mode the message log also logs `scene-file scene=<id> card=none` when an event scene's file compiles with no card,
so a play-through lists the scenes still to describe; the id usually matches `scene-list.json` (an event-folder message file that isn't an EVT scene logs too; it repeats if the file recompiles).

## What to know before using it

- **Frames aren't seconds.** The EVT header holds 30 at `+0x20`, but that a timeline frame is 1/30 s is
  `[NEEDS VERIFICATION]` ([finding](../../findings/event-and-scene-data-static.md#script-table-1015)). Use frames for
  order and spacing within a scene, not for clock time.
- **`msg-only` and `movie` rows have no timing.** About 320 scenes have lines but no EVT; the opening `e00_002_001` is
  one. Their order is the file's, which may not be the order they show.
- **Lines that no timeline command shows** come after a scene's timed lines with an empty frame. Whether they
  show at all, and when, is `[NEEDS VERIFICATION]`.
- **Names are the default names.** There is no save to read offline, so a speaker goes by the character table's
  default entry, as if no story flag were set (`GameNames`, `CharaID.bin`), and a typed name (`<PLAYER_NAME>`,
  `<HERO_NAME>`) stays a tag.
- **`speakerName` isn't always what the box shows, and the table can't say what it shows (#1696).** A `CharaID.bin`
  entry holds a default name and up to five aliases, each behind a story flag; the first alias whose flag is set wins.
  In the opening scene entry 51's first alias was set and shown, not the default the table gives
  ([finding](../../findings/speaker-alias-from-chara-id-table.md), build 548ddc95…); that the box reads this table at
  all is `[NEEDS VERIFICATION]`. The scene index has the flags a scene's story nodes need and set, but not when a flag
  changes within a scene, so the label per line is only known while playing and the table has no `speakerShown`
  column. For an entry with no flagged alias `speakerName` is the label, so such a column would only repeat it there;
  that the box shows the file's `<NS>` name for an `N` speaker id is `[NEEDS VERIFICATION]`. At run time the mod names
  the speaker the same way with the live flags (`ShownSpeakers`), so logging each shown line's label with that name
  during play would give the label per line. The code that names the box wasn't found, so that name is the mod's
  prediction, checked on entry 51 only.
- **A file it can't read is skipped.** A compressed or damaged EVT makes its scene untimed (`movie` or `msg-only`);
  the summary counts such files as unreadable.
