# Pad libraries and Steam Input setup: licences, versions, and what Steam documents

- **Source:** `gh api` on each repository (licence, latest release, last push) and the Steam partner documentation
  pages named below, read through a page fetcher on 2026-11-29. Read as data.
- **Saved:** 2026-11-29
- **Game build:** none. Library and Steam facts only.

## Libraries (GitHub API, 2026-11-29)

| Project | Repository | Licence | Latest release / activity |
| --- | --- | --- | --- |
| SDL | libsdl-org/SDL | Zlib | release-3.4.20, 2026-11-03 |
| SDL_GameControllerDB | mdqinc/SDL_GameControllerDB | Zlib (repository page) | pushed 2026-11-26 |
| HIDAPI | libusb/hidapi | choice of three: BSD-3-Clause, GPL-3.0, original (LICENSE.txt) | hidapi-0.16.0, 2026-11-15 |
| SDL3-CS (C# bindings) | ppy/SDL3-CS | MIT | pushed 2026-10-02; no GitHub release |
| SDL2-CS (C# bindings) | flibitijibibo/SDL2-CS | NOASSERTION in the API | pushed 2024-06-28 |

The fetched SDL page did not state its gamepad coverage (PlayStation, Switch Pro, rumble over HID). That is
`[NEEDS VERIFICATION]` against SDL's own gamepad documentation. HIDAPI's page lists a Windows backend over `hid.dll`.

## Steam Input (partner docs, `features/steam_controller` and `getting_started_for_players`)

- Steam Input covers "the Steam controller and all third party devices supported by the system"; the device list
  has Xbox 360, Xbox One, PlayStation 4 and Steam Controller pages, and no Switch page was seen.
- Player steps, for the PS4 pad only: Steam > Settings > Controller, tick the PlayStation 4 configuration support
  box with the pad plugged in; open the game's controller configuration (desktop: right-click the game, "Edit Steam
  Controller Configuration", shown only with a pad connected; Big Picture: Manage Game > Controller Configuration).
- Tools such as DS4Windows or InputMapper make Steam see an emulated Xbox 360 pad, with a warning.
- The pages say nothing about screen readers. Steam's footer links a separate accessibility FAQ
  (help.steampowered.com/faqs/view/10BB-D27A-6378-4436), not read.
- Not covered by what was fetched: PS5 and Switch Pro toggles, and whether Steam's controller UI is screen-reader
  accessible.
