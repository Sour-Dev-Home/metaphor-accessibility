# Unseen Desire's look keys and place descriptions (source read), a Persona 5 Royal accessibility mod

- **Source:** AquaRose7/unseen-desire (https://github.com/AquaRose7/unseen-desire) at commit
  `a849efc9baa7fd12f665f66d782ebe139b64c199` (2026-12-15), by Haru; licence GPL-3.0 (its `LICENSE`). The maintainer
  has permission to review its source (2026-12-16). Read for #1037: `p5r.accessibility/Components/Looks.cs` and
  `p5r.accessibility/Components/Describe/Describers.cs` (`DescribeMode`, `PlaceDescriptions`, `DescribeKeys`). Its
  `database/` holds Persona 5 Royal game text and data; none was opened or kept here. Read as data; nothing run.
- **Saved:** 2026-12-19
- **Game build:** none. It targets Persona 5 Royal (Steam), not Metaphor: ReFantazio. Only methods and design carry
  over.

## What it does (paraphrased, no code or text copied)

- **Context look key:** one key (`Y`; on the pad a trigger-and-shoulder chord) answers with the first thing in front
  of the player that has a description, in a fixed order: the speaking character's portrait, else the enemy the
  scanner has selected, else the selected person, else the object at the prompt, else the place. In a battle the same
  key describes the party member whose turn it is (a portrait first when a boss talks). `DescribeKeys.Speak`.
- **Place look key:** `Ctrl` with the key says the current place on demand: its name, its description, and lines for
  the season, time of day, weather and room the player stands in. It works while the player can move or a dialogue is
  up, and is silent in menus. `PlaceDescriptions.Speak`.
- **Place description on arrival:** entering an area marks it pending (`PlaceDescriptions.Entered`); the description
  is said only once the player can move there (`CanMove`), never over a scene, and queued behind other speech.
- **Frequency:** a choice per kind of description of Always, Once per session, Once ever (the ids heard kept in its
  settings file) or Never; the default for places is Once ever. The keys always answer whatever the choice
  (`DescribeMode`, `Looks.Take`).

## What we take (#1037)

- The fallback idea for one "tell me more" key, already decided by the maintainer for F3: in the field the area's
  description then its doors (`src/Metaphor.Features.Field/FieldMoreKey.cs`), in a battle the enemy's look
  (`src/Metaphor.Features.Battle/BattleMoreKey.cs`).
- The arrival rule: describe an area once, only after free roam has settled on it, queued, and remember the areas
  heard across sessions (`src/Metaphor.Features.Field/AreaArrival.cs`, `VisitedAreas.cs`). Ours is one on/off setting
  (first visit only), not four frequencies: the maintainer's decision of 2026-12-19 keeps #664's verbosity levels
  declined.
- Not taken: portraits on first appearance (dropped from #1037 for the cutscene pipeline, #1013) and the season,
  weather and room lines.
