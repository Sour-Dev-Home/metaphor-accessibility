# A bond's rank-up and the royal catch-up learn one archetype for every member in one loop; no story script calls AcquireClass early

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's own data archives (CPK) offline with our read-only tool (`tools/Metaphor.CpkExtract`)
- **Sources:** [`squirrel-script-functions-all-2026-11-16.md`](../raw-sources/squirrel-script-functions-all-2026-11-16.md)
  (the script names and addresses)
- **Functions:**
  - unnamed, at 0xf5bc30 | 0xf5bc30 | .ecode | Menus | known only | Reads as a bond's rank-up: learns each class its (bond, rank) row unlocks for members 1 to 19 but 10, and at rank 8 the bond's royal classes. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xf5ba80 | 0xf5ba80 | .ecode | Menus | known only | Calls 0xf5bc30, plays BGM 0xbb9 and fills an Akademeia archetype-select node list. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xf2a730 | 0xf2a730 | .ecode | Menus | known only | Lists the non-royal classes a (bond, rank) row unlocks: up to three IDs at row +10. | finding; [NEEDS VERIFICATION] section
  - unnamed, at 0xf034c0 | 0xf034c0 | .ecode | Menus | known only | Behind LearnRoyalClassOnPreviousRound: learns every royal class whose bond is at rank 8 for each member lacking it. | finding; [NEEDS VERIFICATION] section
  - LearnRoyalClassOnPreviousRound | 0x90b770 | .ecode | Menus | known only | Script function: calls 0xf034c0. | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; [NEEDS VERIFICATION] section

For #625, after [archetype-learned-slots-and-awakening-static.md](archetype-learned-slots-and-awakening-static.md).
Two of `LearnClass`'s (`0x389c70`) three callers loop over members 1 to 19 (all but 10) and learn the same class for
each one that lacks it, so one gain is a burst of calls, one per member; the mod's line now joins a burst into one line
and one sound. The third caller, the script function `AcquireClass`, is named by one of the 2,191 scripts in `base.cpk`, after event
`e13_002_001`. So the early story's awakenings (chapter 1's, #625) don't reach `LearnClass` through `AcquireClass`;
whether they reach it through a bond's rank-up, through unanalysed code, or not at all is `[NEEDS VERIFICATION]` in
the game, as is whether that one late call is an awakening. Other archives weren't searched.

## Evidence

- **The callers.** `callers 0x389c70` lists `0xf5ac31` in `0xf5ac20`, `0x903575` in `AcquireClass` and `0xf0353c` in
  `0xf034c0`, plus one data reference with no function. `0xf5ac20` (called twice from `0xf5bc30`) reads the class ID at
  record `+0x4`, calls `LearnClass`, then the protagonist extra the earlier note names.
- **The rank-up loop.** `0xf5bc30(row, rank)` fills a 58-entry `StaticArray<datClassID,58>` (its RTTI name) through
  `0xf2a730`, which reads a row by the two arguments (`0x37d400`) and maps up to three IDs at row `+10` to classes,
  leaving out those whose type is 4 (`0x389850`, false for class `0x3a`). For each class it loops members 1 to
  `0x13`, skips member 10 and members that already have it (`0xf34cd0`) or have no record for it (`0x3b0f90`), and
  learns it. When the rank is 8 it also loops every type-4 class whose bond (`0xf2c150`) is this row's, and, with story
  flag `0x22d2` set, learns it for members 1 to `0x13`. Reading the row as a bond (follower) and type 4 as a royal
  class is `[NEEDS VERIFICATION]`: it rests on rank 8 being the cap, the royal catch-up below testing the same rank, and
  `0xf5ba80`, its caller, filling `StaticArray<app::ui::layout::academia::tree::archetype_select::NodeInfoItem,58>`.
  `0xf5bc30`'s other caller is `0x412950`, not followed.
- **The royal catch-up.** `0xf034c0` loops classes 1 to `0x3a`; for each type-4 class whose bond's rank
  (`0x3b05d0`) is 8, it learns the class for every member 1 to `0x13` that lacks it. Its script function,
  `LearnRoyalClassOnPreviousRound`, is called in two scripts, `ui/academia/academeia_talk.cnut` and
  `field/source/script/npc/15_Mor.cnut`, each right after the messages `MEScommon_AKADEMEIA_ROYAL_OPEN_1ST_01` to
  `_03` and a tutorial window, and before `MEScommon_AKADEMEIA_ROYAL_OPEN_EVERY_01`. So it runs when royal archetypes
  open at the Akademeia, not when a new round starts. New Game Plus differs only if a new round keeps bond ranks at 8;
  the scripts don't show that, so it is `[NEEDS VERIFICATION]` in the game.
- **The scripts.** Of the 2,191 compiled scripts in `base.cpk`, only
  `field/source/script/npc/npc_0006_006_FOREST_001_01.cnut` names `AcquireClass` as a whole word, after event
  `e13_002_001` and before `FollowerSetRank` and `FollowerSyncRank` (the only script naming either). `CanAcquireClass`
  appears in `quest/script/quest_status_change.cnut`, in functions named `Mor_RankUp_1to2` to `Mor_RankUp_7to8`. `SetPartyMemberAwakened` appears in six
  scripts: five fields numbered `0151` to `0157` and the title's `title_alpha2.cnut`. `FollowerUI_Start` appears in
  725, so a bond's rank-up screen can follow almost any scene. No battle script in `base.cpk` names any of them.
- **What the line does with it.** `NewArchetypeNotice` waits 250 ms from a burst's first learn, then plays one sound and
  says one line: the member only when one member gained, every class named once in the order learned.

## Steps

Ghidra 12.2 shared project (`scripts/dev/ghidra.ps1`), build above, 2026-12-19:

1. `callers 0x389c70`, `callers 0xf5bc30`, `callers 0xf034c0`, `callers 0xf5ba80`, `callers 0x412950`.
2. `decompile 0xf5bc30`, `0xf5ba80`, `0xf5ac20`, `0xf2a730`, `0x389850`, `0xf034c0`.
3. `rtti` on the three data references (`0x14cb0d08`, `0x14c1b9bc`, `0x14cad42c`) finds no class.

Scripts, .NET SDK 9.0, Git Bash from the repository root, `METAPHOR_GAME_EXE` set to the Steam install's exe, with
`cpk='dotnet run --project tools/Metaphor.CpkExtract -c Release -v q --'`:

1. `$cpk list base.cpk > out/625/list.txt` lists 96,883 files.
2. `cut -f2 out/625/list.txt | grep -iE '\.cnut$' | xargs -d '\n' -n 300 $cpk extract base.cpk --out extracted/625`
   extracts the 2,191 scripts.
3. `LC_ALL=C grep -rlaP '(?<![A-Za-z])AcquireClass' extracted/625` prints one file; the same for
   `SetPartyMemberAwakened`, `LearnRoyalClassOnPreviousRound`, `FollowerSetRank` and `FollowerUI_Start` gives the counts
   above.
4. `LC_ALL=C grep -aoE '[[:print:]]{3,}' <file> | grep -n -B10 -A4 <name>` shows the names around each call.

Nothing in `.text1`, `.xcode` or `.xtext` was decompiled.
