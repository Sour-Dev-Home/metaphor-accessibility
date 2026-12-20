# The story's awakenings fill archetype slots through FldPresetCharaArchitype, not LearnClass; a bond's rank-up and the royal catch-up learn one archetype for every member in one loop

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
  - FldPresetCharaArchitype | 0x906e10 | .ecode | Menus | hooked | Script function: for classes 1 to 0x3a with a preset for the member, fills a slot through 0x3899c0 when the member lacks the class; never calls LearnClass. | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; src/Metaphor.Core/hook-signatures.json; src/Metaphor.Hooks/PresetArchetypeListener.cs
  - unnamed, at 0x3899c0 | 0x3899c0 | .ecode | Menus | known only | A jump stub into .text1 (0x3b070e0); not followed. | finding
  - unnamed, at 0x3c85e0 | 0x3c85e0 | .ecode | Menus | known only | A jump stub into .text1 (0x43a8ed0), where SetPartyMemberAwakened's wrapper 0x910610 goes; not followed. | finding
  - unnamed, at 0x412950 | 0x412950 | .ecode | Menus | known only | Reads as a bond's rank-up step: maps a follower label to its ID (0x41c6f0), sets the rank one higher (0x3b0610), then calls 0xf5bc30 with it. | finding; [NEEDS VERIFICATION] section

For #625, after [archetype-learned-slots-and-awakening-static.md](archetype-learned-slots-and-awakening-static.md).
Chapter 1's awakening doesn't reach `LearnClass` (`0x389c70`) in readable code. Each of the five field scripts that
name `SetPartyMemberAwakened`, chapter 1's mine (`f_0151_003`) among them, calls `JoinParty`, `SetPartyMemberAwakened`
and `FldPresetCharaArchitype` together (the sixth, the title's `title_alpha2.cnut`, doesn't name
`FldPresetCharaArchitype`), and `FldPresetCharaArchitype` fills the member's archetype slots through
`0x3899c0`, a jump stub into `.text1`, never through `LearnClass`. `SetPartyMemberAwakened` itself ends in a jump stub
into `.text1`. So the mod now hooks `FldPresetCharaArchitype` (`PresetArchetypeListener`) and hands each class the
member gained to the same line. Whether `.text1` also calls `LearnClass` here can't be read; if it does, the line names
the class once, since a burst names each class once.

Two of `LearnClass`'s three callers loop over members 1 to 19 (all but 10) and learn the same class for each one that
lacks it, so one gain is a burst of calls, one per member; the mod's line joins a burst into one line and one sound.
The third caller, the script function `AcquireClass`, is named by one of the 2,191 scripts in `base.cpk`, after event
`e13_002_001`. Whether that late call is an awakening is `[NEEDS VERIFICATION]` in the game. Other archives weren't
searched.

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
  `0xf5bc30`'s other caller, `0x412950`, reads a follower label from its argument, maps it to the follower's ID with
  `0x41c6f0` (which indexes the `follower_` label table and logs `Follower label NOT exist` on a miss), sets that
  follower's rank one higher with `0x3b0610`, then calls `0xf5bc30` with the follower and the new rank. That backs
  reading the row as a bond. `0x412950`'s own callers are two data references, `0x279f8e0` (no RTTI class) and
  `0x14c22814`, past `.text1`'s start and not followed.
