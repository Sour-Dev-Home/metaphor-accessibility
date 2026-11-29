# Unseen Desire 0.1.9, a screen-reader mod for Persona 5 Royal: release notes and what we can take

- **Source:** the release announcement for Unseen Desire 0.1.9 (the Testing version) by its author, Haru
  (heavenay.com), posted on Discord and relayed by the maintainer. Read as data. Only the announcement text was read:
  no zip, no code, nothing run or decompiled. heavenay.com/unseenDesire lists "Testing 0.1.9" as a download but
  posts no release notes (checked 2026-11-28). The post's date is not recorded; it was read on 2026-11-28.
- **Saved:** 2026-11-28
- **Game build:** none. It targets Persona 5 Royal (Steam), not Metaphor: ReFantazio. Only methods and design carry
  over.

Follows `unseen-desire-0.1.8-2026-11-25.md`. The site says "The mod is free, under the GPL-3.0 licence"; source as
recorded in 0.1.7. Ideas used from it are credited by name in `CREDITS.md`.

## 1. The release notes, verbatim

Only line breaks are changed, to fit the line length. The post opened with a Discord role mention, left out here.

I just released a new update for Persona 5 Royal
Unseen Desire 0.1.9:

This is the Testing version. If anything breaks badly, open the installer, choose Stable and go back. Your settings
and saves stay as they are.

### New

Descriptions of places: every area of the city, the hangout spots, every Palace and Mementos are described, and so are
most rooms of the Palaces and the streets of the big outdoor areas. When you walk into an area, you hear its
description once you can move, then the room's. Ctrl and Y (a controller: hold RT and press RB) says what the place you
are in looks like at any time. A few places change with the seasons, and you hear it when they do. In the mod menu,
"Place descriptions" sets how often a place's description is read by itself.

Y (a controller: hold RT and press LB) describes what is in front of you: the person talking, as their picture shows
them, and in the Metaverse the outfit you gave them; with nobody talking, the Shadow or the person you selected in the
scanner; with neither, the place. In a battle, the party member whose turn it is, in their outfit.

Characters: the first time a character's picture appears in a dialogue in an outfit, you hear how they look before
their line. In the mod menu, "Character descriptions" sets how often.

Shadows in the field are named by how they look: knight Shadow, in the Shadows list too.

Outfits: the Equip list says what an outfit looks like after its name, and has a Description row.

Confidants: a confidant's details page describes their portrait and their rank plate as the game draws it, with hearts
where it shows hearts. I, J, K and L read its rows.

Scenes outdoors say when rain or snow is falling, or when it is evening. The confidant and hangout scenes, which can
come on any day, no longer describe clothes, skies or seasons that may not be the ones on screen.

The day change describes the calendar's two pictures, last night's and today's, and the date names the special
weather: rainy season, heat wave, typhoon warning and the others.

Battle results: I, J, K and L read three rows: the money, how much you got and how much you have, the EXP, and the
items.

Pausing an anime cutscene says "Cutscene paused" and the key to skip it.

Controller buttons stop speech: a new setting in the mod menu, off at first. With it on, any button you press on your
controller stops what is being read; what the button itself brings up is still read. The triggers don't stop it.

Sound: close sounds now glide across as you pass them instead of jumping from ear to ear, and a sound a little off
straight ahead is already heard on its side. With 3D sound off, the far ear is now quieter, a little later and duller,
as a head hears it, instead of silent.

Story spots: more of them are listed in Bookmarks. A scene that starts from several places is listed once, by the
nearest. Where a story spot lies by the game's own Objective, walking to the Objective now takes you all the way into
it.

On the first school morning, Bookmarks marks the way on in Shibuya's underground walkway, Station Square, which was
easy to miss, and routes no longer go through gates the game keeps closed that morning.

### Fixes

Doors in the Palaces: the mod now asks the game whether a door is open or shut, so a door's sound is right even after
you've been to a safe room, and an auto walk stops in front of a shut door across its whole width instead of walking
into it.

Auto walk to a person now stops where the game lets you talk to them.

An All-Out Attack's finish is described for the member who actually finishes it.

The difficulty list keeps reading after you pick one and go back.

Leblanc's attic: the desk is listed once on the first night.

The second Palace: more of its places are named and described.

The third Palace: a walk no longer stops where nothing is in the way.

Persona and boss descriptions: many are rewritten to match the game's own pictures and texts

## 2. What we can take

Design ideas only. How any of it is built cannot be seen (no source). Filed in the 2026-11-28 triage.

- **Controller buttons stop speech (#1036):** opt-in, off by default; the press still reads what it brings up;
  triggers exempt.
- **Sound placement (#1035):** close sounds glide across instead of jumping; a slightly off-centre sound already leans
  to its side; with 3D off, the far ear is quieter, later and duller rather than silent.
- **Auto walk (#184):** ask the game whether a door is open; stop in front of a shut door across its width; stop
  where the game offers the talk.
- **Objectives (#652):** walking to the game's own Objective goes all the way into the story spot.
- **Descriptions:** places on entry and on a key, with a "how often" setting; a character's look the first time a
  picture appears in an outfit; scenes that can fall on any day avoid describing weather or clothes. Compare
  ADR 0027 (cutscene descriptions).
- **Battle results:** row keys over money, EXP and items.
