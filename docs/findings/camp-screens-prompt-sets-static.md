# The camp and shop screens' guide sets hold more prompts than Confirm and Back, and the details page's set is 142

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Reading the game's data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`),
  output kept in git-ignored `extracted/`
- **Sources:** [`guide-set-by-screen-class-static.md`](guide-set-by-screen-class-static.md),
  [`prompt-bar-sets-from-guide-tables.md`](prompt-bar-sets-from-guide-tables.md),
  [`archetype-screens-prompt-sets-static.md`](archetype-screens-prompt-sets-static.md),
  [`shop-follower-inventory-2026-11-17.md`](../raw-sources/shop-follower-inventory-2026-11-17.md),
  [`action-default-keys-by-log-2026-12-01c.md`](../raw-sources/action-default-keys-by-log-2026-12-01c.md),
  [`action-default-pad-masks-by-log-2026-12-01c.md`](../raw-sources/action-default-pad-masks-by-log-2026-12-01c.md)
- **Functions:** none

For #1029. Each camp and shop screen's class returns its guide set (the class finding above), so its worded rows are
the keys the screen key help says there. Rows are `label = input action` in table order; `(h)` marks a row whose sixth
field is 2, as every wordless row's is, so it may not be drawn. Labels are resolved from `System_Message.msg`.

## Evidence

| Set | Screen (class) | Worded rows |
|---|---|---|
| 2 | Main menu (`RootMenuChoice`) | Confirm 4, Back 5, Archetype Tree 10 |
| 3, 4 | Skill (`SkillCharaSelChoice`, `SkillSelectChoice`) | Confirm 4, Back 5, Switch Tabs 8+9 (h) |
| 8 | Equipment, members | Confirm 4, Back 5, Archetype Details 11, Change Party 16, Formation 8+9 |
| 9 | Equipment, slots | Confirm 4, Back 5, Strongest 16, Archetype Details 11 |
| 10 | Equipment, items | Confirm 4, Back 5, Sort 8+9 (h) |
| 11 | Equipment, archetypes | Confirm 4, Back 5, Toggle Class 8+9 (h), Details 11 |
| 12 | Party | Details 11, Back 5, Change Party 4, Formation 8+9, Tactics 17 |
| 13 | Status | Archetype Details 11, Back 5, Switch Character 8+9, Allocate Stats 4, Royal Virtues 56 |
| 19 | An opened quest | Back 5, Jump to Map 16, To Prep Screen 4, To Strategy Room 4, Travellers' Voices 57 |
| 25 | Calendar | Back 5, Travellers' Voices 57 |
| 33 | Item, an archetype | Confirm 4, Back 5, Archetype Details 11 |
| 102 | Shop list, selling | Confirm 4, Back 5, Cancel 5, Switch Tabs 8+9 (h), Select 16, Available Archetypes 40, Party Display 40 |
| 103 | Shop list, buying | as 102 without Cancel and Select |
| 105 | Shop, Appraise | Confirm 4, Back 5, Switch Tabs 8+9 (h) |
| 106 | Shop, quantity | Confirm 4, Back 5, Max 65, Min 66 |
| 107 | Shop list, the getter's third case | Back 5 |
| 7, 32, 101, 108, 119 | Item target, Tactics, shop top menu, who wears it, shop confirm | Confirm 4 and Back 5 (119: Cancel 5) only |
| 16 | Follower card (`CooperationMenuChoice`, by its prompts) | Back 5, Ability Details 11, Switch Character 8+9 (h), Go 4 |
| 142 | Archetype details page (by its prompts) | Back 5, Switch Character 8+9, Swap Skills 16, Cancel 5, Archetype Explanation 11, Rotate 98, Confirm 4, Skill Description 16 |

- **Set 16** is the only set with "Ability Details". The 2026-11-17 recording (the shop and follower source) shows the
  follower card's Y Ability Details, B Back and LB and RB switching the follower, and the shop list's X Select, Y
  Available Archetypes, A Confirm, B Back and its tabs on LB and RB. "Go" was not seen there.
- **Set 142's "Skill Description"** is `System_Academy_27`, not a `System_Guide_` label, which is why the archetype
  finding found no guide row for it. Set 142 is the only set with Archetype Explanation, Skill Description and Rotate,
  the three labels the details page draws beside Back, so it is the page's set by its prompts, as set 82 is the tree's.
  "Study" (`System_Class_Detail`) is in no set.
- **Default keys** (the two action sources): 8 is 3 and RB, 9 is 1 and LB, 10 and 40 are F and Y, 16 and 17 are H and
  X, 56 is 9 and X, 57 is N and View, 65 is E and RT, 66 is Q and LT.

`[NEEDS VERIFICATION]` by ear: which rows each screen draws at a time; that a `(h)` row is not drawn; that the
details page draws set 142 and the follower card set 16; which shop list set 107 is; which of To Prep Screen and To
Strategy Room an opened quest draws in chapter 1. The Item list's getter jumps into protected code (the class finding),
so its set (6 by its prompts) is not settled here.

## Steps

1. `dotnet run --project tools/Metaphor.CpkExtract -c Release -v q -- extract base.cpk
   COMMON/init/data/guide_out.bin COMMON/init/data/guide_out_input_action.bin COMMON/init/data/guide_out_pad.bin
   EN/message/system/System_Message.msg --out extracted/guide` (this repository at the commit that adds this note).
2. A Python 3 standard-library script (not committed) read the tables as the prompt-bar finding describes, resolved
   each row's label to its text in `System_Message.msg` and printed each set's rows; its output for sets 12, 31 and 82
   matched the earlier findings.
