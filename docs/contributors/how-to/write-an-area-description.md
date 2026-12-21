# Write an area description

Give a field map a short description that `P` reads, so a blind player gets the overview a sighted one has at a
glance: "A wide square. The inn is to the north, market stalls line the east side." With no description, `P` says the
place's name (#698). No code changes: one row in `data/fields/area-descriptions.json`.

## Rules

- **Our words, from play.** Write what you saw or heard yourself. Never copy text from the game, a wiki or a guide,
  and never paste the game's own place text in as a description (AGENTS.md rule 4).
- **At most 250 characters** (`AreaDescriptions.MaxLength`), about 40 words: some 15 seconds at a screen reader's
  usual rate. A longer one fails the file's test.
- **Overview, not a tour.** Say the area's shape and size, then where the main places are by compass point (north is
  the top of the game's map, as the compass setting says them), then anything that blocks the way. Leave out what the
  nearby list already says, such as each door and chest.
- **Plain text.** Full sentences, no markup, no key names.

## 1. Find the row

The file has one section per chapter (ADR 0016), then a `"side"` list of rows for side content that belongs to no chapter (side dungeons, the ferry). Each row is one map:

```json
{ "map": 137, "field": "f_0150_001", "place": "Sandstorm Barrens", "description": "" }
```

- `map` is the map id "where am I" reads; in dev mode the message log writes it on each `L` press as `place map=`.
- `field` and `place` are notes for you, never spoken: the map's field file and its name in the game.
- `description` is the text `P` says. Empty means none yet.
- `draft`, optional: `true` marks a description drafted from the map data (exits, doors, pickups, floors, size)
  rather than from play. `P` says it all the same. Once you've heard it and corrected it, delete the key.

Chapter 1's 21 maps up to the mine's rest area are listed already, each with a draft to correct by ear
([how they were drafted](../../findings/chapter1-area-descriptions-after-the-first-boss-static.md)). For a map
not in the file, add a row to its chapter's section, with a new
section for a new chapter: `{ "chapter": 2, "maps": [ ... ] }`. A side-content map goes in the `"side"` list, never in a made-up chapter. A map id may appear only once in the whole file.

## 2. Write it

Fill in `description`, then run the file's test:

```bash
dotnet test tests/Metaphor.Features.Field.Tests --filter "FullyQualifiedName~AreaDescriptions"
```

It fails on a description over the cap, a map listed twice, a chapter listed twice, or a row breaking the format, and says what is wrong.

## 3. Hear it

The file is built into the mod, so deploy a build ([deploy a dev build](deploy-a-dev-build.md)), turn on
`field.areaDescription` (testing), walk into the map and press `P`. If it runs long or a direction is wrong, fix it
and hear it again.
