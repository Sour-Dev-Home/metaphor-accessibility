# A `<V n>` tag shows message variable slot n, and `<CLASS 65535 0>` the archetype in slot 0, and drawing empties the slot

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Opening the shipped executable in a disassembler as-is, accepting that protected parts may be unreadable;
  reading the game's data files from `base.cpk` offline; and our own Reloaded-II mod reading the running game's memory
- **Sources:** none, see Steps; builds on
  [`battle-banner-name-variable-static.md`](battle-banner-name-variable-static.md) (the slots),
  [`item-and-attribute-tags-read-message-variables-static.md`](item-and-attribute-tags-read-message-variables-static.md)
  and [`class-name-and-battle-item-tab-serials.md`](class-name-and-battle-item-tab-serials.md)
- **Functions:**
  - MsgTagValue | 0xa00840 | .ecode | Messages and Text | known only | Writes slot n's value for `<V n>` and empties the slot. | finding
  - MsgTagRunTimeValue | 0xa00c70 | .ecode | Messages and Text | known only | Turns a tag number from 65535 down to 65530 into slot 0 up to 5 and writes its value. | finding
  - MsgTagClass | 0x9ff190 | .ecode | Messages and Text | known only | Writes an archetype's name for a `CLASS` tag. | finding
  - ClassNameSerial | 0xa018c0 | .ecode | Messages and Text | known only | An archetype's number to its name's serial, 1082 plus its place in `ClassName.msg`. | finding
  - MsgVariableTakeInt | 0x9fd950 | .ecode | Messages and Text | known only | Returns a slot's int and sets its tag to 0. | finding
  - MsgVariableTakeSerial | 0x9fd9e0 | .ecode | Messages and Text | known only | Returns a slot's serial and sets its tag to 0. | finding
  - MsgSetVariableINT | 0x90cc00 | .ecode | Messages and Text | known only | Script function: puts an int in slot n (tag 1). | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; finding
  - MsgClearVariable | 0x90be30 | .ecode | Messages and Text | known only | Script function: empties slot n. | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; finding
  - AcademiaLearnTalk_SetVariableBufferClass | 0x903300 | .ecode | Messages and Text | known only | Script function: puts an archetype's name serial in slot n (tag 2). | docs/raw-sources/squirrel-script-functions-all-2026-11-16.md; finding

For #1974. The price in "… MAG is required to channel the …" is the int in slot 1, and the archetype is slot 0: an
archetype number (tag 1) in that question, a name serial (tag 2) in "The … Archetype has awakened!". The game empties a
slot as it draws the tag, so the mod reads the slots as the line is asked for or shown, never later.

## Evidence

- **`<V n>`.** `0xa00840` takes the slot number and branches on the slot's tag byte: 1 writes the int as text, 2 the
  message with that serial, 3 the string, and 4 text already
  in the game's character codes. Each branch then sets the tag to 0, through `0x9fd950` for an int and
  `0x9fd9e0` for a serial.
- **65535.** `0xa00c70` has a case for each of `0xffff` to `0xfffa`, giving slots 0 to 5, and empties the slot it read.
  This is the tag's reader the item and attribute finding didn't find. Ten functions call it, the readers of skill,
  condition, attribute, enemy, virtue and follower tags among them.
- **`<CLASS n f>`.** `0x9ff190` asks two helpers whether the number names a slot with an int (`0x9fe590`) or a serial
  (`0x9fe670`). An int goes through `0xa018c0`, as a fixed number does; a serial is used as it is. So a slot's int
  counts archetypes as the tag's own number does, from 1
  ([`placeholder-tags-name-file-positions.md`](placeholder-tags-name-file-positions.md)). The two helpers jump into
  protected code, so what they test is read off their callers `[NEEDS VERIFICATION]`; the session below agrees.
- **In play.** The maintainer's session of 2026-12-15 (main `9476d690`), `message-log.txt`, each slot as value/tag:

  | ms | Line shown | Slot 0 | Slot 1 |
  | --- | --- | --- | --- |
  | 1142354 | `MEScommon_AKADEMEIA_TUTORIAL_GURA_01` | `0x4/1` | `0x1f4/1` |
  | 1143688 | the next line | `0x4/0` | `0x1f4/0` |
  | 1162367 | `System_Academy_GET` | `0x43d/2` | `0x1f4/0` |

  Slot 1 is 500, the price. Archetype number 4 and serial `0x43d` (1085, 1082 plus 3) are the same archetype, the
  fourth name in the file, Mage, which both lines are about. The second row shows the emptied tags over the old values.
- **Before the request.** The question is spoken from the `MsgRequestSelectByName` hook, 2 ms before the window's call
  above. Neither that function nor `0x9ee5e0`, which it calls to open the window, is among the callers of the buffer's
  accessor `0x9e9740`, so the script has set the slots by then. That no function they call sets one is
  `[NEEDS VERIFICATION]` by ear, as is the order for a line asked for by `MsgRequestByName`. `fclSpotAcademiaMenu::vf8` (`0x506280`) shows the order in code: it sets slot 0, then
  calls `0x9ee5e0` with `MEScommon_AKADEMEIA_SECRET_BUY_00`, whose price is `<V 0>`.
- **Values stay when no line draws them.** A character's serial (`0x13/2`) stayed in slot 0 from 1166547 to 1345713 ms.
  So an archetype's serial has to be in `ClassName.msg`'s range.

## Where the tags are

In the English message files 211 messages have a `<V n>` and 52 a `<CLASS 65535 0>`, 260 in all. 65535 is the only
run-time number on a `CLASS` tag.

| Messages | `<V n>` | `<CLASS 65535 0>` | What the mod does |
| --- | --- | --- | --- |
| Akademeia, `common_0016_001_AKADEMEIA_01.msg` | 4 | 49 | Filled |
| Field, event, travel and demo lines: shop stock, bounty pay, quest rewards | 87 | 0 | Filled, but for strings |
| Battle banners, `jyokyo_help_Message.msg` | 42 | 0 | Names slot 0 itself (#739) |
| `System_Message.msg` | 72 | 3 | Filled when the dialogue window shows it |
| `System_Message_PC.msg` | 6 | 0 | Fallback words |

"Filled" means an int, or a serial in a file `MessageSerials` knows, in a line, a choice's prompt or its options. Strings
(tag 3) and tag 4 aren't read and say the fallback words. The town in "Back to the … inn" is a serial (`0x5c3f50`),
whose file is `[NEEDS VERIFICATION]`. Menu questions such as
`MainMenu_Equip_Archetype` are cleaned after the window has drawn them, so they say the fallback words.
`<CONDITION 65535 2>` (5 messages) and `<CONDITION 65534 2>` (1) are battle banners, whose reader (`0x9ff3d0`) has the
same form; the mod doesn't fill them.

## Steps

1. `scripts/dev/ghidra.ps1` (Ghidra 12.2) on the build's project: `callers 0x9e9740`; `decompile` of each address in the
   functions list, `0x9fe590`, `0x9fe670` and `0x506280`; `callers 0xa00c70`.
2. `grep "via=MsgWindowShowLine" message-log.txt` in the session's dev mode log (local, not committed). The hash is the
   MD5 of the label; the slots follow it.
3. The message files, extracted as in
   [read game data for findings](../contributors/how-to/read-game-data-for-findings.md): count the messages holding
   `<V \d+>` and `<CLASS 65535 0>` per file.
