# Sampled cue candidates for sound set 3 (#1619 item 9)

Draft for [ADR 0033](../../adr/0033-sampled-cues-from-free-licensed-sets.md). The first six shipped in #636 from
Kenney's Impact Sounds and Interface Sounds (files and changes in
`src/Metaphor.Core/licenses/sampled-sounds/kenney/SOURCE.md`); the rest are still unfetched. The objects' Interface
Sounds chime was dropped in #1713, heard as the pickup sound. After the 2026-12-05
by-ear pass the person sonar became a marimba note from VSCO 2: Community Edition (CC0, the same author as the
marimba row below; `src/Metaphor.Core/licenses/sampled-sounds/vsco-2-ce/SOURCE.md`).
Sources and licences: [survey](../../raw-sources/free-sound-sources-survey-2026-12-05.md) (2026-12-05).

**Every candidate is unheard.** Pack pages name no files, and the pitch column is a guess from the description
[NEEDS VERIFICATION]; measure it after the maintainer approves and the file is fetched.

## Fit with the music

The game's music is busy at 100 Hz to 1 kHz and relatively open at 2.5 to 4 kHz (from the
key and tempo notes and the cues-against-the-music section added in PR #1610). So pick short, soft-attack
sounds with energy near 2.5 to 4 kHz, avoid sustained low tones, and keep each under about 0.3 s so they don't tire.

## Candidates

Licence for all Kenney rows: CC0, author Kenney. "File" is chosen by ear later.

| Cue | Candidate | Source and URL | Licence, author | Timbre | Rough pitch |
|---|---|---|---|---|---|
| People | Interface Sounds, soft click or tick | Kenney `https://kenney.nl/assets/interface-sounds` | CC0, Kenney | Short, dry, rounded tick | 1.5 to 3 kHz |
| People | Marimba single note (needs a CC BY 4.0 credit) | Freesound `https://freesound.org/people/Samulis/sounds/255687/` | CC BY 4.0, sgossner | Warm mallet, 3 s tail (trim) | E5, ~660 Hz |
| Objects | Pleasing Bell Sound Effect | OpenGameArt `https://opengameart.org/content/pleasing-bell-sound-effect` | CC0, Spring Spring | Vibraphone-style bell | mid, 1 to 2 kHz |
| Objects | Interface Sounds, bell-like confirm | Kenney (as above) | CC0, Kenney | Short chime | 2 to 4 kHz |
| Exits | RPG Audio, door or wood foley | Kenney `https://kenney.nl/assets/rpg-audio` | CC0, Kenney | Low wooden knock | 200 to 500 Hz |
| Exits | 35 wooden cracks/hits | OpenGameArt `https://opengameart.org/content/35-wooden-crackshitsdestructions` [URL NEEDS VERIFICATION] | CC0, Independent.nu | Wood hit | 300 Hz to 1 kHz |
| Items/pickups | Item Pickup / Key | OpenGameArt `https://opengameart.org/content/item-pickup-key` | CC0, Musheran | Small bright pickup | 1.5 to 3 kHz |
| Items/pickups | Plingy Coin | OpenGameArt `https://opengameart.org/content/plingy-coin` [URL NEEDS VERIFICATION] | CC0, Fupi | Nasal coin ping | 1.5 to 3 kHz |
| Items/pickups | Level up, power up, coin get (13) | OpenGameArt `https://opengameart.org/content/level-up-power-up-coin-get-13-sounds` | CC0, WobbleBoxx | Dings and short jingles | 1 to 4 kHz |
| Enemies | Impact Sounds, dull thud | Kenney `https://kenney.nl/assets/impact-sounds` | CC0, Kenney | Dull, short thump | 80 to 300 Hz |
| Enemies | Thwack Sounds | OpenGameArt `https://opengameart.org/content/thwack-sounds` | CC0, AntumDeluge | Hit on a surface | 100 to 400 Hz |
| Squad Battle in reach | Digital Audio, short laser/blip | Kenney `https://kenney.nl/assets/digital-audio` | CC0, Kenney | Bright electronic blip, distinct from the pickup | 2 to 4 kHz |
| Squad Battle in reach | Interface Sounds, rising two-note | Kenney (as above) | CC0, Kenney | Brief up-chirp | 1 to 3 kHz |
| Walls | Impact Sounds, soft tap | Kenney (as above) | CC0, Kenney | Muted knock | 150 to 400 Hz |
| Walls | Click (qubodup) | OpenGameArt `https://opengameart.org/content/click` | CC0, qubodup | Dry click | 1 to 3 kHz |
| Sight zone | Sight sounds from Grim Dark | Arcana notes, GD `assets/audio/hazards/` at `1cbe1732e9` | Zlib, Austin Hicks | Synthesized sizzle (noise) | broadband, 260 Hz base |
| Sight zone | Sci-fi Sounds, soft hum or sweep | Kenney `https://kenney.nl/assets/sci-fi-sounds` | CC0, Kenney | Airy sweep | 500 Hz to 3 kHz |
| Beacon/guide | Sonar ping | OpenGameArt `https://opengameart.org/content/sonar-ping` | CC0, Spiceman | Submarine ping | 1 to 2 kHz |
| Beacon/guide | Sonar sweep beep | Freesound `https://freesound.org/people/SamsterBirdies/sounds/539957/` [licence NEEDS VERIFICATION; search said CC0] | CC0?, SamsterBirdies | Soft sweep beep | 1 to 3 kHz |
| Menu edges | UI Audio, switch or click | Kenney `https://kenney.nl/assets/ui-audio` | CC0, Kenney | Hard-edge click | 1.5 to 4 kHz |
| Menu edges | Interface Sounds, low click | Kenney (as above) | CC0, Kenney | Dull click | 500 Hz to 1.5 kHz |

Counts: people 2, objects 2, exits 2, items 3, enemies 2, Squad Battle 2, walls 2, sight zone 2, beacon 2, menu edges 2.

## Top picks (before listening)

People: Kenney Interface Sounds soft tick (CC0, no credit). Objects: Pleasing Bell. Beacon: Spiceman's sonar ping.

## Rules carried over

Danger cues keep their meanings (enemy and wall tones stay low and dull; reach and pickups stay bright and rising).
Generated sets 1 and 2 stay as the fallback.
