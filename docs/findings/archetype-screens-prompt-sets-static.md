# The Archetype Tree's prompts are guide set 82, and the details page's "Archetype Explanation" and "Rotate" are actions 11 and 98

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`prompt-bar-sets-from-guide-tables.md`](prompt-bar-sets-from-guide-tables.md),
  [`action-default-keys-by-log-2026-12-01c.md`](../raw-sources/action-default-keys-by-log-2026-12-01c.md),
  [`action-default-pad-masks-by-log-2026-12-01c.md`](../raw-sources/action-default-pad-masks-by-log-2026-12-01c.md),
  [`key-config-bindings-and-capture-static.md`](key-config-bindings-and-capture-static.md)
- **Functions:** none

For #1029. The guide tables (layout in the note above) hold the Archetype Tree's prompt set and, in two other sets, the
details page's labels. Rows are `guide ID, label, input action`; labels are the `System_Guide_` texts the 2026-12-15
evening session's message log fetched (local, not committed).

## Evidence

- **Set 82 (the tree)** is the only set with "Study Archetype", "Channel Archetype" and "Skill Inheritance": Study
  Archetype on action 4 (Confirm), Back on 5, Details on 11, Skill Inheritance on 16, Confirm on 4, Quick Study on 16,
  Channel Archetype on 4. So Study and Channel share Confirm's key and button, and Details (F, pad Y) and Skill
  Inheritance (H, pad X) are the other two, by the default keys and masks of those actions in the sources above. Which
  of Study and Channel is drawn follows the focused archetype: Study on an unstudied one, Channel on a studied one,
  as the issue's triage read the 2026-12-15 evening recordings (video; not committed). Quick Study was not seen there,
  so the mod leaves it out.
- **The details page.** "Archetype Explanation" is on action 11 and "Rotate" on action 98 in both sets that hold them
  (143 and 146; Back on 5 in each). Action 98 holds no key by default and the right stick (`-3`) on the pad, the
  "every camera rotation cell" value in the Key Configuration source. The labels shown on the page in the 2026-12-15
  second session are "Archetype Explanation", "Skill Description" and "Rotate" beside "Back"
  ([`study-page-holds-its-skill-cursor.md`](study-page-holds-its-skill-cursor.md)).
- **Left out, no button proven.** "Skill Description" is `System_Academy_27`, not a guide label, so no guide row gives
  it an action; "Study" on the details page is in no set (only set 82 has "Study Archetype"). Rotate has no key: Key
  Configuration's "Rotate Archetype Up/Down/Right/Left" rows are not matched to actions, so the keyboard says nothing.
- **Superseded:** set 142 also holds both labels and "Skill Description" (a `System_Academy_` label, on action 16), so
  it is the page's set by its prompts, not 143 or 146
  ([`camp-screens-prompt-sets-static.md`](camp-screens-prompt-sets-static.md)).
- **`[NEEDS VERIFICATION]`** by ear: that the tree draws set 82 and the details page set 142 (no set is named,
  as in the note above), and that Skill Inheritance and Details show on the tree in chapter 1.

- **Screen keys' choice of screen** `[NEEDS VERIFICATION]` by ear: the tree has no cursor, so after Back from the
  details page the class is still the page's; the mod tells the tree by it taking input (`ArchetypeTreeView.TakesInput`),
  assuming it takes none behind the page or the study and class-change confirms. The tree has no first-time tip (nothing
  enters on it); the page has one. "Details and Skill Inheritance only in a late save" is the triage's reading of the
  recordings, not saved here.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk
   COMMON/init/data/guide_out.bin COMMON/init/data/guide_out_input_action.bin COMMON/init/data/guide_out_pad.bin
   --out extracted/guide` (this repository at the commit that adds this note).
2. A Python 3 standard-library script (not committed) read the tables as the note above describes and printed each
   set's rows with their labels from the session's message log; sets 82, 143 and 146 as above.
