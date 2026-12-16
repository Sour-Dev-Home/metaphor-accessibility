# Play a session as a new player

Before a release, play one session the way a new player does: the release installer, default settings, no dev mode, pad
only, to the first battle. `scripts/dev/new-player.ps1` moves the mod's own files out of the way first and puts them back
after ([#2095](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2095)).

## The commands

```powershell
pwsh scripts/dev/new-player.ps1 set-aside
pwsh scripts/dev/new-player.ps1 put-back
pwsh scripts/dev/new-player.ps1 status       # read-only: what is where, and what a stopped run left
```

Each ends with one line, `ok: ...` or `failed: ... - what to do`. Exit code 0 is ok, 1 is a refusal or a failure.
Run the same command again after any stop: it carries on and says where it was.

## What it moves

Two folders, whole, so a file the mod adds later is moved too. Both are found from Reloaded-II's own `ReloadedII.json`;
nothing else is read.

- **The mod's folder** in Reloaded-II's mods folder (`ModConfigDirectory`), the one whose `ModConfig.json` names the
  mod. It holds the installed mod and what a run or a session leaves beside it:
  `dev-mode.txt` ([ADR 0034](../../adr/0034-one-build-with-a-hidden-dev-mode.md)); the `opt-in-*.txt` files, including
  `opt-in-testing.txt`; `report-log.txt` and `report-log.previous.txt`; the dev-mode logs `message-log.txt`,
  `transcript.txt`, `trail.txt`, `speech-timing.txt` and `speech-timing.previous.txt`; the F8 recordings
  `recording-mark-<n>.mrec`; `mod-status.json`; `signature-scan.json`.
- **The mod's settings folder** (`ModUserConfigDirectory`, `User\Mods` beside Reloaded-II unless it names another,
  then `<mod ID>`), where the mod reads and writes: `settings.json` (the settings, the first-launch `welcomed` flag and
  the first-time tips heard, which the tip store writes through the settings file), `map-bookmarks.json` and
  `volume-before-duck.txt`. The sources are the constants named in each file's class (`ModSettings`, `MapBookmarks`,
  `VolumeDuck`, `ReportLog`, `DevModeLogs`, `ModStatusFile`, `SignatureScan`, `RecordingFile`) and `ModEntryPoint`,
  which passes `GetModConfigDirectory` to the settings, bookmarks and volume marker. Whether the loader's folder is where
  a real game run puts them is [NEEDS VERIFICATION] ([raw source](../../raw-sources/reloaded-ii-mod-config-directory-2026-11-16.md)).

## The order, and why nothing is lost

1. Copy each file to the aside folder, then check every file's SHA-256 against a list made before copying.
2. Only then delete the originals, one file at a time, and only a file whose bytes still equal the list.
3. `state.json` in the aside folder records the phase, so a stop leaves a state the next run reads.

The aside folder is `METAPHOR_ASIDE_FOLDER`, else a folder under your local application data. It is outside Reloaded-II's
folders, so an install or uninstall, which only touches those, can't reach it. It is refused if it is inside either folder.

`set-aside` run twice never overwrites the first copy: it refuses until you `put-back`. `put-back` first copies the
session's own files (the release install, its settings and logs) into `session-<time>` in the aside folder and checks
them, then restores the originals byte for byte, then moves the aside copy into `done-<time>`. Nothing in the aside
folder is deleted by either command; delete old `session-*` and `done-*` folders yourself when you no longer need them.

Both commands refuse while `METAPHOR` or `Reloaded-II` is running (matched by process name; no path is read).

## What it does not touch

The game's folder, the Steam library and the SEGA save folder are never read or written, and a folder whose path runs
through `steamapps` or `SEGA` is refused. **Saves are yours to handle by hand:** for a new-player session, move or back
up the SEGA save folder yourself before, and restore it after.

## The session

1. Quit the game and Reloaded-II. Run `set-aside`. The mod's folder and settings folder are gone, as on a new PC.
2. Handle the saves by hand (above).
3. Run the release installer from the release zip, as a player would: `install.cmd`, answering its questions, the sight
   question included. Don't run `session.ps1`: it would deploy a dev build with `dev-mode.txt`.
4. Start the game from Reloaded-II or Steam, with the pad only.
5. Listen for: the first-launch welcome once and not again on a second start; the settings the sight answer chose; the
   first-time tips said once each; that no dev key does anything. Play to the first battle.
6. Quit the game and Reloaded-II. Run `put-back`. The session's logs are in `session-<time>` (`mod`, `config`, and `extra-*` for places the mod had none at set-aside) in the
   aside folder, for reading later. Restore your saves by hand.

## What still differs from a new player's PC

`set-aside` removes only the mod's two folders. These stay as they are on your PC, and are not removed:

- Reloaded-II is already installed and has run, with its settings, its other mods and its `reloaded.sharedlib.hooks`
  mod, so the installer's Reloaded-II download and first-start steps are skipped.
- The .NET 9 Desktop Runtime and the Visual C++ Redistributable are installed.
- Reloaded-II's `AppConfig.json` for the game still lists the mod as enabled, and the game is already registered; a new
  PC has neither, so the installer's "add the game" step finds that work already done.
- The Installed apps entry and desktop shortcut from an earlier install may remain. `set-aside` doesn't look at them,
  and what the installer does with them was not run here.
- The Steam folder (the game's files, other mods installed there) and your saves.
- A screen reader and its settings, and the voices installed.

A session on a second Windows account, or a clean virtual machine, covers these; this tool does not.
