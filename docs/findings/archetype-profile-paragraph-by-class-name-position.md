# An archetype's "how it plays" paragraph is ClassProfile_Message message n at ClassName position n from 1

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do (the Debug `message-log.txt` of the by-ear session of 2026-12-15 evening, read only, local, not committed: it
  holds the game's text)
- **Sources:** none, see Steps; builds on [`archetype-description-serials-static.md`](archetype-description-serials-static.md)
  and [`class-id-is-class-name-position.md`](class-id-is-class-name-position.md)
- **Functions:** none

For #2027. `message/system/ClassProfile_Message.msg` compiles once, at start-up (10500 ms, id 42), with 60 messages
labelled `ClassProfile_01` to `ClassProfile_60`; `ClassName.msg` (10468 ms, id 5) has 60 messages in the same session.
Message n of the first is the paragraph on how the archetype at the second's position n (counted from 1, so the class ID)
plays. The game doesn't fetch it by serial; the mod reads it by label from the compiled file.

## Evidence

- **Both files hold 60 messages in order.** Checked for every position with `awk` over the log's compile blocks and a short Python 3 script kept outside the repository.
- **Used positions agree: 46 of 46.** Each position whose profile has text is an archetype whose name is not a
  placeholder; in 36 the paragraph names the archetype, in 10 it names the archetype's line and tier ("Adept Mage",
  "Elite Knight") or, for the four "Royal" ones, the character whose way of life it embodies (Strohl, Hulkenberg, Heismay,
  Junah, Eupha, Basilio), matching the line the name's `ClassName_<line>_<tier>` label gives.
- **Unused positions agree.** The 14 positions whose profile body is its own label (8, 13, 22, 23, 34, 37, 41, 42, 43,
  46, 50, 54, 59, 60) include all 11 whose name body is its own label (8, 22, 23, 34, 37, 42, 46, 50, 54, 59, 60); 13, 41
  and 43 have a name but no paragraph. No position has a paragraph and no name.
- **The page.** The paragraph is drawn on the details page at 315577 ms (Mage, position 4) and 435842 ms (Seeker,
  position 1) of the same session.

## Steps

1. In the session's `message-log.txt`, find the `compile id=5 path=EN/message/ClassName.msg` and
   `compile id=42 path=EN/message/system/ClassProfile_Message.msg` lines and list each file's labels and first lines.
2. Pair them by order and compare each paragraph with its name and its `ClassName_<line>_<tier>` label.
