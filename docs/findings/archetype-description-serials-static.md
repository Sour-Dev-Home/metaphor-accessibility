# The Archetype Tree's descriptions are Academy_Message_2.msg, serials 10196 to 10255, one per ClassName position

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  and our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community mods do
  (the Debug message log of a by-ear session, read only)
- **Sources:** none, see Steps; builds on
  [`item-skill-message-serials-static.md`](item-skill-message-serials-static.md) and
  [`class-name-and-battle-item-tab-serials.md`](class-name-and-battle-item-tab-serials.md)
- **Functions:** none

For #933. `message/system/Academy_Message_2.msg` holds 60 messages, `Academy_Text_HELP_CLASS01` to `_60`, and its
range test in the exe's message-file table makes them serials 10196–10255. Message n is the description of the
archetype at `ClassName.msg` position n − 1, the one the tree's node looks up after its name. The study requirements
other than archetypes are not pinned.

## Evidence

- **The range tests.** This note's entry addresses are 8 bytes before the
  [nearby names note](field-nearby-unit-names-static.md)'s: there the path pointer is `+0x0` and the serial test
  `+0x18`, here `+0x8` and `+0x20`, as in the [item and skill note](item-skill-message-serials-static.md).
  `Academy_Message_2.msg`'s table entry is at `0x27b3978`, its test at `0x9f4be0`:
  `8D 81 2C D8 FF FF` (`lea eax,[rcx-0x27d4]`, 10196), `83 F8 3B` (`cmp eax,0x3b`, 60 messages). `Academy_Message_1.msg`'s
  entry is at `0x27b38a8`, its test at `0x9f4bd0`: `8D 81 55 D8 FF FF`, `83 F8 28`, so 10155–10195 (41 messages), right
  before. `ClassProfile_Message.msg` (`0x27b2e18`) has no test (its `+0x20` is 0): it isn't fetched by
  serial.
- **The compiled files.** In the Debug `message-log.txt` of the by-ear session of 2026-11-23 evening (mod 4d936b2 Debug,
  local, not committed: it holds the game's text), `Academy_Message_2.msg` compiles at 2215250 ms and 2382677 ms, not at
  start-up, with 60 messages labelled `Academy_Text_HELP_CLASS01` to `_60` in order, and `Academy_Message_1.msg` with 41.
  The unused `ClassName` slots (bodies that are their own label: positions 8, 22, 23, 34, 37, 42, 46, 50, 54, 59, 60,
  from 1) are unused `Academy_Text_HELP_CLASS` slots too, except 8; 13, 41 and 43 have a name but no description. Read
  by position, each description fits its archetype: 1 (`ClassName_01_01`) is the Seeker's Wind magic and healing, 4
  (`ClassName_02_01`) the Mage's Fire, Ice and Electric.
- **The tree's lookup.** The same log's tree nodes each fetch their archetype, then `lookup id=55` with label serial −
  1082, the archetype's `ClassName` position from 0 ([class names note](class-name-and-battle-item-tab-serials.md)). The
  file compiles again at 2382677 ms, before the tree opens (2385097 ms). Its first compile, at 2215250 ms, comes as the
  camp's Equipment list opens (2215302 ms), whose `lookup id=55` at 2215580 ms is not the tree's: the Equipment list
  looks it up too. A lookup's id is its file's entry index in the table, whose entries are `0xd0` apart
  ([nearby names note](field-nearby-unit-names-static.md): `MapName.msg` is entry 3 and `lookup id=3`; that note marks
  the rule `[NEEDS VERIFICATION]` beyond its files). Counted from `CharaName.msg`'s entry (`0x27b0cc8`),
  `Academy_Message_2.msg`'s (`0x27b3978`) is entry (0x27b3978 − 0x27b0cc8) / 0xd0 = 55, so the tree reads
  `Academy_Message_2` at the archetype's position `[NEEDS VERIFICATION]` for entry 55. The mod doesn't rest on the id:
  it reads the message at the archetype's position and checks its label.
- **What's open.** `Academy_Message_1`'s first eight messages, `Text_LEAF_KAIHOUJYOKEN_01` to `_08`, name requirement
  kinds ("Protagonist Level", "Follower Rank", the virtues). The 2026-11-23 log has no `lookup id=54` and no fetch of
  10155–10195, so how the tree says a non-archetype requirement is `[NEEDS VERIFICATION]`.

## Steps

`tools/Metaphor.SignatureCheck` (this repository at the commit that adds this note), on the build above, 2026-12-05:

1. List the exe's `message/*.msg` path strings; take `Academy_Message_1`, `Academy_Message_2` and `ClassProfile_Message`.
2. Find each table entry as the earlier note did, by the 8-byte pointer to the path string (a throwaway script kept
   outside the repository), then `--bytes <exe> 0x27b3970 0x30` and `--bytes <exe> 0x27b2e10 0x50` for the entries.
3. `--bytes <exe> 0x9f4be0 16` and `--bytes <exe> 0x9f4bd0 16`: the range tests above.
4. In the session's `message-log.txt`, list the labels after each `compile … Academy_Message_2.msg` and the
   `lookup id=55` lines.

Nothing in `.text1`, `.xcode` or `.xtext` was read.
