# Free sound sources for sampled cues: Kenney, Freesound, OpenGameArt, Arcana (#1619 item 9)

- **Source:** pages read with WebFetch and WebSearch on 2026-12-05. No audio was downloaded. Each source's licence page:
  - Kenney: `https://kenney.nl/support` (licence statement); pack pages under `https://kenney.nl/assets/`.
  - Freesound: `https://freesound.org/help/faq/` (licence section); sound pages under `https://freesound.org/people/`.
  - OpenGameArt: `https://opengameart.org/content/faq` (refused, below); listings seen only through search results.
  - Arcana: [arcana-audio-origins-2026-11-23.md](arcana-audio-origins-2026-11-23.md) (its own raw source).
- **Saved:** 2026-12-05. Quotes are verbatim; the rest is summary.
- **Game build:** none (third-party sources; nothing here depends on a Metaphor: ReFantazio build).

## Kenney.nl (CC0)

- Support page: "all game assets on the asset pages are public domain licensed (CC0)"; "You're free to use them, even in
  commercial projects"; attribution is not required (optional).
- Audio category lists 10 packs: Casino Audio, Sci-fi Sounds, Interface Sounds, Impact Sounds, Voiceover Pack (Fighter),
  Voiceover Pack, Music Jingles, RPG Audio, Digital Audio, UI Audio.
- Pack pages show "CC0 License" and a file count, with no description and no file names (the files are in the zip, which
  was not downloaded): RPG Audio 50 (tags foley, rpg, footstep, weapon), Interface Sounds 100 (interface, click,
  button; 2020-02-11), Digital Audio 60 (space, laser), Impact Sounds 130 (impact, foley; 2019-12-19), Sci-fi Sounds
  70 (sci-fi, space, engine), UI Audio 50 (button, switch, click; 2012-10-07). Author: Kenney (the site's publisher).
- The version to pin is the zip's download date or hash, taken when the maintainer approves; none is pinned here.

## Freesound (filtered to CC0)

- FAQ: CC0 "you can do pretty much what you want with the sound" (you may not claim to be its author); Attribution
  means "you should always mention the original creators"; BY-NC forbids earning money, so it is excluded.
- Sound pages ask for a login to download; search results often show only a "Log in" or "verification link" page.
  Pages that did load show the licence per sound: Samulis/sgossner marimba E5 (`/people/Samulis/sounds/255687/`) is
  **CC BY 4.0**, not CC0, and is in the "Marimba Samples" pack (2014-11-24).
- Bulk download is steered to the Data Packs Portal rather than the API. Automated access partly refused: the licence
  of most hits could not be read.

## OpenGameArt

- `opengameart.org` returned HTTP 403 to WebFetch on both its FAQ and a content page: **refused**. The listings below
  come from search-result summaries only, so each licence is [NEEDS VERIFICATION] on the page before any use. Per those
  summaries, licences vary per item (CC0, CC-BY, CC-BY-SA, OGA-BY 3.0); only CC0, CC BY 4.0, Zlib and MIT qualify.
- Seen as CC0: "Pleasing Bell Sound Effect" (Spring Spring), "point bell" (sd_0, CC0 and OGA-BY 3.0), "Plingy Coin"
  (Fupi), "Item Pickup / Key" (Musheran), "Level up, power up, coin get" (WobbleBoxx), "Click" (qubodup), "Thwack
  Sounds" (AntumDeluge), "35 wooden cracks/hits/destructions" (Independent.nu), "sonar ping" (Spiceman), "60 CC0
  Sci-Fi SFX" (rubberduck), "Tick and Tock" (cemkalyoncu), "100 CC0 metal and wood SFX".
- Seen as not allowed: "Dings 0" (CC-BY-SA 4.0), "Thump" (CC-BY-SA 4.0), "Beacons" by dklon (CC-BY 3.0), "Thud
  Underfoot" (CC-BY 3.0), "Item SFX" (DavidW, CC-BY or OGA-BY). OGA-BY 3.0 and CC-BY 3.0 are not in the ADR's list.

## Arcana

Per the saved table, only the three `sight/` sounds (`hidden_left.wav`, `hidden_right.wav`, `zone.wav`; Grim Dark, Zlib,
Austin Hicks, commit `1cbe1732e9`) are "reuse with credit". The other 12 (`sonar/*`, `signals/shadow.wav`,
`walltones/2/*`, `review_*`) are "replace" or "unclear" and are excluded. The three are synthesized (dense impulses, a
sizzle at 260 Hz), so they are noise textures, not instrument timbres.

## Excluded

Sonniss GDC audio bundles: their licence forbids redistribution of the files (maintainer's note on #1619); their page
was not read here [NEEDS VERIFICATION of the exact terms]. Any BY-NC, BY-SA, OGA-BY or "free for personal use" item.
