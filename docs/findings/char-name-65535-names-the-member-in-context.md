# `<CHAR_NAME 65535>` names whichever member a line is about, not the protagonist

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018)
- **Method:** Our own Reloaded-II mod reading the running game's memory and hooking its functions, as those community
  mods do
- **Sources:** none, see Steps; builds on [`title-names-voice-tutorials-static.md`](title-names-voice-tutorials-static.md)
  (65535 as "none", a lead by analogy)
- **Functions:** none

For #107. The growth-page lines read as "name's …" after a battle are `<CHAR_NAME 65535>` in the master-bonus messages.
The same tag stands for a member or follower in 27 labels, the party menu's and the battle rewards' among them, so 65535 isn't
the protagonist's number. Which member the master-bonus lines mean, when no member reached rank 20 in that battle, is
`[NEEDS VERIFICATION]`. The mod keeps the "name" stand-in there.

## Evidence

The maintainer's Debug session of 2026-12-03 evening (main `c793b913`), `message-log.txt` and `transcript.txt`:

- At 2113623 ms the message window showed label hash `80056C584301FD378A5717D14925020E`, and at 2121946 ms
  `5166679498534970499D7D04C56F2486`. These are the MD5s (`MessageLibrary.LabelHash`) of `MES_MASTER_BONUS_001_000` and
  `MES_MASTER_BONUS_007_000`. Each was followed within 1 ms by `placeholder missing tag=CHAR_NAME
  args="65535"`.
- The two texts, from the log's message dump: `<CHAR_NAME 65535>'s mastery has resulted in continued growth!` and
  `<CHAR_NAME 65535>'s <COLOR 0>Max HP<COLOR -1> increased by <V 1>!`. All eight `MES_MASTER_BONUS_` messages carry
  `#SPEAKER_ID "1"` and `<NS>Protagonist<NE>`, whoever they're about, so the speaker doesn't say whom they mean.
- No `ArchetypeRankUps` line was logged in that battle. The session's one rank-up line, at 1598610 ms, is `unit=3 from=9
  to=10`, below rank 20 (`ArchetypeRank.Max`). So `GameNames.ContextMember`, set only when a member reaches rank 20
  (PR #1251), was empty.
- The transcript says the first line at 2113624 ms, before the results line (2119220 ms), right after "Your turn". The
  maintainer reports this page after most Chapter 1 fights (#107), so it isn't tied to reaching rank 20.
- `<CHAR_NAME 65535>` appears in 27 labels of the dump: the eight `MES_MASTER_BONUS_` ones, `System_Reward_battle_e_*`
  and `System_Reward_party_*` (a member's stat rises), `MainMenu_Party_*`, `System_Class_master_01` and
  `MES_Follower_General_Request_Choice_03`.

## Steps

1. With a Debug build, win a Chapter 1 battle that shows the growth page.
2. In `message-log.txt`, find `placeholder missing tag=CHAR_NAME args="65535"`. The `request via=MsgWindowShowLine` line
   just before it gives the label hash. Compare it with the MD5 of each `MES_MASTER_BONUS_00n_000` label.
3. Search the log for `ArchetypeRankUps` lines between that battle's start and the miss.

By ear, to settle whom the lines mean: when the growth page says "name's Max HP increased!", open the Party menu and note
whose Max HP rose since before the battle, and whose archetype is at rank 20 (mastered).

## Later reading (2026-12-05)

The maintainer's Debug sessions of 2026-12-01, 2026-12-01c and 2026-12-01d (same game build; the latter two on main `91885fd6` and `fdde5ae2`) replay one save. In each,
`MES_MASTER_BONUS_001_000` follows `rankup unit=6 archetype=2 from=19 to=20` (Eupha) in the same battle, after
`unit=3 from=9 to=10` and `unit=8 from=15 to=16` in earlier ones. The 2026-12-03 session logged that same `unit=3`
rank-up first, so its master-bonus lines likely mean the member who mastered there too, with the watch not having heard
the rise `[NEEDS VERIFICATION]`. So `<CHAR_NAME 65535>` with no member heard now asks who has reached rank 20 since the
battle's start wipe (`ArchetypeRankUps.MasteredSinceStart`), not the protagonist. These logs show the lines once per
session, after that mastery, not after most fights; if they come after a battle in which no one reached rank 20, they
still say "name", and whom they mean there stays `[NEEDS VERIFICATION]`.
