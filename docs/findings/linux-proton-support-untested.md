# Linux and Steam Deck support is unproven: Reloaded-II documents a Proton route, our speech path has no known Linux route

- **Game build:** `548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504` (Steam build 18330018), the
  build the mod targets; nothing was run on it, on Linux or on Steam Deck (desk research).
- **Method:** desk research from published docs and issue trackers (no game analysis, so no ADR 0002 row applies).
- **Sources:** [Linux, Proton and Wine sources](../raw-sources/linux-proton-research-2026-11-29.md)
- **Functions:** none

Reloaded-II documents a Proton route, so loading the mod may work. The mod's speech does not reach a Linux screen reader
by any route we found in writing. Every statement about this mod on Linux is [NEEDS VERIFICATION] until someone tests it.
Players are told Linux is unsupported ([Troubleshoot](../players/how-to/troubleshoot.md)); issue #964 stays open.

## Evidence

Each question: setup and versions read, what the sources say, and what was tested (nothing).

1. **Reloaded-II under Proton.** Setup: `Setup-Linux.exe` opened with Protontricks into the game's prefix, game run
   once first; Flatpak Protontricks on Steam Deck (Reloaded docs as saved, read 2026-11-29; the pages state no
   versions). It is documented and used for other games (Bloons TD5, Sonic Heroes in a SteamOS VM). One known
   Deck-class bug: the launcher's first-run window took no input on Proton Experimental and worked on Proton 9.0-1
   (issue 378, P5R, 2024). The documented fallback is Reloaded's ASI Loader with a `WINEDLLOVERRIDES` launch option.
   Nothing found says whether .NET code mods and hooks load under Wine, and no source covers Metaphor or a
   Denuvo-protected game; the maintainer calls WPF problems on Wine forks out of his hands. Tested: not tested.
2. **Speech.** Prism has Linux backends (Orca 49+, Speech Dispatcher, Spiel), but the mod's fixed backend list
   (ADR 0005) is NVDA, JAWS, ZoomText, OneCore, SAPI, and its pinned `prism.dll` is a Windows build. Under Wine none
   of those readers is present; SAPI and OneCore would need Wine's own voices, and no source we read says they speak
   through Speech Dispatcher. The only bridge found is nvda2speechd (2022, experimental, NVDA controller calls only,
   not tested with a game by its author), and the mod does not call the NVDA controller directly [NEEDS
   VERIFICATION]. Prism's `PRISM_BUILD_WINELIBS` option hints at an upstream Wine-to-Linux route; whether our pinned DLL
   has it is unknown. What Linux blind gamers use in practice rests on 2008 to 2022 mailing-list posts only. Tested: not
   tested.
3. **Installer.** Reloaded's legacy guide installs .NET Framework 4.8 with `winetricks dotnet48`, which hints a 4.8
   console exe may run in Wine, but no source says our `install.cmd`, PowerShell script or exe (ADR 0020) runs under
   Wine or Proton. Tested: not tested.
4. **Steam Deck.** Valve's beta Steam client has a screen reader for SteamOS devices (2025-06-19), described for the
   client's interface; no source says it reads a running Windows game or a mod. Reloaded's Deck route uses Flatpak apps,
   which implies Desktop Mode; its docs don't say. Orca in Desktop Mode is covered by no source read. Tested: not
   tested.

## Steps

A tester with Linux needs: the Steam game run once under a named Proton (try 9.0-1 and Experimental); Reloaded via
Protontricks as above; the mod's zip contents copied by hand (installer unproven); then check whether the log shows the
mod loaded, whether any speech is heard (with Orca or Speech Dispatcher running, and with Wine SAPI voices), and what
`winetricks` or `WINEDLLOVERRIDES` changes. Record distro, Proton, Reloaded and mod versions.
