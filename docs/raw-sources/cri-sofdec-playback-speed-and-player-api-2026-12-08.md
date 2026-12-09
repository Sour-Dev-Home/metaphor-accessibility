# CRI Sofdec (CRI Mana) manual: changing the playback speed, and the player API's speed, pause, timer and volume calls

- **Source:** the vendor's own manuals, CRI Middleware Co., Ltd.:
  - "再生速度の変更" (Changing the playback speed), CRI Sofdec native manual, Japanese:
    <https://game.criware.jp/manual/native/sofdec2/latest/usr_mech12.html>. The page footer gives "CRI Sofdec" and
    "1.9.1" and "last updated 2026-05-20".
  - "CriManaPlayer API", CRI Sofdec2 PC SDK manual, English:
    <https://www.criware.cn/sdk_manual/SOFDEC_pc/contents/group__MDL__MANALIB__PLAYER.html>, "Last Updated:
    2022-11-21". No library version is printed on the page.
  - Read with a web fetch; the Japanese quotes are the page's own, the English after each is our translation.
- **Saved:** 2026-12-08.
- **Game build:** none; these are the vendor's manuals, not the game. The game ships CRI Mana/PCx64 Ver.2.24.45
  (see [movie-playback-speed-and-tint-static.md](../findings/movie-playback-speed-and-tint-static.md)). Which manual
  version matches that library is not stated on either page, so every claim below is the manual's, not yet the game's.

## Changing the playback speed (`usr_mech12`, Japanese manual 1.9.1)

- Time stretch: 「タイムストレッチ機能を使用すると、音声付きムービーを再生する際に音声のピッチを変えずに再生速度を変更できます。」
  With time stretch, a movie with audio can change speed without changing the audio's pitch; without it the pitch
  follows the speed.
- Range: 「タイムストレッチ機能を使用する場合に可能な再生速度は0.5～2.0倍で、使用しない場合や音声をOFFにして再生する場合では再生速度に制限はありません。」
  With time stretch the speed is 0.5x to 2.0x; without it, or with audio off, there is no limit.
- Setup: setting `use_atomex_player` to `CRI_TRUE` in the player's config (`config.use_atomex_player = CRI_TRUE;`
  before `criManaPlayer_CreateWithConfig`) makes `criManaPlayer_SetSpeed` use the Atom library's time stretch.
- Mid-playback: 「音つきムービーの場合は再生途中からの速度変更はできません。」 For a movie with audio the speed can't be
  changed partway through playback. A movie without audio can call `criManaPlayer_SetSpeed` while playing.
- Timers: 「criMana_AdvanceManualTimer 関数や criManaPlayer_SetUserTime 関数で再生速度をコントロールすることができます。」
  Speed can also be controlled with the manual timer or the user time.
- Over-speed: 「早回しの上限値を超えて再生速度を設定すると、早回しは実現しないのにプレーヤーの時刻はその再生速度のまま進み続けるといった現象が発生します。」
  Above the fast-forward limit the player's clock keeps running at the set speed although the frames don't keep up.
- Cost: 「タイムストレッチの品質は高く設定するほどCPU負荷が高くなりますのでご注意ください。」 Higher time-stretch quality costs
  more CPU (set through `criAtomExPlayer_SetDspParameter` with `CRIATOMDSP_TIMESTRETCH_PARAM_QUALITY`).

## CriManaPlayer API (English PC SDK manual, 2022-11-21)

Signatures as the page prints them; quotes short.

- `void criManaPlayer_SetSpeed(CriManaPlayerHn player, CriSint32 speed_numerator, CriSint32 speed_denominator)`:
  "Specifies the movie playback speed as a rational number." "Call before the Mana player handle status is
  CRIMANAPLAYER_STATUS_WAIT_PREP." "the playback speed can be changed while the movie is playing" as long as the movie
  has no sound; "You cannot configure the speed settings while playing movies with sound." "Setting a speed that
  exceeds playback performance may cause video stuttering or audio dropout."
- `void criManaPlayer_Pause(CriManaPlayerHn player, CriBool sw)`: "If the argument sw is CRI_ON(1), then it will
  pause." "File reading and decoding stop will not occur immediately after this function is called." "Calling
  criManaPlayer_Stop will cancel the pause status." The entry doesn't say whether the audio pauses with it.
- `CriBool criManaPlayer_IsPaused(CriManaPlayerHn player)`: "Get play pause status."
- `void criManaPlayer_SetMasterTimerType(CriManaPlayerHn player, CriManaTimerType type)`: "Sets the timer type used in
  managing video frame time." Types: `CRIMANAPLAYER_TIMER_NONE` ("It does not synchronize video frame times."),
  `_SYSTEM`, `_AUDIO` ("synchronized to the audio time played by the main audio track"), `_USER` ("Synchronizes to the
  user's own timer specified by the application."), `_MANUAL`. "if there is no audio included in the movie to play
  back then it will synchronize with the system timer".
- `void criManaPlayer_SetUserTime(CriManaPlayerHn player, CriUint64 user_count, CriUint64 user_unit)`: "When pausing
  the movie, pause the user timer at the same time or do not call this function."
- `void criManaPlayer_AdvanceManualTimer(CriManaPlayerHn player)`: "Time will not advance if paused, even if this
  function is called." "Time (count value) will reset to zero when starting or stopping movie playback."
- `void criManaPlayer_SetVolume(CriManaPlayerHn player, CriFloat32 volume)`: "Sets the output sound volume of the
  movie's main audio track." "Specifying 0.0f will mute the sound."
- `criManaPlayer_GetAtomExPlayerByTrackId`: needs "CRI_TRUE in the use_atomex_player member of the
  CriManaPlayerConfig structure".
