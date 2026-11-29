# Linux, Proton and Wine sources for #964

- **Source:** the URLs listed per section, read with a web fetch tool that returns a summary of each page, so the
  text below is a summary, not a verbatim copy. Re-read the URL before relying on exact wording.
- **Saved:** 2026-11-29
- **Game build:** none (no game involved; none of this was run against Metaphor or this mod).

## Reloaded-II Linux guide (current)

URL: https://reloaded-project.github.io/Reloaded-II/LinuxSetupGuideNew
- Minimal setup for one Steam game, one Reloaded instance per game. The game must be installed in Steam and launched
  once so Protontricks can see it.
- Install Protontricks (Flatpak route for Steam Deck), download `Setup-Linux.exe` from Reloaded's latest release,
  right-click it, "Open with Protontricks Launcher", pick the game. No GUI; it downloads about 140 MB and installs four
  runtimes plus Reloaded.
- Add the game in Reloaded by its Steam library path (a `Z:` path in Wine; `E:\steamapps\common\` for an SD card).
- Optional: auto-inject Reloaded when launching through Steam via the ASI Loader step in the legacy guide.
- Plain Wine works but Protontricks is recommended when the game runs through Proton.

## Reloaded-II Flatpak page

URL: https://reloaded-project.github.io/Reloaded-II/LinuxSetupGuideNewExtra
- Install Flatseal and Protontricks as Flatpaks (for example from Discover); give Protontricks filesystem access in
  Flatseal; optional shell aliases for `protontricks` and `protontricks-launch`. No Desktop Mode or troubleshooting text.

## Reloaded-II Linux guide (legacy)

URL: https://reloaded-project.github.io/Reloaded-II/LinuxSetupGuide
- Wine: `winetricks dotnet48`, then `Setup.exe` (or `--nogui`); manual route installs the Visual C++ runtimes and the
  .NET 5 Desktop Runtime in Wine.
- ASI Loader: launcher, Edit Application, Advanced Tools & Options, Deploy ASI Loader; then
  `WINEDLLOVERRIDES="winmm=n,b" %command%` as the Steam launch option (the DLL name depends on what the launcher
  deploys; the guide's example shows `VERSION.dll` in one place and `winmm` in the override).
- Proton prefix: run the game once, `export WINEPREFIX=.../compatdata/<APPID>/pfx`, `wine Setup.exe
  --dependenciesOnly`, symlink `Reloaded-Mod-Loader-II` so settings are shared.
- Known issues: native .NET can shadow Wine's (`DOTNET_ROOT= wine Reloaded-II.exe`); the installer window may not
  render but still completes; Wine hides dot folders; rerun `--dependenciesonly` after each yearly runtime upgrade.
- Tested games named: Bloons TD5 on Proton; Sonic Heroes in a HoloISO (SteamOS 3.0) VM. No formal list.

## Reloaded-II issue 378 (SteamOS)

URL: https://github.com/Reloaded-Project/Reloaded-II/issues/378 (opened 2024-05-16, closed 2024-07-13)
- On SteamOS under a Protontricks prefix for P5R, the first-run tutorial window took no input. The maintainer said the
  launcher is WPF, so he can do little about problems on Wine forks, and suspected a Proton Experimental regression.
  Switching to Proton 9.0-1 fixed it for the reporter.

## Reloaded-II issue 349 (not Linux)

URL: https://github.com/Reloaded-Project/Reloaded-II/issues/349
- Windows (Game Pass) report of "Failed to Load Reloaded-II"; closed stale, no cause found. Listed only so nobody
  mistakes it for a Linux blocker.

## Prism (our speech library)

URL: https://github.com/ethindp/prism (README, minimum system requirements; latest release tag read 2026-11-29: v0.18.4;
we pin v0.18.3, ADR 0005)
- Linux backends: Orca (needs Orca 49 or later), Speech Dispatcher (loads `libspeechd.so.2`), Spiel, Clipboard.
- "No backend's software needs to be installed for Prism to load; a backend is simply unavailable if what it needs is
  missing."
- Only Wine mention: build option `PRISM_BUILD_WINELIBS`: "For x86 targets, generate winelibs for communicating to
  Linux backends when running under Wine/Proton." It requires a Linux or BSD host. Our pinned `prism.dll` is a
  prebuilt Windows DLL; whether it includes that is not known.

## nvda2speechd

URLs: https://lists.gnu.org/archive/html/speechd-discuss/2022-06/msg00000.html (2022-06),
https://github.com/RastislavKish/nvda2speechd
- A Rust library copying the `nvdaControllerClient` DLL interface (four functions); under Wine it connects to a Linux
  server that forwards to Speech Dispatcher. The author calls it "just an experiment" and had tested only a simple
  binary editor, not a game. A search summary of the same mailing-list thread (not read directly) reports one tester
  with a Blind Game Toolkit game working and another with no speech and Wine SAPI errors; `winetricks -q speechsdk`
  was suggested. [NEEDS VERIFICATION]

## Other accessibility threads (search results, not read in full)

- Orca list, 2012-06: accessible blind games are often VB6 plus SAPI 5, so Linux users need Wine.
  https://mail.gnome.org/archives/orca-list/2012-June/msg00451.html
- blinux-list 2011-01, "Running self-voicing games under Wine":
  https://listman.redhat.com/archives/blinux-list/2011-January/007713.html (host unreachable from the research
  machine; only a search snippet was seen). [NEEDS VERIFICATION]

## Steam Deck screen reader

URL: https://www.engadget.com/gaming/steam-adds-more-accessibility-features-181606704.html (2025-06-19)
- Valve added a screen reader to the Steam beta client for SteamOS devices (Steam Deck, Lenovo Legion Go S), with
  volume, rate and pitch settings. The article does not say whether it works in Big Picture on other systems, and does
  not say it reads a running game.
- https://www.gamingonlinux.com/2026/01/valve-tweak-accessibility-categories-and-release-new-steam-update-with-controller-improvements-and-new-beta-ui
  (2026-01-23): adds a store tag "Playable without Vision"; no screen reader detail.

## Our own docs used

- ADR 0005: Prism backends the mod creates: NVDA, JAWS, ZoomText, OneCore, SAPI, from a fixed list.
- ADR 0020: installer exe targets .NET Framework 4.8, runs `install.ps1` as `install.cmd` does.
