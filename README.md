# metaphor-accessibility

Mods, tools and reverse-engineering notes for Metaphor: ReFantazio on PC.

[![CI status on main](https://github.com/Sour-Dev-Home/metaphor-accessibility/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Sour-Dev-Home/metaphor-accessibility/actions/workflows/ci.yml)
[![Licence: GPL-3.0](https://img.shields.io/github/license/Sour-Dev-Home/metaphor-accessibility)](LICENSE)
[![Latest release, pre-releases included](https://img.shields.io/github/v/release/Sour-Dev-Home/metaphor-accessibility?include_prereleases&label=latest%20release)](https://github.com/Sour-Dev-Home/metaphor-accessibility/releases)

> **Disclaimer:** this is a non-commercial, fan-made accessibility tool for blind and visually impaired players. It is
> not affiliated with, endorsed by or sponsored by ATLUS or SEGA.
>
> **Support:** if you'd like to support my time on this project, you can tip on [Ko-fi](https://ko-fi.com/soure).
> Tipping is entirely optional and gets you nothing extra: no early builds, no extra features, no priority requests.
> The mod is and stays free for everyone.

Status: early development. The newest download is the stable release `v0.1.0` on the
[releases page](https://github.com/Sour-Dev-Home/metaphor-accessibility/releases): technically playable blind to the
first boss. The rest of chapter 1, to the arrival in Grand Trad, is still being worked on. The mod
reads the game's dialogue window aloud through a screen reader, with a spoken installer and a setting for voiced lines;
menu reading is in progress. Start with [the player docs](docs/players/README.md). Something wrong or silent? Follow
[report a problem](docs/players/how-to/install-the-mod.md#report-a-problem): a keyboard-only form, no contact details.

## What a blind player can do in chapter 1 today

Early development: only shipped features are listed. Features still in testing are off by default and tagged in
[the changelog](CHANGELOG.md).

- **Hear the story.** Dialogue and reply choices are read, with a key to repeat a line and a setting for voiced lines
  ([voiced lines](docs/players/how-to/change-how-voiced-lines-are-read.md)).
- **Walk the field by sound.** Sounds mark nearby people, objects and exits, walls, and bumping into something
  ([sound cues](docs/players/reference/sound-cues.md)).
- **Fight.** Each hit is said with its target and number, ambushes and banners are announced, and keys read the command
  wheel and the HP of enemies and party
  ([your first fight](docs/players/tutorials/your-first-hour.md#step-5-your-first-fight)).
- **Install it by ear.** A spoken installer does the setup ([install the mod](docs/players/how-to/install-the-mod.md)).

Not read yet: most menus. [Known issues](docs/players/reference/known-issues.md) has the rest.

## Demo

*Placeholder.* A 30 to 60 second recording of a screen reader reading dialogue and menus is still to come; it needs a
recording from the maintainer (#599). It will be linked here, not committed, so no game footage lands in the repository.

## How it works

The mod reads the game's memory and text, and speaks it through your screen reader (or Windows' own voice when none is
running). It also plays short sounds of its own, so you hear where things are and what happened before the speech ends
([ADR 0004](docs/adr/0004-announcements-and-transcript.md),
[ADR 0019](docs/adr/0019-sound-cues-generated-and-played-through-winmm.md)). The player docs start
[here](docs/players/README.md).

Underneath, hooks in the game raise events, features turn those events into speech, and the speech goes to your screen
reader.

```mermaid
flowchart LR
    G[Game] --> H[Metaphor.Hooks]
    H -->|events| F[Metaphor.Features.*]
    C[Metaphor.Composition] -.->|wires| F
    F --> S[Prism]
    S --> R[Screen reader]
```

In words: `Metaphor.Hooks` is the only layer that patches the game, and it passes on events. The feature projects
(`Metaphor.Features.*`, built on `Metaphor.Core`) decide what to say. `Metaphor.Composition` wires the features together
([ADR 0026](docs/adr/0026-a-plain-composition-project-wires-the-features.md)). Prism hands the text to your screen
reader ([ADR 0005](docs/adr/0005-prism-speech-backend.md)).

## Engineering highlights

- **Hooks check the game build first.** Every patch goes through the hook loader's build check
  ([ADR 0006](docs/adr/0006-hooks-through-reloaded-shared-hooks.md),
  [rule 8](docs/coding-standards.md#architecture-rules)).
- **Security review before commit.** Changes to the hook layer, scripts and guards need a stamped review
  ([security review](docs/contributors/reference/security-review.md)).
- **Guards against game content and personal information.** The checks block both from the repository
  ([content rules](docs/contributors/reference/checks.md#content-rules)).
- **Attested releases.** Every release zip is attested and rebuilt to compare
  ([supply chain](docs/contributors/reference/supply-chain.md), [cut a release](docs/contributors/how-to/cut-a-release.md)).
- **Architecture tests.** Tests fail when the layering rules break
  ([architecture rules](docs/coding-standards.md#architecture-rules)).

## What's here, and what isn't

- **Here:** our own code, and notes on the game's formats and engine, each pinned to the game build it was checked on.
- **Not here:** anything from the game itself (executables, archives, assets, decompiled code). You need your own copy of
  the game.

This project is single-player modding only. It doesn't touch online features, DRM or anti-tamper protection.

Metaphor: ReFantazio and related names are trademarks of their respective owners, used here only to say which game
this tool works with.

To contribute, start with the [start-here map](docs/contributors/README.md): the layout, the tool stack and the
workflow.

## License

Code is under [GPL-3.0](LICENSE). Docs (the Markdown files, including everything in `docs/`) are under
[CC BY 4.0](docs/LICENSE), except `docs/raw-sources/`, which holds copies of other people's work under their own terms.

- [CREDITS.md](CREDITS.md) lists the projects whose code, findings or ideas this one uses.
- `src/Metaphor.Hooks/SquirrelRegistrationListener.cs` follows a technique from MF.Toolkit (AGPL-3.0), credited in the
  file. It's a development-only hook that never ships in a release.
- The mod package ships third-party libraries under their own licences, each in `licenses/` with where its source is
  ([ADR 0005](docs/adr/0005-prism-speech-backend.md), [ADR 0006](docs/adr/0006-hooks-through-reloaded-shared-hooks.md)).
