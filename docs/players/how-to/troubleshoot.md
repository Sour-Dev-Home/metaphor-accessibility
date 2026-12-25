# Troubleshoot the mod

> **Draft for testers.** Nobody has checked these steps by ear with a screen reader yet. If one is wrong, say so in an
> issue.

Find your problem below. Nothing here needs a typed command: you open files and press keys. Each section ends with
where to report it.

Linux and Steam Deck aren't supported or tested yet; see [the research note](../../findings/linux-proton-support-untested.md).

## What the mod says when it loads

When the game starts, the mod speaks one of three messages once:

1. `Metaphor accessibility loaded`: the mod is running.
2. `This game version isn't supported yet; the mod is off`: your game build is one the mod doesn't know. See
   [The mod went quiet after a game update](#the-mod-went-quiet-after-a-game-update).
3. `Metaphor accessibility couldn't start; the mod is off`: any other failure. See
   [The mod did not load](#the-mod-did-not-load).

If you hear the first message, the install worked. Hearing nothing at all is the next section.

## No speech

You started the game and heard no message from the mod, or the mod stopped speaking. If you hear two short rings now and then, go to
[Two rings and no speech](#two-rings-and-no-speech).

1. Start the game from the desktop shortcut "Metaphor ReFantazio with accessibility", not from Steam. The
   install guide starts the game only from that shortcut.
2. Check that your screen reader is running before you start the game. The mod speaks through NVDA, JAWS or ZoomText,
   and through Windows' own voice when none of them is running. With NVDA, check that sleep mode is off in the game
   window: [Two rings and no speech](#two-rings-and-no-speech) gives the keys.
3. Press `T` while a dialogue line is on screen. The mod may be switched off: it says "Automatic speech on" or
   "Automatic speech off". `T` works only while a dialogue window is open.
4. Run the installer again, as in [Install the mod](install-the-mod.md#install-with-the-spoken-installer). It ends
   with the install check, which says what it found and what to fix first. Each line starts with "Pass", "Problem" or
   "Not checked". It checks, in order: Reloaded-II is set up; the mod is in its mods folder; the game is added and the
   mod turned on for it; the game's version is one the mod knows; the speech library, `prism.dll`, is in place; how the
   mod last started. It changes no file or setting beyond what the installer does, and reads nothing over the network.
   The last line names the first thing to fix.
5. If the check finds nothing wrong and the mod is still silent, [report it](#report-it).
6. If the only thing wrong is that a PlayStation or Switch pad does nothing,
   [use it through Steam Input](use-a-playstation-or-switch-pad.md).

## Two rings and no speech

The mod spoke before, now you hear nothing from it but two short rings, like an old telephone, now and then. The rings
mean NVDA takes the mod's lines but isn't speaking them.

1. The likely cause is NVDA's sleep mode, which silences NVDA in one program only. In the game window, press
   `NVDA+Shift+S`, or `NVDA+Shift+Z` on NVDA's laptop keyboard layout. NVDA then says that sleep mode is off.
2. If NVDA says sleep mode is on, it was off before: press the same keys again.
3. If it still doesn't speak, NVDA's speech may be off everywhere. Press `NVDA+S` until you hear NVDA talk.

The rings stop once NVDA speaks again. To turn them off, turn off "Lines not spoken sound" in the mod's settings menu,
in Sounds and volume.

## The mod did not load

You heard "Metaphor accessibility couldn't start; the mod is off", or the game starts but the mod does nothing.

1. Run the installer again and read what the install check says, as in "No speech", step 4. Fix the first
   problem it names, then run the installer once more.
2. Look at the newest file in `%APPDATA%\Reloaded-Mod-Loader-II\Logs\` (press `Windows+R`, type that folder name, press
   `Enter`). It lists the mod by its ID, `metaphor.accessibility`, and says why it failed to start: the lines starting
   with `startup:` say how each part of the mod started.
3. If Windows blocked the installer or its files, see
   [If Windows says the file is from the internet](install-the-mod.md#if-windows-says-the-file-is-from-the-internet).
4. Your antivirus may have quarantined one of the mod's files, which stops the mod from loading. On Windows 11, open
   Windows Security (press `Windows`, type `Windows Security`, press `Enter`), choose "Virus and threat protection",
   then "Protection history". Look for an entry naming `metaphor.accessibility` or Reloaded-II. If you downloaded the
   mod from the releases page and checked it ([Check a download](check-a-download.md)), open the entry and choose
   "Restore" from its Actions. With another antivirus, look in its quarantine list instead. Then run the installer
   again so the install check confirms every file is back, and [report it](#report-it) so we can ask the antivirus
   maker to fix the false alarm. Don't turn your antivirus off or add exclusions for the mod.
5. [Report it](#report-it).

## The mod went quiet after a game update

The mod pins every patch to one game build. After a game update the build changes, and the mod then does nothing at all,
on purpose, rather than guess: the game runs as normal, with no speech from the mod.

1. If the game has just updated, this is the likely cause. The mod usually says "This game version isn't supported yet;
   the mod is off" when it loads. You may hear nothing if the game's update also changed what the mod needs for speech.
2. The install check says whether the game's version is one the mod knows (see "No speech", step 4).
3. Nothing you can change makes the mod work on the new build. It needs a new release. Check the
   [releases page](https://github.com/Sour-Dev-Home/metaphor-accessibility/releases), and when there is a newer
   version, run its installer. The title screen also says "Mod update available:" when there is one (`v0.1.0` says "A newer version of the mod is available:"),
   unless you turned the check off ([turn off the update check](turn-off-the-update-check.md)).
4. [Report it](#report-it) if no newer release exists, so we know a build needs checking.

## Report it

Use the Alpha feedback form on the project's issues page. Steps: [Report a problem](install-the-mod.md#report-a-problem).
It attaches `report-log.txt`, which the mod writes fresh each game start, with no game text and your user name
replaced, so copy it before you start the game again. If the game closed on its own, add Windows' record of the crash:
[Find crash details](find-crash-details.md).
