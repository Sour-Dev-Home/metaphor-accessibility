# metaphor-accessibility

Mods, tools and reverse-engineering notes for Metaphor: ReFantazio on PC.

[![CI status on main](https://github.com/Sour-Dev-Home/metaphor-accessibility/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Sour-Dev-Home/metaphor-accessibility/actions/workflows/ci.yml)
[![Latest release, pre-releases included](https://img.shields.io/github/v/release/Sour-Dev-Home/metaphor-accessibility?include_prereleases&label=latest%20release)](https://github.com/Sour-Dev-Home/metaphor-accessibility/releases)

> **Disclaimer:** this is a non-commercial, fan-made accessibility tool for blind and visually impaired players. It is
> not affiliated with, endorsed by or sponsored by ATLUS or SEGA.
>
> **Support:** if you'd like to support my time on this project, you can tip on [Ko-fi](https://ko-fi.com/soure).
> Tipping is entirely optional and gets you nothing extra: no early builds, no extra features, no priority requests.
> The mod is and stays free for everyone.

Status: early development. The newest download is the pre-release `v0.0.1-unstable.5` on the
[releases page](https://github.com/Sour-Dev-Home/metaphor-accessibility/releases); there is no stable release yet. The mod
reads the game's dialogue window aloud through a screen reader, with a spoken installer and a setting for voiced lines;
menu reading is in progress. Start with [the player docs](docs/players/README.md). Something wrong or silent? Follow
[report a problem](docs/players/how-to/install-the-mod.md#report-a-problem): a keyboard-only form, no contact details.

## How it works

Hooks in the game raise events, features turn those events into speech, and the speech goes to your screen reader.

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