- **The awakening.** In each of the five field scripts naming `SetPartyMemberAwakened` (`f_0151_003`, `door_0153_003`,
  `f_0155_002`, `fini_0156_009`, `f_0157_007`), it sits beside `JoinParty` and `FldPresetCharaArchitype`, before or
  after a `SeqCallEvent`. `FldPresetCharaArchitype` (`0x906e10`, whole, `ecx` the member) loops classes 1 to `0x3a`;
  for each it reads an entry of a per-member row (`0x5574a0` on a global table) and skips the class when it is -1. If
  the member's slots already hold the class (`0x38a910`, the same slot scan `LearnClass` does) it keeps that slot,
  otherwise it calls `0x3899c0(member, class)`; then, when `0x389660` on the slot and the entry exceeds `0x38a240`, it
  calls `0x389520` with the difference. Reading the row as a preset and `0x389520` as raising the archetype's level
  is `[NEEDS VERIFICATION]`. It has no call to `0x389c70`.
  `0x3899c0` is a single `jmp` into `.text1` (`0x3b070e0`), so what it writes isn't read here; the hook compares the
  slots before and after the call instead. `SetPartyMemberAwakened`'s wrapper (`0x910610`) flips its second argument
  and jumps to `0x3c85e0`, which is itself a single `jmp` into `.text1` (`0x43a8ed0`), so the path stops there.
- **The other caller.** The sixth script naming `FldPresetCharaArchitype`, `scheduler/script/schedule_01_09.cnut`,
  calls it right after `JoinParty`, between events `e09_001_001` and `e09_002_001`, with no `SetPartyMemberAwakened`
  near it. So the hook also speaks when a member joins there, naming only classes the member lacked before; whether
  that join is an awakening is `[NEEDS VERIFICATION]` in the game.
- **The data reference.** `LearnClass`'s data reference, `0x14c1b9bc`, is past `.text1`'s start (`0x36c5000`), so it
  wasn't read.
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
   On 2026-12-20, with the section checked first (`.ecode` is `0x1000` to `0x17c0000`, `.text1` starts at
   `0x36c5000`): `decompile 0x412950`, `0x41c6f0`, `0x3b0610`; `disasm 0x906e10`, `0x910610`, `0x3c85e0`,
   `0x3899c0`; `decompile 0x38a910`, `0x389c70`; `callers 0x3899c0`, `0x3c85e0`.
2. `decompile 0xf5bc30`, `0xf5ba80`, `0xf5ac20`, `0xf2a730`, `0x389850`, `0xf034c0`.
3. `rtti` on the three data references (`0x14cb0d08`, `0x14c1b9bc`, `0x14cad42c`) finds no class; on 2026-12-20,
   `rtti 0x279f8e0` finds none either.

Scripts, .NET SDK 9.0, Git Bash from the repository root, `METAPHOR_GAME_EXE` set to the Steam install's exe, with
`cpk='dotnet run --project tools/Metaphor.CpkExtract -c Release -v q --'`:

1. `$cpk list base.cpk > out/625/list.txt` lists 96,883 files.
2. `cut -f2 out/625/list.txt | grep -iE '\.cnut$' | xargs -d '\n' -n 300 $cpk extract base.cpk --out extracted/625`
   extracts the 2,191 scripts.
3. `LC_ALL=C grep -rlaP '(?<![A-Za-z])AcquireClass' extracted/625` prints one file; the same for
   `SetPartyMemberAwakened`, `LearnRoyalClassOnPreviousRound`, `FollowerSetRank` and `FollowerUI_Start` gives the counts
   above. On 2026-12-20 the same for `FldPresetCharaArchitype` prints six: the five awakening fields and
   `scheduler/script/schedule_01_09.cnut`.
4. `LC_ALL=C grep -aoE '[[:print:]]{3,}' <file> | grep -n -B10 -A4 <name>` shows the names around each call.
5. `dotnet run --project tools/Metaphor.SignatureCheck -c Release -- --bytes "$METAPHOR_GAME_EXE" 0x906e10 80`, then
   `--probes "$METAPHOR_GAME_EXE" tools/Metaphor.SignatureCheck/ui-component-probes.json`: `FldPresetCharaArchitype`
   matches once, at `0x906e10`.

Nothing in `.text1`, `.xcode` or `.xtext` is cited. Ghidra's `decompile` on the stubs `0x3899c0` and `0x3c85e0`
follows the jump into `.text1`; that output isn't used or cited.
