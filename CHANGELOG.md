# Changelog

What changed for players, newest first. It lists only what you would notice in the game or the installer. How the mod
is built is in [the contributor docs](docs/contributors/README.md). The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

Lines tagged `[NEEDS VERIFICATION by ear]` have not been heard in the game with a screen reader yet. The maintainer
checks them in the first game session and removes the tag.

New entries wait as files in [changelog.d](changelog.d/README.md) until a release joins them under a version below.

## Unreleased

## 0.2.1 - 2026-12-30

### Added

- **Places in this area (testing: `nearbyPlaces`):** one more nearby category, reached with `]` and `[`, or `RB` with
  D-pad `Down` and `Up`: every door and exit of the area however far, with a town shop's kind and whether you have been
  through it. Step to one and press the guidance key to be guided there, for the shops the map shows only as icons.
  [#2525](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2525) [NEEDS VERIFICATION by ear]

### Changed

- **Doors and exits of the whole area, on for everyone (`areaOverview`):** `F3`, or `RB` and `X`, says the area's
  description and then each door and exit, nearest first, with where it leads and whether you have been through it; `6`,
  or `RB` and `Y`, says how much the whole area holds. A shop's door also says its kind: "Door to Old Anvil, weapon
  shop, 12 steps ahead, not visited". Doors more than 60 steps away and the ways out to other streets, "Exit to Low Street",
  were missing and are now listed and counted.
  [#2526](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2526) [NEEDS VERIFICATION by ear]
- **The area map's rows (testing: `areaMap`):** after "Map", its area and the closing button, the row the cursor is on
  is said with its place, and each row you move to: "Low Street, 2 of 6". Shops shown only as icons aren't said yet.
  [#2525](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2525) [NEEDS VERIFICATION by ear]

### Fixed

- **Key clash notices stay out of your way.** The mod no longer warns that one of its own default keys is also a game
  key. A clash you made yourself is said once, while you walk around and nothing else is being said, never in a menu
  (#2530). [NEEDS VERIFICATION by ear]
- **Narration cards aren't read over the narrator.** With voiced lines on auto and English voice, the mod no longer
  reads most day cards the narrator speaks; on a game-over line it says only the speaker's name. A count of days, which
  the voice leaves out, is said once the card closes. Two countdown cards are still read in full (#2528).
  [NEEDS VERIFICATION by ear]
- **No "Dead end" in front of doors or in shops (testing: `sidePaths`):** a dead end is no longer said where a door or a
  way out stands at the floor's end, nor in small rooms.
  [#2527](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2527) [NEEDS VERIFICATION by ear]

## 0.2.0 - 2026-12-29

### Added

- **Weather (testing):** with `hudDate` and `weather` on, the date ends with the weather, such as "rain" or "snow",
  as the game last worked it out, on loading, on each new day or time of day, and in "Where am I". #192
  [NEEDS VERIFICATION by ear]
- **Warning when lines aren't spoken (`sounds.linesNotSpoken`):** two short rings, like an old telephone, when NVDA
  takes the mod's lines but isn't speaking them, most likely because its sleep mode is on in the game window. Press
  `NVDA+Shift+S` there (`NVDA+Shift+Z` on the laptop layout) to turn it off. At most once a minute, until speech is
  back. [#2502](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2502) [NEEDS VERIFICATION by ear]
- **Flag a scene description as too early or too late.** The flag key (`8`, or `LT` and `RT` held, then `A`) has two
  more kinds: press it four times for too early and five for too late. Clearing the flag is now six presses, not four.
  ([#2494](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2494)) [NEEDS VERIFICATION by ear]
- **Fifteen early cutscenes now come with descriptions.** The mod ships descriptions for the movie before the title
  screen, for seven scenes early in chapter 1 ("chapter" is our word for a main mission) and for seven in the days after
  you first reach the capital, which have yet to be heard in the game. The four animated ones pause while an essential
  description is read, and Confirm (`Enter`, or `A` on the pad) lets them go on; `movieCuePauses` in the settings turns
  the pauses off. The title screen's movie is described only the first time it plays there.
  ([#2493](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2493)) [NEEDS VERIFICATION by ear]
- **Screen Mode and Resolution say their values:** the Display page's Screen Mode row says the game's own name for the
  mode, and Resolution the resolution as width by height, such as "1920 by 1080", read from the game's own list, as
  they change and when the row is reached, while settings values are tested. #2464 [NEEDS VERIFICATION by ear]
- **Routes round where you got stuck (`routeAroundStuck`, testing):** while the guidance beep guides, pushing into
  something the walking map misses, so the blocked bump plays, marks the spot ahead as blocked until you leave the
  area, and the route goes round it. #2462 [NEEDS VERIFICATION by ear]
- **Beep as far as you can walk straight (`beaconStraightAim`, testing):** the guidance beep plays from the farthest
  point along its route you can walk to in a straight line, the place itself across open ground and the bend where the
  way turns, and leaving the route while you still get closer no longer pulls it back. #2457 [NEEDS VERIFICATION by ear]
- **Clock directions (`clockHours`, testing):** directions from where you face are said as clock hours, 12 ahead, 3
  right, 6 behind and 9 left, such as "Door, 2 o'clock, 5 steps" or "Opening at 9 o'clock": in the scans, the nearby
  list, the area overview, the map cursor, the enemy warning, the side path, drop and stairs callouts and what a door
  waits for. Off, the words "ahead", "ahead-left" and so on stay. Compass directions are unchanged. #2450
  [NEEDS VERIFICATION by ear]
- **The arena and its harbour stop:** two more areas, where four side quests are given or done, now have the mod's map
  data: routes, exits, enemies and fixed sounds, and the fast-travel points to them. With the testing setting
  `objectiveFerries` on, where O looks for the way on, a ferry ride that lands in the objective's area counts too: O
  leads to the ferry and says "Ferry here. Ride to" and the stop's name. Other rides people give aren't offered.
  [#2440](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2440) [NEEDS VERIFICATION by ear]
- **Routes through stairs that move you:** with the testing setting `routeMoves` on, a route on a side dungeon's floor
  goes into the stairs and warps that move you to another part of the same map, so O can lead to the boss door on the
  floors where those are the only way. The mod says "Going through. Walk on toward the beep" as you walk in.
  [#2438](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2438) [NEEDS VERIFICATION by ear]
- **Side dungeons without a final door:** with the testing setting `objectiveSideDungeons` on and the quest accepted, O
  on the 9 floors whose quest ends elsewhere leads to the nearest place it ends: the walk-in spot, the chest, a gathering
  point or an enemy to defeat. It doesn't yet know which of these are already used, and quest 120's chest may be out of
  reach.
  [#2434](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2434) [NEEDS VERIFICATION by ear]
- **Quest givers in the nearby list (testing):** with `questPeople` on, a person who gives a quest you can take now
  says "quest giver" after their name in the nearby list, and one you turn a quest in to says "takes a quest"; the
  area overview counts them. The bounty clerk counts for bounties. #2429 [NEEDS VERIFICATION by ear]
- **Side dungeons describe themselves:** P in a side dungeon's entrance, floor or end room, and in the ferry's two
  maps, now says a short description drafted from the map data: its shape, where the way on is, and what stands in it.
  [#2423](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2423) [NEEDS VERIFICATION by ear]
- **Side dungeons, from quest to end:** with the testing setting `objectiveSideDungeons` on and the dungeon's quest
  accepted, O on a side dungeon's entrance leads into the dungeon, and on its floor to the door where the final battle
  starts; the 8 entrance doors the map data lacked are now placed. A story step on the floor still leads first, and with
  the quest not taken the floor's map point no longer leads.
  [#2421](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2421)
  [#2422](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2422) [NEEDS VERIFICATION by ear]
- **Optional side dungeons:** the 16 dungeons quests send you to now have the mod's map data: routes, exits, switches
  and jumps, enemies and fixed sounds, and the travel map's gates to them. With the testing setting
  `objectiveSideDungeons` on, O leads on 11 of their floors to the point the game's map marks near the way to the end.
  [#2420](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2420) [NEEDS VERIFICATION by ear]
- **Levers, talks and sneak enemies** (testing, `field.objectiveNeeds`): where a dungeon stage needs something done
  first, O leads to the nearest one left and says how many, such as "Lever, 2 left" or "Sneak enemies left: 5" (#2410).
- **Laptop keys for the F-keys:** each F-key action also has a key that needs no `Fn`: `/` for help, backtick for the
  settings, `.` to tell me more, `Delete` to read the name back, `,` and `5` for chests and items, `9` for the command
  wheel, `\` to mark a moment and `Backspace` for this screen's keys. F2 can change each (#2407).
  [NEEDS VERIFICATION by ear]
- **Map 223's jumps:** with `field.routeCrossings` on, guidance on the long climb of chapter 7 (map 223) leads over
  the jumps the game makes by itself as you run into them, says "Jumping. Walk on toward the beep" as each starts, and
  edge callouts name them "Jump on entry". Some spots on that climb jump you off the ledge; routes don't keep you out
  of them yet. #2387 [NEEDS VERIFICATION by ear]
- **Guidance heartbeat rumble (testing, `beaconRumble`):** while guidance beeps, a soft low pulse on an Xbox-style
  controller beside the beep, quicker as you near the target: every 2.4 seconds beyond 30 steps, every 1.2 within 30,
  every 0.6 within 10. It stops on arrival or when guidance stops, gives way to a drop's rumble, and needs `rumble` on.
  "Hear the sounds" has a row that plays it far, mid and near. #2296 [NEEDS VERIFICATION by hand]
- **Drop rumble (testing, `dropRumble`):** with the drop callouts, a drop ahead also pulses an Xbox-style controller:
  one low thump for a drop, two harder thumps for a high drop, a short high buzz for an edge with no floor, always
  with the words. A new `rumble` switch turns all the mod's rumble off or on, with its strength in `limits`
  (`rumbleStrength`); `bumpRumble` now needs it on too. "Hear the sounds" ends with rumble rows to feel each pattern
  from the pad. #2288 [NEEDS VERIFICATION by hand]
- **Scan pulse (testing, `scanPulse`):** Page Down, or LT and RT held then X, sends one ring out around you. Each
  thing it reaches pings once from its side with its sonar sound, nearer things first: people, objects, doors,
  pickups, enemies, drops (the wall's sound) and the objective (the guidance beep's note, always in). At most 8
  pings, 0.3 seconds apart or more; the sonar goes quiet meanwhile. "Hear the sounds" has a row for it.
  #2287 [NEEDS VERIFICATION by ear]
- **Hit result sounds (testing):** with `battleHitSounds` on and `battleHitResult` set to sounds or both, each battle
  action line plays one short sound after its hit sound for its most notable result: weak, critical, nulled, resist or
  missed. Sounds leaves out the words the sound says in full; both keeps them, to learn the sounds. Each is in "Hear the
  sounds". #2284 [NEEDS VERIFICATION by ear]
- **Sound landmarks** (testing, `field.objectiveSoundLandmarks`): when the objective's target is within about 5 steps of
  a fire or running water the game places on the map, the objective key says so after the target: "Guiding to the
  objective, by the fire". Draft area descriptions of 24 maps also name the fires, crowds and ship sounds there, such
  as "A crowd to the south-east". [#2259](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2259)
  [NEEDS VERIFICATION by ear]
- **Objective people not in sight** (testing, `field.objectivePeople`): when the objective's marker stands at a person
  the game hasn't loaded, the objective key leads to where the game places them now, or says when they stand there:
  "Guiding to the objective, there at night".
  [#2247](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2247) [NEEDS VERIFICATION by ear]
- **Where a Follower or quest giver is now (testing):** with `whereNow` on, the details key (`F3`, or `R3` on the pad)
  on the Followers list or the quest list also says where that follower or the quest's giver is now, or when they are
  around ("Not around now; in the town at night"). A line ends "unconfirmed" while its data is guessed, as for every
  follower. #2246 [NEEDS VERIFICATION by ear]
- **Travel map quests (testing):** with `travelMapQuests` on, each destination on the travel map says after its name
  which quests are there to hand in, under way and to take, with their names; the list keys say the same in place of
  the quest count. #2242 [NEEDS VERIFICATION by ear]
- **Follow a quest (testing, `followQuest`):** on the game's quest list, `P`, or `LB` held then `X`, follows the
  highlighted quest, saying its name and next step; `O` then leads to its giver, its target or whoever takes it in,
  instead of the story, and goes back to the story by itself when the quest is done, or when pressed again on it.
  #2240 [NEEDS VERIFICATION by ear]
- **Chapter 11, the last chapter:** until the deadline the objective key says your time is free in the capital and
  the runner; on the last night it leads to the inn's bed, on the last day to the runner's map table, and in the last
  dungeon it follows the game's own dungeon markers, where the mission line says the dungeon's objective. Its ten
  maps, with drafted descriptions.
  [#2237](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2237) [NEEDS VERIFICATION by ear]
- **Chapter 10, the capital's dungeon:** by day the objective key leads from the inn through the capital to the
  runner's prompt and its map table, by night to the inn's bed; in the dungeon it follows the game's own dungeon
  markers, with drafts at the doors where a marker stands past one. In the dungeon the mission line says the dungeon's
  objective. Its nine maps, with drafted descriptions.
  [#2236](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2236) [NEEDS VERIFICATION by ear]
- **Chapter 9, the forest:** the objective key says your time is free in the ten days in the mountain town, leads to
  the inn's bed in the capital, the forest's doors and the scene in its settlement, and the inn door the story waits
  on. The forest's six maps, with drafted descriptions. The runner's map table now leads to chapter 8's last trip.
  [#2235](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2235) [NEEDS VERIFICATION by ear]
- **Chapter 8, the village, the temple and the mountain town:** the objective key leads to the villager the story
  waits on, the runner and its map table, the inn door and the theatre's square, and says your time is free in the
  waiting days. The temple's floors, the mountain town, its tavern and the theatre, with drafted descriptions.
  [#2234](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2234) [NEEDS VERIFICATION by ear]
- **Chapter 7, the warship and the voyage:** the objective key leads to the ferry and through the warship's floors, to
  the tavern's staff and the follower you talk to before the voyage, and says your time is free in the days after the
  warship and on the runner. The warship's floors, the tavern and the village ship, with drafted descriptions.
  [#2233](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2233) [NEEDS VERIFICATION by ear]
- **Chapter 6, the trip to Brilhaven:** the objective key says your time is free in the days after the waterway and on
  the runner's trip, leads to Brilhaven's ferries, the club and the inn's bed, and the game's own markers lead into the
  warship. Brilhaven's three streets, its inn and the warship's first two maps ship, with drafted descriptions.
  [#2232](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2232) [NEEDS VERIFICATION by ear]
- **Chapter 5, the waterway:** the objective key leads from the tavern to the waterway, through the reservoir's six
  floodgate switches and to the three cell switches in the dungeon below; the game's own markers lead the rest. The
  waterway's floors past the first two ship, with drafted descriptions.
  [#2231](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2231) [NEEDS VERIFICATION by ear]
- **Chapter 4, the sandworm and the waterway:** the objective key says the time is free in the days before the
  sandworm, leads through the sandworm's burrow and to the hideout's four search spots, and at night back to the
  tavern's bed. The road to the waterway, the sandworm's floors and the waterway's first two ship, with drafted
  descriptions. [#2230](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2230) [NEEDS VERIFICATION by ear]
- **Chapter 3's second town and the runner:** the objective key leads on the runner to the engine room's door and on
  to what moves the story, and in the second town back to the person to talk to and, at night, to the tavern's bed.
  Doors there say where they lead, and the new places have drafted descriptions.
  [#2229](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2229) [NEEDS VERIFICATION by ear]
- **Objective lifts (testing, `objectiveLifts`):** where O looks for the way on, a dungeon lift that stops in the
  objective's area counts too, once the story has turned it on: "Guiding to the lift", then at it "Lift here. Interact
  and choose" and the area's name. #2224 [NEEDS VERIFICATION by ear]
- **What locked doors wait for (testing, `gateWaits`):** a dungeon door in the nearby list's step or coming into
  reach is followed by what our map data says it waits for: "Opens from one side only", "Waits for a
  switch, 12 steps north", "Waits for a chest", "Waits for something in another area". Nothing is added when the data
  doesn't say, or once the switch or chest it waited for is used. #2223 [NEEDS VERIFICATION by ear]
- **Routes keep off ledges (testing, `routeAroundLedges`):** routes and auto-walk keep a step back from the edges of
  ledges you could fall off, instead of running along their lip. The game's own drops and jumps a route needs are
  still taken, and a narrow path with no wider way, or a route much longer off the edge, goes as before. #2218
  [NEEDS VERIFICATION by ear]
- **Drops beside side paths (testing, off).** With `sidePaths` (in words) and `dropCallouts` both on, an opening or
  fork names a drop or the game's own way down beside it: "Opening on the left, drop beside it", "Opening on the
  right, jump down beside it". Each drop is named once until you walk away from it. [#2217](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2217) [NEEDS VERIFICATION by ear]
- **Stairs nearby (testing, off).** While you walk, `stairsCallouts` says "Stairs up on the right" or "Stairs down
  ahead" as you come near the bottom or top of a run of stairs, once until you walk away. Towns' stairs may be
  missing. [#2216](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2216) [NEEDS VERIFICATION by ear]
- **Drops ahead (testing, off).** While you walk, `dropCallouts` says "Drop ahead", "High drop ahead" or "Edge ahead"
  as you walk toward a ledge a few steps off, and says the game's own jumps as ways to take instead: "Jump down
  ahead", "Jump across on the left". Each is said once until you walk away from it. [#2215](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2215) [NEEDS VERIFICATION by ear]
- **Enemy weaknesses before a fight (testing):** with `enemyWeaknesses` on, `Home` (or `LB` and `A`) says the nearest
  field enemy's fight: each enemy's level and what it is weak to, resists, nulls, repels or drains, weaknesses first.
  #2211 [NEEDS VERIFICATION by ear]
- **When shut doors open (testing, `doorHours`):** a door the calendar keeps shut right now says when it opens, such as
  "Shut. Opens at night", "Shut. Opens in the daytime" or "Shut. Opens on the 12th", on the nearby list's step, the
  reach callout and the shut-door-ahead line. #2208 [NEEDS VERIFICATION by ear]
- **Travel map trip days (testing):** with `travelMapTrips` on, each destination on the travel map adds the trip's days
  from where you are and whether the place is open now ("3 days, open"), as the mod's travel data gives them; for now
  only the first region's map. Days count the route with the fewest camps. #2201 [NEEDS VERIFICATION by ear]
- **Routes round spots you bumped (testing, `routeAroundBumps`):** in dev mode the mod writes down where you bump into
  something the walking map and the box list miss. A spot bumped from two directions at least 60° apart is then kept
  clear of by routes and auto-walk, as boxes are. Delete, or RB with A, clears the spots near you. Needs
  `routeAroundProps`. #2198 [NEEDS VERIFICATION by ear]
- **Routes round boxes (testing, `routeAroundProps`):** routes and auto-walk keep clear of the boxes, crates and
  other props in dungeons that the game's walking map leaves out, such as the Nord Mines' crates and carts. When that
  finds no way, the route goes over the map alone, as before. #2189 [NEEDS VERIFICATION by ear]
- **Chapter 2's dungeon floors:** the objective key routes across the cathedral dungeon's floors, doors there say
  where they lead, and in the last area it leads to the question at the final room's door.
  [#2186](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2186) [NEEDS VERIFICATION by ear]
- **Chests and items in the area (testing):** with `collectables` on, `F10` (or `RB` and `L3`) says every chest not yet
  opened and item not yet taken in the whole area, nearest first, and `F4` (or `RB` and `B`) guides you to the nearest;
  the auto-walk key walks you there. "Nothing left to find here" when none are left. #2171 [NEEDS VERIFICATION by ear]
- **Side paths (testing):** with `sidePaths` on, walking along a corridor says "Opening on the left" or "Opening on the
  right" where a way leads off it, "Path forks" at a junction and "Dead end ahead" where the floor ends a few steps
  ahead, once per spot. Open rooms stay quiet, and nothing is said over other speech. `sidePathSound` set to cue plays
  a short soft sound from the opening's side instead. #2170 [NEEDS VERIFICATION by ear]
- **Area overview (testing):** with `areaOverview` on, `6` (or `RB` and `Y`) says what the whole area holds, not only
  what is near: "This area: 2 doors, 1 not visited; 3 chests, 1 opened; 4 people." `F3` (or `RB` and `X`) then says
  each door and exit, with where it leads and whether you have been through it, remembered between sessions per
  area. #2169 [NEEDS VERIFICATION by ear]
- **Enemy close warning (testing, `enemyClose`):** "Enemy close, left" when a field enemy comes within 8 steps or is
  about to see you, once per approach, then "Clear" when it has gone. Auto-walk pauses while it lasts ("Auto-walk
  paused, enemy close") and walks on by itself after. Only in the mine's sneak-past (map 145) for now.
  #2144 [NEEDS VERIFICATION by ear]
- **Special Experiments (testing):** the Akademeia's mask and vessel menu, each recipe with the items it uses, how many
  to make and the confirm are spoken. Turn on `specialExperiments`.
  [#2124](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2124) [NEEDS VERIFICATION by ear]
- **"Tell me more" everywhere (`F3`):** in the field `F3`, or `RB` with `X`, describes the area and then, with
  `areaOverview` on, its doors and exits; in a battle `F3` says what the enemy looks like, as `I` does. With
  `areaArrival` on (testing), an area's description is also said once, the first time you arrive there. #1037
  [NEEDS VERIFICATION by ear]
- **Screen keys on the camp and shop screens:** `F11` (pad: `LT` and `RT` held, then `B`) now says the game's own keys
  on Party, Status, Equipment, the Calendar, an opened quest, the Followers screen and the shop's lists and quantity
  box, the main menu's Archetype Tree key, and the archetype details page's Skill Description, with your bindings.
  [#1029](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1029) [NEEDS VERIFICATION by ear]
- **New archetype sound:** with `newArchetype` on, a short fanfare plays before "New archetype" and its name, and
  several archetypes or members gained at once are one sound and one line. It is in "Hear the sounds", and it also
  speaks when a party member awakens or joins in the story. #625 [NEEDS VERIFICATION by ear]
- **P describes the rest of chapter 1's areas.** The Mountain Forest Camp, the Nord Forest Trail, the eight mine
  areas from the Northern Entrance to the Mine Camp, and the Rest Area now each have a short description: size and
  shape, where you come in, the way on, and what to watch for, such as the timed run on the Miners' Bridge. They're
  drafts from the map data, to be corrected by ear. #546 [NEEDS VERIFICATION by ear]
- **Deadline countdown (testing):** with `hudDate` and `deadlineCountdown` on, while a story deadline runs the date
  ends with the days left to it, such as "8 days left", read from the game's own counter, on loading, on each new
  day or time of day, and in "Where am I". #192 [NEEDS VERIFICATION by ear]
- **Item use results (testing):** with `itemTargetVitals` on, a use the Item screen refuses says "Can't use" and the
  target's HP and MP, and a use says only what changed ("HP up 120 to 300"). #158 [NEEDS VERIFICATION by ear]
- **Equip result (testing):** with `equipmentChanges` on, going back to the slots after equipping says what you
  equipped, and who it was swapped with or taken from. #157 [NEEDS VERIFICATION by ear]

### Changed

- **A quiet knock when a scene has nothing to describe (`sounds.nothingToRead`):** press the details key (`F3`, or `R3`
  on the pad) in a scene, movie or conversation and you hear the description, or a short, quiet knock when there is none
  for that part. It replaces the spoken "No description". Outside a conversation it stops two minutes after the last
  line. [#2519](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2519) [NEEDS VERIFICATION by ear]
- **Items are heard from farther.** Things to pick up and unopened chests now sound from up to 60 steps away instead of
  40, fade more slowly with distance, and the nearest one always keeps one of the sonar's three places. "Pickup range"
  in the settings menu (`limits.field.pickupRange`) changes how far. People, objects and exits are as before. #2516
  [NEEDS VERIFICATION by ear]
- **Strike in reach sound (`sounds.strikeInReach`):** off by default; the enemy pulse already tells you an enemy is
  close. Turn it back on in the settings menu (Sounds and volume) or with `"on": true`; a saved `on` stays on.
  [#2501](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2501)
- **An edited scene description is heard without a restart.** A scene card changed on disk is used the next time its
  scene starts. ([#2494](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2494)) [NEEDS VERIFICATION by
  ear]
- **Described movies stop only for what matters.** An animated cutscene with descriptions now waits only at its
  essential descriptions. Press the details key (`F3`, or `R3` on the pad) while it plays to pause it and
  hear the latest minor detail; Confirm or the details key lets it go on.
  ([#2489](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2489)) [NEEDS VERIFICATION by ear]
- **Enemy pulse (`field.sightZoneSound`):** the new default is `marimba`, two soft wooden notes falling a minor third;
  the other sounds stay, and a saved choice stays, with a note told once. An enemy that sees you now pulses every 0.7
  seconds instead of back to back, almost twice as fast as one that doesn't, not three times.
  [#2487](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2487) [NEEDS VERIFICATION by ear]
- **Louder enemy pulse (`field.sightZones`):** the pulse was too quiet to hear. It is now far louder, most of all from
  enemies further off, and keeps the start of each note. Every choice of `field.sightZoneSound` is as audible as the
  marimba. [#2487](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2487) [NEEDS VERIFICATION by ear]
- **Enemy noticed and gave-up sounds (`sounds.enemyNoticed`, `sounds.enemyGaveUp`):** off by default; the spoken "Enemy
  noticed you" stays, and the pulse still turns faster and louder when an enemy sees you. Turn either back on in the
  settings menu (Sounds and volume) or with `"on": true`; a saved `on` stays on.
  [#2486](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2486) [NEEDS VERIFICATION by ear]
- **Nearby list:** Everything, the list's first category, now leaves field enemies out, so stepping the list in a
  dungeon no longer lands on them. They stay in the Enemies category (`]` and `[`, or `RB` with D-pad `Down` and `Up`).
  #2460 [NEEDS VERIFICATION by ear]
- **One enemy sound:** field enemies now make only the enemy pulse; the sonar's enemy hiss is gone, along with its
  settings `enemyVoice`, `enemyVoiceVolume` and `enemyVoiceRange` (a saved file that still has them loads as before).
  The pulse now reaches 30 steps, where the hiss did, still the 3 nearest at once. One that can see you
  still pulses faster and louder and takes a place first. The scan pulse pings an enemy with its pulse. #2458 [NEEDS VERIFICATION by ear]
- **Nearby list on the pad:** with `LB` held, D-pad `Left` and `Right` now step to the thing before and the next one,
  `Up` says where you are and `Down` starts or stops the guidance beep (they were `Up`, `Down`, `Left` and `Right`).
  A button you moved to another one is kept. The old layout itself, with nothing else changed, now reads as the new
  one, also if you set it again in F2. #2456 [NEEDS VERIFICATION by ear]
- **Four-way scan (`U`, or `RB` with `R3`):** says only the ways that have something, and "Nothing around" once when
  none has, instead of "Nothing ahead. Nothing left. …". #2450 [NEEDS VERIFICATION by ear]
- **Map 223's drop-off spots:** routes on the long climb of chapter 7 (map 223) now keep out of the spots that would
  jump you off the ledge, whatever the settings. #2394 [NEEDS VERIFICATION by ear]
- **Enemy close warning (testing, `enemyClose`):** now also speaks in three later sneaking stretches (maps 212, 215
  and 217), where being seen starts a fight. #2384 [NEEDS VERIFICATION by ear]
- **Guidance aims at where the prompt comes up:** when no walking route reaches a target's own spot, past its wall or
  on a ledge, guidance now leads to the nearest spot you can walk to inside the area where the game's prompt for it
  comes up, where the map data has that area. #2368 [NEEDS VERIFICATION by ear]
- **Routes up and down ladders (testing, `routeLadders`):** with `routeCrossings` on, routes climb the warship's ladders
  between its decks, until the story shuts them; at a ladder the mod says "Take the ladder here. Face the beep and
  interact". #2224 [NEEDS VERIFICATION by ear]
- **Area overview shopkeepers (testing):** with `areaOverview` and `areaOverviewShops` on, the overview says how many
  of the people are shopkeepers: "4 people, 1 of them a shopkeeper", for people standing where someone whose talk
  opens a shop stands, by the game's own scripts. #2169 [NEEDS VERIFICATION by ear]
- **Pickup sonar louder:** the pickup voice, for items and chests, is 6 dB louder than before, so it sits clearly above
  the game's music. The enemy voice keeps the raise from
  [#2151](https://github.com/Sour-Dev-Home/metaphor-accessibility/pull/2151). Your own pickup and enemy voice volume
  settings still apply on top. #2148 [NEEDS VERIFICATION by ear]
- **Chests sound as pickups:** a chest you have not opened now sounds with the louder pickup voice, not the object bell. An opened chest still sounds as an object (with `openedChests` off the mod cannot tell, so every chest sounds as a pickup). Turning the pickup voice off puts them back on the object bell. #2148 [NEEDS VERIFICATION by ear]
- **Battle objective is on.** A battle with an objective of its own, such as beating one enemy, says it once on your
  first turn, after any scripted battle lines, and again only if it changes (`battleObjective`). A fight with no
  objective says nothing. If you switched it off, it stays off. #2130 [NEEDS VERIFICATION by ear]
- **Shut doors on the way (`shutDoors`):** "Shut door ahead" is now said again each time you start guidance, also when
  the door is where it leads, and with `gateWaits` (testing) on the same line adds what the door waits for. #2056
  [NEEDS VERIFICATION by ear]
- **Auto Battle names its tactic.** With the testing setting `battleAutoBattle` on, Auto Battle starting says the
  party's tactic too: "Auto battle on, Let them decide". #257 [NEEDS VERIFICATION by ear]

### Fixed

- **Yes/No questions are heard in full:** the question a dialog asks, such as "Are you ready?" after picking a
  difficulty, was cut off at once by its own answer, "No, 2 of 2". The repeat key says the question again too. #2520
  [NEEDS VERIFICATION by ear]
- **Steady beacon on ground the map leaves out:** some slopes can be walked though the game's walking map leaves them
  out. There the beacon swung back and forth; it now leads on to the far side and stays there while you get closer.
  #2498 [NEEDS VERIFICATION by ear]
- **A described scene that opens in silence is described, and `R3` stays with the mod.** The scene's summary is said
  as the scene opens when its card gives a silence (`room`) long enough for it; otherwise it waits, as before. The
  details key (`F3`, `.` or `R3`) now works through the whole of a described in-engine scene, where `R3` used to open
  the game's glossary between lines. ([#2495](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2495))
  [NEEDS VERIFICATION by ear]
- **Tips that wait for a voice:** while `speech.voiceHold` (still being tested) is on, a screen's first-time tip that
  waited for a voiced line is no longer said after its screen closed; it comes the next time the screen opens. A choice
  that opens as the voice ends is said before the tips that waited. With it on or off, several tips waiting together no
  longer replace each other, and a line about a mod key the game now uses too comes back if it was missed.
  [#2490](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2490) [NEEDS VERIFICATION by ear]
- **Menu choices:** picking a level in the settings menu is no longer followed, the next time the menu opens, by "... is
  now the recommended ... Yours stays ..." for a setting whose default changed; that note is for a level saved before
  the change. [#2487](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2487)
- **Enemy pulse:** a walking enemy's pulse no longer starts over at every step or trades places with another's.
  [#2487](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2487)
- **Hear the sounds:** every row now plays, "Enemy noticed", "Enemy gave up" and "Strike in reach" too, whether or not
  its own sound is on. A row whose sound is off says "off", and its help says which settings turn it on.
  [#2487](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2487)
- **Guidance past the edge of the walkable ground:** when the beep's target lies beyond where you can walk and you cross
  into another part of the map, a new route now heads for that part's nearest point to the target instead of keeping
  the end point from the part you left. #2482 [NEEDS VERIFICATION by ear]
- **In-play System settings say Off and On:** the five on/off rows after Auto Advance on the System page opened in play
  said 0 and 1; they now say Off and On, as on the title screen's page, while settings values are tested. #2463
  [NEEDS VERIFICATION by ear]
- **No-path ping plays once:** with a place picked in the nearby list that has no path, the route ping's low note
  plays once per pick instead of buzzing each time the camera turns. #2459 [NEEDS VERIFICATION by ear]
- **Warship bridge target:** on the warship's last corridor (map 220), `O` now leads to the bridge door's window, then
  toward the vent that moves the story on, not to the game's marker on the bridge, which no door reaches. #2375
  [NEEDS VERIFICATION by ear]
- **Waterway and temple targets:** in the waterway's reservoir (map 187), after the first upper-level scene `O` now
  leads to the next scene's spot, not the game's marker 1,061 units short of it; in the temple's great hall (map 207)
  it leads to the spot by the west lifts, then to the south door that moves the story on, not to the game's markers
  in the east and on a walled-off part. #2369 #2370 [NEEDS VERIFICATION by ear]
- **Bump spots skip doors.** A bump at a shut door is no longer learned as an obstacle, so a door that later opens is not routed around (dev mode, testing). [#2365](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2365) [NEEDS VERIFICATION by ear]
- **The talk in chapter 9's forest:** on the forest map where a talk moves the story on, O now leads to that person,
  not to the game's marker, which stands nearer someone else. #2347 [NEEDS VERIFICATION by ear]
- **Warship decks lead to a door:** on the warship's two long decks, the objective key now leads to the deck's
  door into its side room when the game shows no marker on that deck for the current step; the way between the
  upper and lower decks isn't known yet. #2345 [NEEDS VERIFICATION by ear]
- **Battle key help says the enemy's look once:** `F3` and `I` are named together, with `LB` then `Y` said once on the
  pad, instead of twice. (#2319)
- **Key clash line waits for a menu:** a saved key that shares a key with the game is no longer said at the title
  screen, where a new player has no battle or field yet; the first other screen says it. #2162 [NEEDS VERIFICATION by ear]
- **Timed run line is heard:** the mine chase's start line now cuts the game's own lines instead of waiting
  behind them, which talked through the whole run and left it unsaid. #2042 [NEEDS VERIFICATION by ear]
- **Where am I pause before the date:** the place and mission line now ends with a full stop before the date or the
  camera tilt follows, so the screen reader pauses between them. #192 [NEEDS VERIFICATION by ear]

## 0.1.1 - 2026-12-18

### Added

- **Objective guidance says when it can't get closer.** When the objective's point lies inside a building or past the
  edge of the walkable ground, guidance now says "Nearest walkable point to the objective" once you get as close as
  the ground goes, such as the inn's door, and the beep carries on. Try the door there. #1871
- **Objective key for the kidnapper's bounty.** In chapter 1, when the objective is to accept the kidnapper's bounty,
  the objective key now leads through the capital's districts to the barracks door, then inside to the counter
  facing the clerk, instead of to a spot far off the walkable ground. #1871 [NEEDS VERIFICATION by ear]
- **Buffs and ailments wearing off.** With the testing `battleWearOffs` on, a buff, debuff or ailment that runs out
  at the start of a turn is said with who lost it, in one line for the whole turn: "Wore off: Strohl attack up; Second
  enemy, Poison", in place of the game's banners, which name no one. #164 [NEEDS VERIFICATION by ear]
- **The enemy keys and the look key say an enemy's conditions, testing.** With "Enemy conditions and buffs" on, a
  step to an enemy says its buffs, debuffs and ailments after its HP, and the look key after its description:
  "Second enemy, about 4 eighths left, Defence down, 2 turns, Poison". #164 [NEEDS VERIFICATION by ear]
- **Six more screens named.** Skill inheritance says the member, the slot and each skill with its MAG cost; the church
  shop's Purify list says what each item becomes, the fee and the items used; the appraisal results say each item; and
  the cooking quantity step says the count and the ingredients. Still being tested, so they're off unless you turn on
  `skillInheritance`, `shopPurify`, `shopResults` and `cookingQuantity`. #2124 [NEEDS VERIFICATION by ear]
- **After an update, the mod says what's new.** At the first title screen of a new version it says one or two sentences
  on what you'd notice, once, naming your own buttons; a fresh install hears the welcome instead. "Hear what's new" in F2
  says it again. Still being tested, so it's off unless you turn on `whatsNew`.
  [#2078](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2078) [NEEDS VERIFICATION by ear]
- **The help key opens a list you step through, testing.** With `keyHelpList` on, F1, or LT and RT with Y, opens a list
  of what works where you are, the most useful first, with the keys of the device you last used. Up and Down, or the
  D-pad, move one action at a time; Escape, your cancel button or the help key closes it. The game gets none of those
  presses, but it isn't paused. The list closes by itself when a battle or scene starts or the map or screen changes.
  #2074 [NEEDS VERIFICATION by ear]
- **Guidance carries on by itself, testing.** With `guidanceResume` on, after a battle, menu, scene or way to another
  map the mod says "Guiding to the objective again" once you can walk, and leads on from where you stand, so you needn't
  press guide again. It carries on past an exit that leads on toward the objective, and waits quietly through an area
  with no objective after saying so once; loading a save or going to the title screen ends it. A guide key pressed while
  guidance is still coming back keeps it on rather than turning it off, and pressing
  again while it finds the way doesn't put the answer off. A thing you picked
  carries on only on the same map and while it's still there; otherwise it says "Guidance off". Guidance you turned off
  stays off, and auto-walk never starts again by itself. #2073 [NEEDS VERIFICATION by ear]
- **Put any setting back to its default.** In the settings menu (F2), Delete or X on any setting with a value sets it
  to the default, saves it and says so. The details key now says each setting by its name in the menu, not its name in
  the settings file.
  [#2068](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2068) [NEEDS VERIFICATION by ear]
- **Routes over the gap at a dungeon stair's head, testing.** With `routeCrossings` on, the beep on map 169, a floor the
  lift goes to, leads up the long stair and straight on over the narrow gap at its top, then to the way out. It used to
  find no way past the stair. There is nothing to press. #1580 [NEEDS VERIFICATION by ear]
- **Shut doors on the way, testing.** With `field.shutDoors` on, the guidance says "Shut door ahead" when the next door on
  your way is shut, with "marked locked" when the game shows it as locked. It still leads you to the door. Nothing is said
  when the mod can't read the door. #2056 [NEEDS VERIFICATION by ear]
- **Routes across breaks in a dungeon's floor, testing.** With `routeCrossings` on, when a break in the floor is the only
  thing between you and the objective, the beep leads to the spot where the game lets you cross and the mod says
  "Crossing here. Face the beep and interact to go across". The beep then plays from the other side, and guidance carries
  on from there. It covers the floors of chapter 1's dungeons that have such spots, the mine's among them, where the beep
  used to stop at the break. #2054 [NEEDS VERIFICATION by ear]
- **The timed run says what it is.** As the run starts, and on each retry, the mod says that you run on your own, that
  obstacles slow you down, and that steering only moves you sideways, naming your own stick or keys. The other field
  sounds keep quiet until it ends. Still being tested, so it's off unless you turn on `timedRun`. #2042
  [NEEDS VERIFICATION by ear]
- **The rest area's menu.** A dungeon's rest area, such as the mine's, says "Rest menu" as its menu opens, and the row
  that goes back to the dungeon says it leaves the rest area (testing: `restMenu`). #2041 [NEEDS VERIFICATION by ear]
- **The area map says it is open.** Opening the map in a town says "Map", the area's name and the button that closes
  it, as you have it bound. Off by default (`speech.areaMap`) while it is tested. Places on the map aren't said yet.
  ([#2025](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2025)) [NEEDS VERIFICATION by ear]
- **Battle objective.** With the testing `battleObjective` on, a battle with an objective of its own, such as beating
  one enemy, says it once on your first turn, after any scripted battle lines, and again only if it changes. The
  battle status key (`B`, or `L3` held) repeats it after the HP. #2024 #2130 [NEEDS VERIFICATION by ear]
- **Archetype Tree, how to unlock an Unknown archetype:** the details key on an archetype shown as "Unknown" now starts
  with the follower and the rank that unlock it, as the screen shows them ("Unlock Condition, Maria rank 5"). (#2016)
  `[NEEDS VERIFICATION by ear]`
- **Archetype details and the archetype change speak.** An archetype's details, opened from the Archetype Tree early in
  the game, say the archetype, the character and each skill, and every archetype's details add its rank and affinities.
  When the Akademeia changes a character's archetype, its question, or the notice that the equipment changed, is said
  with the archetype and the new equipment. Still being tested, so they're off unless you turn on `archetypeDetails` and
  `archetypeChange`. #1973 [NEEDS VERIFICATION by ear]
- **Who a boost or drop landed on.** With the testing `battleStatChanges` on, a skill or item that raises or lowers
  attack, defence, hit or evasion is said with everyone it landed on, in one line: "Strohl attack up; Second enemy,
  defence down", in place of the game's banner, which names no one. #1971 [NEEDS VERIFICATION by ear]
- **The shop's Appraise list and its pick of who wears new gear speak their rows.** An Appraise row says its item and
  fee, such as "300 money"; the pick says each member and what the gear changes against what they wear, such as
  "Attack up 20". Both are still being tested, so they're off unless you turn on `shopAppraisal` or `shopEquipPick`.
  #1917 [NEEDS VERIFICATION by ear]
- **O says to use the rest menu.** On the rest area, where the story moves on through the safe-room menu and there is
  no place to walk to, `O` now says "Use the rest menu" instead of "No marker here". It follows the Objective story
  triggers setting (testing). #1863 [NEEDS VERIFICATION by ear]
- **The repeat key says the focused skill again in battle's skill list.** R, or X on the pad, repeats the skill, its
  cost and its position. Once the list closes back to the battle commands, X is Wield Arms again and repeats nothing.
  #1761 [NEEDS VERIFICATION by ear]
- **The party member keys say buffs and debuffs, testing.** With "Party buffs and debuffs" on, a member's attack,
  defence, and hit and evasion ups and downs come before their ailments, with the turns left: "Strohl Attack up, 2
  turns, Poison". #1734 [NEEDS VERIFICATION by ear]
- **The landmark chime can follow the music, testing.** With `musicSync` on, the landmark chime lands on a beat of the
  music playing, for the 11 tracks whose tempo the game's own files give; other tracks, and every warning, keep their
  own timing. #1615 [NEEDS VERIFICATION by ear]
- **Routes to a ledge past other areas, testing.** With `routeGapBridges` on, a route to a target on a ledge or floor
  reached only by stairs or a drop the walking map leaves out also works from further away, through the areas between,
  instead of saying "no path found" until you're next to it. In the mine's tunnel (`f_0151_003`) the objective's route
  now starts from every way in. #1580 [NEEDS VERIFICATION by ear]
- **Conditions ending.** With the testing `battleConditions` on, a condition that ends is said with whom it was on:
  "Poison ends, on Second enemy". #1273 [NEEDS VERIFICATION by ear]
- **O leads out of shops and to camp rests.** Where the game shows no marker, `O` now guides to a spot read from the
  game's own data: the door out of the capital's shops, the inn, the barracks and the Novelist's Study, the campfire
  at the Mountain Forest Camp, the bed at the mine's camp, and the way on from Tradia Desert Entrance, Nord Forest
  Trail and the Southern Entrance. They're drafts, to be corrected by ear. #1097 [NEEDS VERIFICATION by ear]
- **Archetype Tree keys.** The screen keys key now says the Archetype Tree's keys (study or channel, details, skill inheritance) and its details page's (archetype explanation, and rotate on the pad). [NEEDS VERIFICATION by ear]
- **Animated cutscenes pause for their descriptions, testing.** With `movieCuePauses` and `sceneDescriptions` on, a
  movie with described moments pauses at each one while its description is read, then goes on when you press Confirm
  (Enter, or A on the pad); the details key (F3, or R3 on the pad) works too, and it goes on by itself after a minute.
  No movie has described moments yet; they come with the scene cards. #1018 [NEEDS VERIFICATION by ear]
- **Blocked bump rumble.** With the testing `bumpRumble` on, pushing against something in the field also gives a short
  low rumble on the controller, at the same moment as the blocked bump sound. #915 [NEEDS VERIFICATION by ear]
- **P describes chapter 1's areas.** Each of the ten chapter 1 areas up to the first boss now has a short description:
  its size and shape, where you come in, its exits and doors, and what's worth finding. They're drafts from the map
  data, to be corrected by ear. #698 [NEEDS VERIFICATION by ear]
- **The field Result line can say the items a field defeat gave.** With the testing setting `field.fieldResultItems`
  on, "Items: Healing Herb, 2 Copper Ore" follows the Result numbers. #696 [NEEDS VERIFICATION by ear]
- **Graphics revert question.** With the testing `revertQuestion` on, the yes/no the game asks after you save a
  Graphics or Display change, keep it or it goes back after a countdown, says its question before Yes and No. #562
  [NEEDS VERIFICATION by ear]
- **Settings sub-screens.** The text-language and audio-device lists now say your position as you move. With the
  testing `settingsSubLists` on, each says its heading as it opens, and Screen Brightness its instruction; the items'
  names aren't read yet. #561 [NEEDS VERIFICATION by ear]
- **A retry says the turn it went back to.** After you retry a battle, "Retried to turn 2" as that turn begins, then the
  turn line. Testing, so off unless you turn on `battleRetry`. #262 [NEEDS VERIFICATION by ear]
- **Auto Battle says when it starts and stops.** "Auto battle on" when you start it, "Auto battle off" when you stop it
  or the battle ends with it on. Testing, so off unless you turn on `battleAutoBattle`. #257 [NEEDS VERIFICATION by ear]
- **The Archetype Tree's details key says needed ranks, MAG cost and affinities.** Each archetype a node needs comes
  with the rank it must reach ("Mage rank 20"), then, if you haven't studied it, the MAG it costs ("8000 MAG"), then
  the node's affinities ("weak to Fire, resists Wind"), which the screen shows only as icons. It's still being tested,
  so it's off unless you turn on `archetypeTreeValues`. #160, #933 [NEEDS VERIFICATION by ear]
- **Battle-only, passive and too-costly skills say so in the camp Skill list, testing.** With `speech.skillMenuBattleOnly`
  on, a skill that can only be used in battle, such as an attack spell, says "battle only" after its cost, such as
  "4 MP, battle only", and a passive says "passive". With `speech.skillMenuNotEnoughMp` on, a skill the member has too
  little MP for says "not enough MP". #159 [NEEDS VERIFICATION by ear]
- **Using an item says each member's HP and MP.** When you choose who to use an item on, each member's HP and MP
  follow their name ("Strohl, 120 of 410 HP, 12 MP"), so you can find who needs healing. It's still being tested, so
  it's off unless you turn on `itemTargetVitals`. #158 [NEEDS VERIFICATION by ear]
- **The Equipment item list says what an item changes, and who wears it.** Each item says its stat changes against
  the one worn, such as "Attack up 20, Hit down 5", and "worn by Strohl" when someone else wears it. It's still being
  tested, so it's off unless you turn on `equipmentChanges`. #157 [NEEDS VERIFICATION by ear]
- **Two more menu screens speak, while tested.** The Status menu's screen for spending stat points says each stat's
  value now and after the points put in, and the points left; the Equipment menu's archetype list says each
  archetype's name, the character's rank in it and which is worn. Both are off until heard: turn on `statusPoints`
  and `equipmentArchetypes`. #1917 [NEEDS VERIFICATION by ear]
- **The Royal Virtues screen reads itself out.** Opening it from the field says "Royal Virtues", then each virtue with
  its rank and the points to the next rank, or "max". The repeat key (X on the pad, R on the keyboard) says it again
  while the screen is up. Still being tested, so it's off unless you turn on `royalVirtues`. #1917
  [NEEDS VERIFICATION by ear]
- **The repeat key on more screens, still being tested.** With `repeatMoreScreens` on, R, or X on the pad, says the
  focused row again on the Item, Tactics and Calendar screens, the Equipment item lists, the save and load lists and the
  shop, and the destination on the travel map. Where X is the game's own button, such as Party, X says nothing and R still repeats. #1761
  [NEEDS VERIFICATION by ear]
- **The recruitment menu names itself.** A two-row menu the game calls recruitment says "Recruitment menu" as it opens,
  then each row's position. Still being tested, so it's off unless you turn on `recruitmentMenu`. #1917
  [NEEDS VERIFICATION by ear]
- **Quest row state.** With the testing `questRowState` on, each quest on the quest list says its state, such as
  Accepted, and "No Deadline" when it has none, after its name; the details key says its type. Said only when every row
  gave its state. [NEEDS VERIFICATION by ear] (#194)
- **The prep screen names itself.** The screen a quest's details open before setting out says "Prep screen" as it
  opens, then each row's position. Still being tested, so it's off unless you turn on `prepScreen`. #1917
  [NEEDS VERIFICATION by ear]
- **The Item menu's archetype pick speaks.** When an item asks which of a character's archetypes to use it on, each row
  says the archetype's name, the character's rank in it and "current" on the one worn, as the Equipment archetype list
  does. Still being tested, so it's off unless you turn on `itemArchetypes`. #1917 [NEEDS VERIFICATION by ear]
- **A follower's rank-up splash is said.** As it opens, the splash says "New bond" (or "Rank up"), the follower and
  rank, then each new ability and its description; the repeat key says it again (with `speech.repeatRow` on). On by
  default, `speech.followerRankUp`. A rank-up that brings no new ability is not said yet. #199
  [NEEDS VERIFICATION by ear]
- **Follower details name their follower.** A follower's detail screen, opened from the Followers list, says
  "Follower details" and the follower as the list says it: name, archetype and rank. Still being tested, so it's off
  unless you turn on `followerDetail`. #1917 [NEEDS VERIFICATION by ear]
- **A follower's ability list, the Akademeia's menu and battle's Party Synthesis list speak.** An ability row says its
  name, the rank that brings it and "locked" until the bond reaches it; the Akademeia says its name as it opens; the
  Party screen's Synthesis list names each Synthesis as the Synthesis list does. All three are still being tested, so
  they're off unless you turn on `followerAbilities`, `akademeiaMenu` or `battlePartySynthesis`. #1917
  [NEEDS VERIFICATION by ear]
- **The first-launch brightness screen is voiced.** On opening it says its name, level and instruction, then that the
  default is fine to keep and which key or pad button finishes (then answer Yes). Testing, with
  `speech.settingsSubLists`; which button finishes it is [NEEDS VERIFICATION by ear].
- **Cooking names its screens.** The base's cooking list says "Cooking" as it opens, then each dish's position, or
  "nothing to cook"; its confirm says "Cook this?" and positions. Still being tested, so they're off unless you turn on
  `cookingList` and `cookingConfirm`. #1917 [NEEDS VERIFICATION by ear]
- **Bounty counter.** The barracks' bounty counter says "Bounty counter" as it opens and each row's position, and with
  the testing `bountyCounter` on, each bounty's name and money reward before it. [NEEDS VERIFICATION by ear]
- **Battle's Move screen and archetype switches, being tested.** The battle Move screen says "Move" and each row's
  position, and an archetype's skill list says the archetype's name when it moves to another one, such as on the
  Archetype screen in a battle. Both are off until heard (`battleMoveScreen`, `archetypeSwitch`). #1917
  [NEEDS VERIFICATION by ear]

### Changed

- **Timed run and stat points are on.** The timed run's spoken start (`timedRun`) and the Status menu's stat points
  screen (`statusPoints`) both passed by ear on 2026-12-17. If you switched either off, it stays off. #1165
- **Objective key's story guess.** When the objective key guesses from the story and an area has more than one
  trigger, it now goes for the one that moves the story on, not the nearest one. In two chapter 1 areas, one of them
  in the mine, the nearest could be a side event. #652 [NEEDS VERIFICATION by ear]
- **The boot movie is described once.** The movie that plays before the title, and again while the title sits idle, is
  described the first time only; after that it plays untouched, with no summary, pause or held keys. #2160
  [NEEDS VERIFICATION by ear]
- **Six chapter 1 features are on.** They passed by ear on 2026-12-17, playing to Grand Trad: guidance carries on by
  itself after a battle, menu or scene (`guidanceResume`); routes lead across breaks in a dungeon floor to the spot
  where you cross (`routeCrossings`); "Shut door ahead" on the way (`shutDoors`); the rest area's menu and its way out
  (`restMenu`); an archetype's details page (`archetypeDetails`); and the question when the Akademeia changes an
  archetype (`archetypeChange`). If you switched one off, it stays off. #2149
- **Auto-walk goes on while you turn the camera.** The right stick no longer stops it; the left stick, a button or a key
  still does. #2147 [NEEDS VERIFICATION by ear]
- **Archetype Tree ranks:** moving onto an archetype, or jumping to it, says its name and the rank that character has
  earned in it, or "not studied". Its line and its place in the line are no longer said. (#1995)
  `[NEEDS VERIFICATION by ear]`
- **The sonar goes quiet for people you have talked to.** Their place goes to the next nearest person. They sound again
  when the objective changes or you enter the area again. Shopkeepers keep sounding, and everyone stays in the nearby
  list. #1969 [NEEDS VERIFICATION by ear]
- **The settings reference's "Where each setting is in F2" lists one setting per line** under its group. The settings in each section keep their order. #1953
- **Shop doors know where they lead, testing.** With `field.doorDestinations` on, the doors out of chapter 1's shops
  and inn are now called by where they lead too, as our map data now covers those rooms. #1867 [NEEDS VERIFICATION by
  ear]
- **More doors know where they lead, testing.** With `field.doorDestinations` on, the fort's door down to the camp,
  the barracks' door out and the Novelist's Study's door out are now called by where they lead too, as our map data
  reads more of the game's own layouts and door scripts. #1862 [NEEDS VERIFICATION by ear]
- **Movie subtitles follow the game's text language.** The animated cutscenes' subtitles are read when the voice
  language differs from the text language set in the game, not only with Japanese voices: English voices with Japanese
  or French text now read them too. If the text language can't be read, English is assumed. #1178
  [NEEDS VERIFICATION by ear]
- **Wearing off is on.** When a buff, debuff or ailment runs out at the start of a unit's turn, one line says who lost
  what (`battleWearOffs`), in place of the game's banners that name no one. It passed by ear on 2026-12-17. If you
  switched it off, it stays off. #1165
- **Battle and story lines name the item or attribute the game fills in.** With "More term names" on, "Obtained item!"
  and "Now weak to attribute!" say the item or attribute, such as "Now weak to Fire!"; an attribute icon says nothing.
  #108 [NEEDS VERIFICATION by ear]
- **Who a boost or drop landed on is on.** A skill or item that raises or lowers attack, defence, hit or evasion is now said with everyone it landed on, in one line ("Strohl attack up; Second enemy, defence down"), in place of the game's nameless banner. It passed by ear on 2026-12-15 and needs `battleBanners`. If you switched `battleStatChanges` off, it stays off. #1165
- **Battle pad chords swapped.** In a battle, `LB` with D-pad `Up` is now the previous enemy, as in the field, and `LB`
  with D-pad `Left` says the command wheel (`R3` held still does). A chord you changed stays; one you never changed
  moves, also when your settings file has the old default written out (for example by "Reset all keys"). #2075
  [NEEDS VERIFICATION by ear]

### Fixed

- **Objective key in dungeons.** The objective key now finds the game's markers kept in a field's other marker files,
  as the game loads them all. In some dungeon areas it said there was no marker when the game had one.
  #652 [NEEDS VERIFICATION by ear]
- **On the road to the royal capital, guide to objective leads through the exit.** It aimed at a spot beside the walkable
  ground, where the beep could hold you against an edge; now it aims where a recorded playthrough left the map. #1871
  [NEEDS VERIFICATION by ear]
- **Objective key on maps with two minimap floors.** Where a map's minimap shows two parts of it at the same height,
  the objective key now leads to the marker in the part you're in, instead of to the same spot in the other part,
  which ended in "No path found". #1871
- **Battle conditions replaced.** With the testing `battleConditions` on, a condition a hit gives in place of another
  (Poison over Malady, say) says the old one ends on that hit, not on the unit's next hit. A knocked-out unit is never
  said to get a new condition, and the conditions a knock-out clears aren't said ending when the unit is revived. #164
  [NEEDS VERIFICATION by ear]
- **Map bookmarks keep every save.** A bookmark added quickly after another is no longer lost after a restart, and a
  bookmarks file the mod can't read is kept as `map-bookmarks.json.bad` instead of being overwritten. #2173
- **Described movies wait for you (testing).** With movie cue pauses on, a described movie now waits at each described
  moment; `A`, `Enter` or `Space` lets it go on. A movie described at its moments has no summary read before it, since
  the summary gave away its ending; the recap stays on the details key once it is over. While it waits no press or
  mouse click reaches the game, so a press no longer skips the movie or lets it run on; to skip on purpose, let it go
  on, then press `Menu` or `Escape`. Switching away from the game and back no longer lets a waiting movie run on. #2160
  [NEEDS VERIFICATION by ear]
- **Battle, a party member's turn:** "Name's turn" and their HP are now said as their turn starts, not after your
  first button press on their command menu. #2157 [NEEDS VERIFICATION by ear]
- **A party member's basic attack is now named in more fights.** Where the game shows a basic attack's own banner,
  as in the Nord Mines boss fight, its hit is now said after "Attack" (or the guest's "Grius: Attack"), as #2131
  meant. #2146 [NEEDS VERIFICATION by ear]
- **Battle says a row move only when you make one, with the row: "Strohl, back row".** D-pad up or down on a member's
  turn moves them between rows; the line now names the new row, and the game's unnamed stance line after it is no
  longer said. Rows the game resets as a battle ends say nothing. "Your turn" is no longer said twice when a boss's
  intro ends. #2145 [NEEDS VERIFICATION by ear]
- **The repeat key works on the four newest screens.** With `repeatMoreScreens` on, R (or X on the pad) says skill
  inheritance, the Purify list, the appraisal results and the cooking count again. #2138 [NEEDS VERIFICATION by ear]
- **Tutorials name the mod's keys once, and say "the Main Menu" without a doubled "Menu".** The "For the mod's keys
  here" tip now ends only the first tutorial of a sitting, not every one. A button icon right before the menu it opens
  is no longer said as an extra word. #2134 [NEEDS VERIFICATION by ear]
- **A shop's Sell All row says the total.** On the Sell list, Sell All now says the money you'd get for selling
  everything ("Sell All, total 535 money, 1 of 5"), and the details key says it too instead of "No more details".
  Behind `shopValues`. #2133 [NEEDS VERIFICATION by ear]
- **Auto-walk starts while you hold the stick.** Pressing the walk chord while still walking with the left stick, as
  after a scene line or a battle stops auto-walk, no longer turns it straight back off; let go of the stick and push it
  again to take over. #2132 [NEEDS VERIFICATION by ear]
- **Party members' basic attacks are named.** The game shows no name for a basic attack, so only its target and damage
  were said. It now says "Attack", or "Attack on" the target you chose, and a guest who acts on their own says who,
  "Grius: Attack" (with `battleMemberTurn` on). #2131 [NEEDS VERIFICATION by ear]
- **On days the story leaves to you, guide to objective says "Your time is free; no set place to go".** In the capital
  before the 22nd and on the gauntlet runner it led to a guessed place or said "No objective marker in this area". #2111
  [NEEDS VERIFICATION by ear]
- **At night, while the necromancer is the objective, it leads to your bed at the inn.** It led to the dungeon, which is
  shut at night. #2111 [NEEDS VERIFICATION by ear]
- **While you look for Maria, it leads from the inn's district to the cathedral's.** It could stop at someone to ask on the
  way. #2111 [NEEDS VERIFICATION by ear]
- **Guide to objective answers when guidance has nowhere to lead.** With guidance carrying on by itself, in an area with
  no objective or on a free day, the key said "Guidance off" instead of answering. Now it says why each time, and guidance
  carries on at the next place to go; the guide key turns it off. #2111 [NEEDS VERIFICATION by ear]
- **In town, guide to objective leads to the dungeon while the necromancer is the objective.** It led to a side event or
  said "No objective marker in this area". #2110
  [NEEDS VERIFICATION by ear]
- **At night in the inns, guide to objective leads to the person or bed the story waits for.** It led to the front door,
  which the game keeps shut then, or said "No marker here; explore to continue". #2109 [NEEDS VERIFICATION by ear]
- **Routes across breaks in a dungeon's floor, testing.** With `routeCrossings` on, an objective past the edge of another
  floor is now led to on its own floor, over the spots where the game lets you jump. On map 167 of the first big dungeon
  the beep used to end on the lower floor, right under the door on. At such a spot the mod says "Jump up here" or "Jump
  down here" and "Face the beep and interact". #2102 [NEEDS VERIFICATION by ear]
- **Level-up points:** the level-up screen says "Stats increased." while it only shows a member's stats, and "Distribute
  Remaining Points" when there are points to put in, as the game does; it said the second both times. The first time,
  and on the screen keys key, you hear how to put a point in, take one out and reset them (#2101)
  [NEEDS VERIFICATION by ear].
- **The menu after a lost battle.** On the easiest difficulty it could be read as "Yes" and "No", with the last row
  silent. The mod now says its question and each row by its own words. Not yet heard in the game.
- **At an exit on the way, guide to objective no longer says you're at the objective.** Pressed at the exit that leads
  on toward it, it said "Already at the objective"; now it says "Already at the exit that leads on". #2073
  [NEEDS VERIFICATION by ear]
- **Hear the sounds plays the sounds you hear in the game.** In the settings menu (F2), Sounds and volume, Hear the
  sounds, each row now plays the file your sound set, sampled sounds and wall sound settings use, and follows a change
  made while the menu is open. The enemy pulse, the landmark chime and the blocked bump have rows, and the sonar's
  first-time tips name the sound the game plays, such as the gliding drop for pickups in sound set 3, and the
  recorded marimba note for people and wooden knock for exits when sampled sounds are on.
  [#2067](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2067) [NEEDS VERIFICATION by ear]
- **Objective guidance on Nord Forest Trail goes all the way to the mine.** The objective key used to say "Already at the
  objective" a little short of the way on; it now leads to the spot where the next area loads. #2049
  [NEEDS VERIFICATION by ear]
- **The objective key knows which floor a dungeon marker is on.** It no longer says "Reached the objective" on the floor
  below it. Where it finds no way up, it says "No full path found, guiding part of the way" and leads as near as it can;
  where the marker's floor has nothing to walk on near it, it says which way the floor is and starts no beep.
  #2048 [NEEDS VERIFICATION by ear]
- **Choices with hidden options.** When the game hides some of a choice's options, as on the mine's rest menu, each
  option says its own name and the count of those shown; before, options after a hidden one said the wrong name. #2041
  [NEEDS VERIFICATION by ear]
- **The objective key no longer holds the game up on large areas.** With several places to choose between, the mod now
  compares the ways to them while you play on, and says "Finding the way" first when what it says next depends on that.
  Pressing the key again, or leaving the area, drops the search. #2040 [NEEDS VERIFICATION by ear]
- **Guidance finds its way on large maps.** A long way round no longer ends in "No path found, pointing straight" only
  because the map is large, as on one dungeon floor late in chapter 1. #2035 [NEEDS VERIFICATION by ear]
- **Objective key on more dungeon maps.** On two maps of a chapter 1 dungeon the objective key said "No objective marker
  in this area". It now leads to the way into the next map, and up the first climb to where the next stage starts. In
  towns and other dungeons it also finds more of the ways toward the objective. #2023, #2022
  [NEEDS VERIFICATION by ear]
- **Guidance leads as far as it can.** Where the walking route breaks off before the target, the beep now follows it to
  the break and says "No full path found, guiding part of the way", instead of pointing through walls from the start.
  #2021 [NEEDS VERIFICATION by ear]
- **Archetype Tree, Unknown archetypes:** an archetype the tree shows as "Unknown" is now said as "Unknown", when you
  move onto it or jump to it, and the details key no longer gives away its description or affinities. The
  archetypes it needs are now named without the ranks and MAG setting too, and one the tree doesn't name is "Unknown".
  (#2011) `[NEEDS VERIFICATION by ear]`
- **The study page names every skill.** An Archetype opened to study at the Akademeia says all its skills as it opens,
  not only the first, and the details key (F3, or R3 on the pad) reads every skill's description. Y on the pad goes to
  the skills, where each move is spoken. Where the page has one tab, as early in the game, this is still being
  tested, so it's off unless you turn on `archetypeDetails`. #1997 [NEEDS VERIFICATION by ear]
- **Archetype Tree jumps on the pad:** `LB` with the D-pad no longer switches character before it jumps. `LB` alone
  switches character when you let it go. (#1996) `[NEEDS VERIFICATION by ear]`
- **Archetype Tree details:** the details key answers on the archetype the tree opens on, before any move. (#1995)
  `[NEEDS VERIFICATION by ear]`
- **No false level-ups on Return to Title.** Confirming Return to Title within a few minutes of a won battle no longer
  says level-ups for members whose numbers the game clears or fills in. #1988 [NEEDS VERIFICATION by ear]
- **Prices and Archetype names in dialogue.** A line that names a price or an Archetype says it, such as "500 MAG is
  required to channel the Mage.", instead of "value MAG" and "the class". When the mod can't read one, the line still
  reads as a sentence: "some MAG is required to channel the Archetype." #1974 [NEEDS VERIFICATION by ear]
- **Followers list names each row right.** Followers you haven't met yet no longer shift the names: each name is said on
  its own row, and a row for someone not met says "Not met yet", such as "Not met yet, 3 of 14". #1972
  [NEEDS VERIFICATION by ear]
- **No false level-ups after a load.** Loading a save, or going back to the title screen, within a few minutes of a won
  battle no longer says the difference between the two saves as level-ups, rank-ups or money gained. #1970
  [NEEDS VERIFICATION by ear]
- **Objective guidance in chapter 1.** When the objective's point lies inside a building or past the edge of the
  walkable ground, the objective key now leads to the nearest place you can walk to near it, such as the inn's door,
  instead of stopping at a wall on the way. On the walk to the Royal Capital at the start, it now leads on into the
  way out instead of stopping just short of it. #1871
- **Routes on the Nord Forest Trail and in the mine.** The beacon now knows the walkable gaps on these chapter 1
  fields, so on the trail it finds a route to the objective instead of saying "no path found", and in the mine it
  reaches the objective from more of the places you arrive at. #1821 [NEEDS VERIFICATION by ear]
- **The repeat key no longer talks over Jump to Map on an opened quest.** X on the pad is the game's there, so it says
  nothing; R still says the quest again. #1761 [NEEDS VERIFICATION by ear]
- **Lines said when they appear**: a dialogue line the game prepares while the line before it is still up can now wait
  for its place on screen instead of being said seconds early. Testing, off by default: `speech.lineWhenShown` (#1759)
  `[NEEDS VERIFICATION by ear]`.
- **Routes out of the Royal Army Camp.** In the camp the beacon finds a route through the gate and the door on the
  upper walkway, so it no longer says "no path found" toward the next objective. #1580 [NEEDS VERIFICATION by ear]
- **Battle event yes/no.** When Gallica offers to step in during a battle, the yes/no says the event's own question
  before Yes or No, not her last line, and the repeat key says it again. #1578 [NEEDS VERIFICATION by ear]
- **Game volume in the settings menu.** After a run that ended while the game was quieted, the settings menu could
  fail to lower the volume when another program was reading the volume file, and a failed lowering lost the level
  to put back at the next start. #1520
- **Remapped pad buttons in prompts.** With Confirm and Cancel swapped on the pad in Key Configuration, the Skip scene
  question and the Game Over screen now name the buttons they are bound to, not A and B; the name entry's last step
  names the bound buttons too. #1506
- **The settings menu holds passers-by too.** With "Settings menu pauses the field" on, people walking past in town no
  longer slide along the street while F2 is open; they walk on when it closes. #1483 [NEEDS VERIFICATION by ear]
- **The Archetype Tree's details key says the screen's MAG cost and every needed archetype.** The cost is now the one
  the screen shows, with your followers' discounts ("6900 MAG"), not the full price, and each archetype a node needs
  is said with its rank, even when the screen lists two ("Knight rank 20, Mage rank 10"). Still behind
  `archetypeTreeValues`. #933 [NEEDS VERIFICATION by ear]
- **Battle conditions.** With the testing `battleConditions` on, a hit that poisons or gives another condition now says
  it on that hit, read from what the hit gives rather than only from the unit's conditions. #164
  [NEEDS VERIFICATION by ear]
- **Routes where the walking map has a hole.** When you stand on a small patch cut off from the road, as on one stretch
  of the Main Road, the beacon now starts its route from the nearest road instead of saying "no path found". #1580
  [NEEDS VERIFICATION by ear]
- **Hear the sounds plays the landmark chime and enemy pulse at the field's own volume.** In the settings menu (F2),
  the two previews were louder than in the game.
  [#2067](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/2067) [NEEDS VERIFICATION by ear]
- **Menu keys said once.** The mod's menu keys are a first-time tip again, not repeated at every menu opening, and
  leave out keys of other screens (name entry, travel map, Archetype Tree). The game's keys still say on each opening.
  #1999 [NEEDS VERIFICATION by ear]

## 0.1.0 - 2026-12-09

### Added

- **Every mod action works from the controller.** Objective guidance is `LB` held with `Menu` in the field and on the
  travel map; the nearby list is `LB` with `L3`, the area description `LB` with `View`, the four-way scan `RB` with
  `R3`, and the nearby categories `RB` with D-pad `Down` and `Up`. In dialogue, `LT` and `RT` held with D-pad `Down`,
  `Left` and `Up` stop the speech, say who is speaking and say the line; in a battle, `LT` and `RT` with D-pad `Right`
  say the party's HP and MP, and `LB` with `Y` what the enemy looks like. Anywhere, `LT` and `RT` with `A` flag a scene
  description and with `B` say the screen's keys. Each chord can be moved in the settings file. #1787
  [NEEDS VERIFICATION by ear]
- **A new quest's start screen is said.** As it opens, the screen says the quest's kind, name, description and
  deadline; the repeat key says it again (with `speech.repeatRow` on). Testing, `speech.questStart`. The rank (the diamonds) is not said yet. #1766
  [NEEDS VERIFICATION by ear]
- **Archetype Tree list, testing.** With `speech.archetypeTreeList` on, the travel map list's keys (U and Y, or LB with
  D-pad Down and Up) move the Archetype Tree's cursor from archetype to archetype in tree order, saying each one's
  name, line and rank, whether it's studied, and its position in the list. #1728 [NEEDS VERIFICATION by ear]
- **A quick toggle for the sonar.** In free roam, End, or LB with B on the pad, turns the sonar on or off and says
  "Sonar on" or "Sonar off"; the setting is saved, as the Sonar row in F2 saves it. Passed by ear 2026-12-06; on for
  everyone. `field.sonarToggle` (#1727)
- **Memorandum tabs say their name.** Opening the Memorandum list or switching its tab says the tab, such as "Nature",
  before the first entry. Passed by ear 2026-12-06; on for everyone. `speech.memorandumTabs` (#1726)
- **A Royal Virtue rise says the virtue and how much it rose, testing.** With `speech.virtueRise` on, the rise line is
  said as "Your Royal Virtue of Courage increased by 2!", rather than without the amount. An idea from Unseen Desire.
  #1720 [NEEDS VERIFICATION by ear]
- **Keys to hear each party member in a battle.** `1` to `4` held (#1739), or LB with X, A, B and Menu on the pad, say
  party members 1 to 4; `'` and `;`, or LB with View for the next, pick what they say: everything, HP only, MP only or
  ailments only, kept in the settings file. Testing: `speech.battlePartyKeys` (#1719). The idea comes from Unseen Desire.
- **O guides to a late-game side mission's first door.** A waypoint for map 371 (mission row 89) leads there. It
  comes from a by-ear capture on 2026-12-05 (game build 548ddc95). #1708 [NEEDS VERIFICATION by ear]
- **Quick menu story and tutorial lists, testing.** The quick menu's story-so-far and Tutorials lists say each row's
  title before its position, as the System menu's do, with `speech.storyList` and `speech.tutorialList` on. #1702
  [NEEDS VERIFICATION by ear]
- **Status page from scripts (testing).** With "Status page from scripts" on, a member's Status page opened by a chest
  or event without the Party list says their name and values, as Y on Party does. #1691 [NEEDS VERIFICATION by ear]
- **Row toggles on the battle Party screen are said.** With `battlePartyScreen` on, LB or RB moving the focused party
  member or reserve ally between rows says "Front row" or "Back row". #1669 [NEEDS VERIFICATION by ear]
- **Door destinations from map data, testing.** With `field.doorDestinations` on, a chapter 1 door the game gives no
  name is called by where our map data says it leads, in the reach callout and the nearby list: "Door to the
  barracks, in reach". A door the data doesn't know is still "Door". #1619 [NEEDS VERIFICATION by ear]
- **Pickups have their own sonar voice and an "Item, in reach" callout.** Things to pick up sound as two quick bright
  coin-like notes, unlike people and objects, so one beside people isn't missed (`field.pickupVoice`, on; its volume
  is `limits.field.pickupVoiceVolume`). Walking up to one says "Item, in reach". #1584 [NEEDS VERIFICATION by ear]
- **Field enemies in the sonar, and a Squad Battle cue, testing.** With `field.enemyVoice` on, field enemies within
  `limits.field.enemyVoiceRange` (15 steps) sound as a low, uneasy throb, for awareness only. With
  `field.squadBattleCue` on, a low horn-like call plays from the enemy's side when one comes close enough to start a
  Squad Battle with the engage button (`limits.field.squadBattleReach`, 400 by default). #1583 [NEEDS VERIFICATION by
  ear]
- **Travel map destination list, testing.** With `speech.travelMapList` on, U and Y (or LB with D-pad Down and Up)
  jump the travel map's pin to the next or previous place you can travel to, nearest first, saying its name, quests
  and position in the list; the map's opening says where you are and how many places there are. #1579
  [NEEDS VERIFICATION by ear]
- **Action lines explain themselves, testing.** With `battleActionLines` on, the first three damage lines of a session
  say "damage" after the number ("Opening Volley: Enemy, 25 damage"), then the short form, and a tip says once ever
  that a line is the skill, the target, then the damage, and that eighths are the enemy's health left (#1577).
  [NEEDS VERIFICATION by ear]
- **Scene descriptions, testing.** With `speech.sceneDescriptions` on, a cutscene the mod has a description for gets a
  short summary after its first unvoiced line, a description of what is on screen when you press F (R3 on the pad) in a
  dialogue box, and a movie's description before it plays with its recap on F after. The hero is said by the name you
  typed, or "the protagonist" before you name him. No descriptions ship yet. #1563 [NEEDS VERIFICATION by ear]
- **A speech timing log.** The mod now writes `speech-timing.txt` beside its other logs: when each spoken line was
  queued, started, ended, cut or dropped, and how many buttons or keys you pressed (never which). Long lines are cut
  short in it, as they now are in the report log's line for a press's cut, a name you typed is written as `<name>`,
  and the last run's log is kept as `speech-timing.previous.txt`. It is for measuring how far speech falls behind
  play, so the team can decide what is worth saying. #1462
- **The Story list says each entry's title.** The System menu's Story list now says "Story" as it opens. Testing, with
  `storyList` on: each entry's title and position, such as "Death of a King, 1 of 42", and an opened entry's pop-up:
  its title, page count and first page, then each page as you turn to it. #1454
- **One line per battle action, testing.** With `speech.battleActionLines` on, an attack on several targets is said as
  one line once its hits are in, so none is lost: "Myriad Shots: 98, 170, 148, 125. Hulkenberg weak. Basilio
  Anxiety." A party member left under a quarter of max HP gets their HP at the end, an enemy's bar is said in eighths
  when it drops, and "Your turn" waits for these lines. Hit lines now name party members instead of "Fourth ally".
  #1449 #855 [NEEDS VERIFICATION by ear]
- **Enemies numbered left to right, testing.** With `battleScreenOrder` and `battleEnemyList` on, the leftmost enemy
  on screen is "First enemy" and "1 of 3" on the target cursor, the hit and action lines, the eighths summary and the
  enemy keys, from the first hit on. When the enemies' places can't be read, the enemy list's order stands. #1447 #750
  [NEEDS VERIFICATION by ear]
- **The settings menu quiets the field sounds.** While you roam the field, opening the mod's settings menu (F2) stops the
  mod's own field sounds (enemy sight zones, sonar, walls, route pings, the beacon) until it closes. On by default;
  `field.quietInSettings` turns it off. The field pause now writes `field pause: on slot=4` and `field pause: off` to the
  message log. #1446
- **Status page EXP to next level, testing.** With `speech.statusExpToNext` on, a member's Status page says the EXP
  they still need for their next level, as the page shows it, such as "15985 EXP to next level", instead of their total
  EXP. Nothing is said at level 99, or when it can't be worked out. ATK and DEF aren't said yet. #1412
  [NEEDS VERIFICATION by ear]
- **Sort label on the Equipment item list, testing.** With `equipmentMenu` on, LB or RB on the weapon or armour list
  says "Sorted by Hit" and the like (weapons Atk, Hit, Newest, Rarity; armour Def, EVA, Newest, Rarity) before the row.
  Accessories and gear say nothing new yet. #1368 [NEEDS VERIFICATION by ear]
- **A mod key warns when the game uses it too.** Rebinding a key in the settings menu onto a key the game's own action
  holds, where both work, says "F is also the game's Melee in a battle. Keep it? Yes or no." A saved key the game has
  since taken is said once at start. #1207 [NEEDS VERIFICATION by ear]
- **Pad chords of your own (testing).** With "Change keys in F2" on, each mod action has a "your pad chords" row: press
  A, hold the buttons and let go, and the mod says them back. Up to two per action; B alone cancels, X clears them,
  and the action's own keys keep working. A chord another mod key uses is refused; one the game's buttons share is
  said and asks to keep it. #1188 [NEEDS VERIFICATION by ear]
- **Battle reserve allies say their health, testing.** With `speech.battleReserveHealth` on, each reserve ally on the
  battle Order menu's Party screen says their HP, MP and front or back row after their name, as the active members do.
  #1102 [NEEDS VERIFICATION by ear]
- **Notices can wait for a voiced line (testing).** With "Hold notices for voices" on, the area, date, mission,
  "Autosaving", tips and settings notices wait while a voiced dialogue line plays, for at most 6 seconds; danger alerts,
  dialogue and your own moves are never held. #1091 [NEEDS VERIFICATION by ear]
- **Memorandum entries say their titles.** Each entry on the Memorandum list says its title before its position, and
  the list says "Memorandum" as it opens; passed by ear 2026-12-05, `speech.memorandumList`. With
  `speech.memorandumEntries` on (testing), opening an entry says its title and text. #1087 [NEEDS VERIFICATION by ear
  for the entry text]
- **Screen keys, testing.** With `speech.screenKeys` on, F11 says the game's keys for the screen you are on (field,
  battle, dialogue, menus, the main menu, the settings, the travel map, the name entry), with your bindings from Key
  Configuration, then the mod's keys there. With `speech.screenKeysOnOpen` on, menu screens say the same as they
  open. An idea from Unseen Desire. #1029 [NEEDS VERIFICATION by ear]
- **Flag a scene description, testing.** With `descriptionFlags` on, pressing `8` during or up to 30 seconds after a
  scene description writes a flag to the report log: once for too long, twice for wrong, three times for missing
  something, four times to clear it. A one-time tip names the key. For contributors, the script table tool's
  `coverage` command counts each chapter's scenes against the scenes described, and Debug builds log each description
  anchor as it fires. #1021 #1019 [NEEDS VERIFICATION by ear]
- **The settings menu pauses the field, testing.** With `field.pauseInSettings` on, opening the mod's settings menu (F2)
  while you roam the field stops it, so enemies stand still while you change settings, and it moves again when the menu
  closes; not in battle or in the game's own menus. An idea from Arcana. #955 [NEEDS VERIFICATION by ear]
- **Archetype Tree descriptions, testing.** With `speech.archetypeTreeDescription` on, the details key (F3, or R3 on
  the pad) on the Archetype Tree says the archetype's description, from the game's text, before whether it is studied
  or what it needs. #933 [NEEDS VERIFICATION by ear]
- **Type your name with only a controller (testing).** On the name entry screen, press any pad button to open a
  spoken on-screen keyboard. It offers a ready name, Alex, first: press A to use it. Otherwise the D-pad moves on a
  QWERTY keyboard, A types, B deletes, Y turns capitals on or off, X or R3 reads the name so far, and Start finishes.
  If you type on a keyboard there, nothing changes. Setting `nameEntryKeyboard`, off until tested by ear. #870
- **3D audio for headphones, testing.** With `field.hrtf` on, the beacon, the sonar, the route ping and the sight zone
  sound from around your head, in front, behind and above, through a measured head (MIT's KEMAR) instead of panning
  left and right; switch it off and on to compare. Off by default. #834 [NEEDS VERIFICATION by ear]
- **Describe the area, testing.** With `field.areaDescription` on, P in the field says a short, hand-written
  description of the place you are in, or its name when it has none yet. Chapter 1's descriptions are still to be
  written, so for now it says the place's name. #698 [NEEDS VERIFICATION by ear]
- **Message log lines read aloud.** With the testing `messageLog` setting on, each line of the game's message log
  says its speaker, its words and its position as you move through it, such as "Gallica: Let's go. 24 of 29".
  ([#685](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/685)) [NEEDS VERIFICATION by ear]
- **A developer key logs waypoints for the objective guide, Debug builds only.** F9 writes a `waypoints.json` entry for
  where you stand to the dev logs, so chapter 1's objective gaps can be filled in; a Release build leaves F9 to the
  game. #652, #1097
- **Recorded sounds in sound set 3, testing.** With `field.sampledSounds` on and sound set 3, the battle hit sounds,
  the blocked bump and the sonar's people, objects and exits play short recorded sounds from Kenney's CC0 packs
  (credited in `CREDITS.md`). Every other sound stays generated, and the meanings don't change (ADR 0033). #636
  [NEEDS VERIFICATION by ear]
- **Save slot level, testing.** With `speech.saveSlotDetails` on, a save or load slot says its level before its
  playtime and date: "Slot 1, level 1, 7 minutes, month 6, day 2". The place before the level is in development builds
  until it is checked by ear. #622 [NEEDS VERIFICATION by ear]
- **Equipment effects.** On the Equipment screen's slots, the details key (F, or R3 on the pad) now says a worn item's
  effect after its description, and the slot line says it too when it is short, such as "Prevents Frostbite". An
  accessory's effect is left to its description, which already says it. #217 [NEEDS VERIFICATION by ear]
- **The Followers list says each follower's rank.** A row says "Gallica, Mage, rank 8, 1 of 14" instead of "Gallica,
  Mage, 1 of 14"; a follower at rank 0, or one whose rank can't be read, is said as before. Game build 548ddc95. #199
  [NEEDS VERIFICATION by ear]
- **Calendar events, testing.** With `speech.calendarEvents` on, a Calendar day says the events the game lists for it
  after its date: "Waters Day, day 27 of 30, Day of the Hero". Discounts are not said yet. #193
  [NEEDS VERIFICATION by ear]
- **The date panel is said, testing.** With `field.hudDate` on, the date panel on the right of the screen is said as
  "Watersday, month 6, day 2, afternoon": when you take control after loading, and again whenever the day or the time
  of day changes. "Where am I" ends with it too. The temperature and weather aren't said yet. #192
  [NEEDS VERIFICATION by ear]
- **The objective key can guess from the story (testing, off).** With `field.objectiveStoryTriggers` on, where an
  area has no marker or waypoint for the objective, O guides to the next story trigger the game's own scripts say is
  open now, or to the exit into the next area when it holds it; otherwise O works as before. #652
  [NEEDS VERIFICATION by ear]

### Changed

- **Sound set 3's sonar always has room for an exit.** With `field.sampledSounds` on, exits sound every loop, and one
  of the sonar's 3 sounds is kept for the nearest exit in range, so nearer people and objects no longer crowd it out.
  With no exit in range the sounds go to the nearest things as before. Sets 1 and 2 are unchanged. #636
  [NEEDS VERIFICATION by ear]
- **The enemy pulse is about 4 dB louder.** The pulse that sounds from enemies near you is easier to hear over the
  dungeon music; the music is unchanged. #1795 [NEEDS VERIFICATION by ear]
- **The on-screen keyboard's ready name fits the prompt.** At the protagonist's name prompt it offers Will, the game's
  stock name; at your own name prompt it still offers Alex. Refs #1789 [NEEDS VERIFICATION by ear]
- **92 testing features are now on by default** for the first stable release (chapter 1 from a new game through the
  tutorial and the first boss). Speech: policy, all the battle lines (action lines, hit style, enemy list and numbering,
  skill weakness, turns, results, level-ups, conditions), the dialogue extras (narration, movie subtitles, message log,
  repeat keys, scene descriptions) and the menu extras (quest start, level-up points, key config, name entry, shops,
  tutorials, story list, screen keys, travel map list). Field: object and people lists, auto-walk, the map cursor,
  landmarks, objective exits and story triggers, strike reach, enemy voice, the date panel and the audio refinements
  (HRTF, head shadow, panning, muffle). Still testing: battle results text, the squad battle cue, the voice hold and
  the F2 pause, plus seven map-cursor and height features not reached in chapter 1. A value in your `settings.json` still
  wins. The release run, deployed without the testing opt-in, decides: anything that fails goes back to testing.
  [#1783](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1783) [NEEDS VERIFICATION by ear]
- **The objective beacon no longer says "reached" a floor below.** Where a waypoint gives its floor, as on the burning
  fort's spiral, the beacon ends only when you stand on that floor. #1777 [NEEDS VERIFICATION by ear]
- **The enemy hiss reaches 30 steps and fills the pulse's gaps.** With the testing `enemyVoice` on, the hiss now defaults to 30 steps, so the pulse covers to 20 and the hiss runs from 20 to 30. An enemy only loses its hiss while the pulse is sounding it: a 4th enemy inside 20 steps, or any enemy while the pulse is off or held back (outside free roam), still hisses. #1769 [NEEDS VERIFICATION by ear]
- **The enemy pulse reaches 20 steps and is a little louder.** Enemies pulse from 20 steps away instead of 15, about 2 dB
  louder. An enemy inside the pulse's range no longer also gets the sonar's enemy hiss (`enemyVoice`); the hiss plays
  only for enemies outside it. #1762 [NEEDS VERIFICATION by ear]
- **Party member keys on 1 to 4, shared with the game by hold or tap.** In a battle, hold `1`, `2`, `3` or `4` to hear
  that party member; a tap of `1`, `2` or `3` still does the game's Retry, Status or Auto-Battle. `4`, and any key you
  rebind a slot to that the game doesn't use there, speaks at once. The hold time is `sharedKeys.holdTime`, 200 ms by
  default. F2 refuses a key the game holds or repeats, such as the movement keys. Testing: `speech.battlePartyKeys`
  (#1739).
- **The next-enemy key says the targeted enemy, testing.** With `battleEnemyList` on, `K` (or its pad chord) no longer
  steps through the enemies: it says the HP, place and affinities of the enemy the target cursor is on, or was last on,
  the same each press, or "No enemy selected" before any target this battle. The enemy keys also name an enemy by its
  own name, not "First enemy", before the target cursor has been on it. #1725 [NEEDS VERIFICATION by ear]
- **The pad mark chord is now LT and RT held, then Menu.** It was View and Menu together, whose first button also
  opened the game's menu or Travellers' Voices. If you set `report.markButtons` yourself, your chord stays. (#1721)
  [NEEDS VERIFICATION by ear]
- **Battle moves are named as they start.** With `battleActionLines` on, the move and the target you chose are said
  as the move starts, "Skill on Spear Foe" or "on all enemies", instead of after a silent animation; the line after the
  hits gives only the result, "533 damage, weak" or "Missed". An enemy's move says its name as it starts and its target
  with the result. A move the game's own banner describes keeps its name too, so the speech timing log no longer lists
  it as dropped. #1709 [NEEDS VERIFICATION by ear]
- **Every nearby enemy pulses.** Each field enemy within 15 steps, up to the 3 nearest, gives a quiet, slow pulse from
  where it stands; one that can see you pulses louder and three times as fast. Replaces the sight-zone sound.
  `field.sightZones` #1704 [NEEDS VERIFICATION by ear]
- **Set 3's pickup sound is a soft rising drop**, so it no longer sounds like "enemy noticed you". #1704
- **Objective guidance climbs the burning fort.** In the chapter 1 fort, `O` now leads up the stairs point by point to
  the door, then on to the objective, instead of to a door on another floor. The campfire and the next map's exit
  have targets too. #1582 [NEEDS VERIFICATION by ear]
- **Enemy HP in eighths, by name.** The enemy HP keys, the status key and the target line say an enemy's bar in eighths,
  as the game shows it, never the number: "Feral Hundo, about 4 eighths left". An enemy the target cursor has named is
  said by that name there and in its hit and action lines, "Mage Fire: Feral Hundo, 69, defeated"; `battleEnemyMaxHp`
  has no effect now. #1577 [NEEDS VERIFICATION by ear]
- **Details and name read-back keys no longer clash with the game.** The details key (menus and dialogue scene
  descriptions) is now `F3` instead of `F`, which the game uses for fast-forward and Change Name, and the name entry
  read-back is `F4` instead of `Ctrl` and `R`, which your screen reader's `Ctrl` silenced. A key you saved keeps its
  value. Part of [#1575](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1575).
  `[NEEDS VERIFICATION by ear]`
- **Speaker names default to on change.** A fresh install says the speaker when the speaker changes, voiced or not; `unvoiced` (unvoiced lines only) is still a choice, and a saved value is kept. #1568
- **Shorter battle action lines, testing.** With `battleActionLines` on, a status every enemy hit shares is said once,
  "All weak", several enemies' bars are one summary by place, "First 2, second 3, third 2 eighths", and a party member
  healed during an attack on enemies gets their own line, "Basilio healed 26", instead of a number among the damage.
  #1555 [NEEDS VERIFICATION by ear]
- **The people sonar sounds only people you can talk to, testing.** Passers-by no longer ring, whatever
  `hidePassersBy` says, and the first-time tip says the ringing shows where people are and that N then G takes you to
  one. #1541 [NEEDS VERIFICATION by ear]
- **The sight-zone hum and the enemy voice move above the music.** The game's music is busiest from 100 Hz to 1 kHz,
  so the `field.sightZoneSound` hum is now two high pure tones (E7 and A7, about 2.6 and 3.5 kHz) at the same
  loudness, and the sonar's enemy voice (`enemyVoice`, testing) is a high fluttering hiss around 3 kHz with no pitch
  in place of the low throb, keeping its 5 Hz flutter. #1159 [NEEDS VERIFICATION by ear]
- **Scene-start notices come as one line.** When the area, date, mission and "Autosaving" wait behind other speech,
  they are said together as one line at their turn, instead of one by one over the next scene's voiced lines. #1091
  [NEEDS VERIFICATION by ear]
- **Screen keys from the game's prompt lists.** In the field, F11 now says E to talk or check, not Space, and then the
  field's prompts (Map, Menu, Save, Log and the rest); in dialogue it adds Auto, Log and Skip the scene. #1029
  [NEEDS VERIFICATION by ear]
- **The enemy noticed and gave-up sounds move above the music.** With `field.enemyAwareness` (testing) and sound set 1
  or 3, an enemy noticing you plays a high siren of clear pings (B7 and F7, about 4 and 2.8 kHz), and one giving up
  plays three softer falling mallet notes from about 3.1 kHz down to 2.1 kHz, all sliding down a minor third across
  the cue (the last to about 1.8 kHz) so it sounds like falling away, both from the enemy's side. Set 2 keeps the
  plain notes. An enemy that goes straight into an attack plays and says nothing, since the game sounds its own
  attack; it still plays the gave-up sound when that chase ends. #649 [NEEDS VERIFICATION by ear]
- **Sound set 3's recorded sounds, tuned by ear.** With `field.sampledSounds` on, the person sonar is a soft, ringing
  marimba note (VSCO 2: Community Edition, CC0) in place of the sharp, short pluck, the exit knock is about 8 dB
  louder, level with people and objects, and the blocked bump is 3 dB louder. #636 [NEEDS VERIFICATION by ear]
- **Sound set 3 levels, second pass.** With `field.sampledSounds` on, the object sonar is about 3 dB louder and the
  blocked bump another 3 dB louder; the enemy gave-up sound is about 3 dB quieter in every set. #636
  [NEEDS VERIFICATION by ear]
- **Auto-walk starts the beep itself:** pick a thing on the nearby list, then H, or LB with Y on the pad, walks you
  there, saying "Guiding to" and its name; with nothing picked it walks to what the beep guides to or the objective,
  and otherwise says "Pick something from the nearby list first". #184 [NEEDS VERIFICATION by ear]
- **Held notices wait only as long as the voice (testing).** With "Hold notices for voices" on, a field remark's short
  voice clip holds notices for the clip's own length, not for as long as its text would take, and a line with no voice
  holds nothing. #1091 [NEEDS VERIFICATION by ear]
- **The story guess knows chapter 1's doors (testing, off).** With `field.objectiveStoryTriggers` on, O can now guide
  to a story trigger that is a door, at the door's place, and calls it the exit when the door leads to another area. A
  door with no known place is skipped as before. #652
  [NEEDS VERIFICATION by ear]
- **The Skip prompt names the bound back key.** It says the key Cancel is bound to instead of always Escape, and the sound library no longer names F8 for the mark key. (#1506)
- **Settings questions say how to answer.** A yes or no question in the settings menu ends with "Y or N" on the keyboard or "A or B" on a pad, and asks again with it. (#1662)
- **EXP to next level is on.** A member's Status page says the EXP still needed for the next level; passed by ear
  2026-12-04. `speech.statusExpToNext` (#1412, #1165)
- **Camp Skill costs are on.** The camp Skill list says each skill's cost, such as "Dia, 3 MP, 2 of 8"; passed by ear
  2026-12-01. `speech.skillMenuCosts` (#1104, #1165)
- **Enemy sight zones sound before an enemy sees you.** The pulse passed by ear 2026-12-05.
  `field.sightZones` (#693, #1165)
- **Save slot details are on.** Each save and load slot says its date, playtime and details; passed by ear 2026-12-04.
  `speech.saveSlotDetails` (#622, #1165)
- **Sampled sounds are on.** Sound set 3 plays its recorded sounds by default; passed by ear 2026-12-05.
  `field.sampledSounds` (#636, #1165, #1704)
- **You can change the mod's keys and pad chords in F2.** Capture, clash warnings and yes/no keys passed by ear 2026-12-05.
  `speech.keyRebinding` (#1166, #1165)
- **The Equipment menu is on.** Its slots, gear, effects and sort are spoken; passed by ear 2026-12-04.
  `speech.equipmentMenu` (#217, #1368, #1165)
- **Enemy awareness is on.** The noticed and gave-up sounds and "Enemy noticed you" play for everyone; passed by ear
  2026-12-05. `field.enemyAwareness` (#649, #1165, #1704)
- **A door the game doesn't name says where it leads, such as "Door to the barracks".** Passed by ear 2026-12-05.
  `field.doorDestinations` (#1619, #1165)
- **Difficulty descriptions are on.** New Game's difficulty list says what each option does; passed by ear 2026-12-01.
  `speech.difficultyDescriptions` (#1271, #1165)
- **Calendar month is on.** The Calendar says its month on opening and when it changes; passed by ear 2026-12-03.
  `speech.calendarMonth` (#193, #1165)
- **Calendar events are on.** The Calendar says a day's events, such as Day of the Hero; passed by ear 2026-12-04.
  `speech.calendarEvents` (#193, #1165)
- **Skill costs are on.** The battle skill and Synthesis lists say what a skill costs, such as "4 MP"; the same reader
  passed by ear in the camp Skill list 2026-12-01. `speech.battleSkillCosts` (#165, #1104, #1165)
- **Battle enemies are numbered left to right.** Passed by ear 2026-12-05; it needs the enemy list, which is still off.
  `speech.battleScreenOrder` (#1447, #1165)
- **Reserve members on the battle Party screen say HP, MP and row.** Passed by ear 2026-12-05.
  `speech.battleReserveHealth` (#1102, #1165)
- **Archetype rank-ups are on.** After a won battle, each member whose archetype ranked up is said, old and new rank;
  passed by ear 2026-12-01. `speech.battleRankUps` (#1093, #1165)
- **The battle Party screen says each member's name, HP, MP and row.** Passed by ear 2026-12-05.
  `speech.battlePartyScreen` (#258, #1165)
- **Battle item counts are on.** The battle item list says how many of each item you hold; passed by ear 2026-12-03.
  `speech.battleItemCounts` (#937, #1165)
- **The battle HP and MP key is on.** `M` says each party member's HP and MP; passed by ear 2026-11-24.
  `speech.battleHpMp` (#692, #1165)
- **Battle confirm prompts are on.** Retry and the other confirm prompts say their question before Yes or No; passed by
  ear 2026-12-03. `speech.battleConfirms` (#262, #1165)
- **P describes the area by default.** It says the place's description, or its name when it has none yet. Passed by
  ear 2026-12-06. `field.areaDescription` (#698, #1165)
- **The Archetype Tree says an archetype's description on F3 or R3.** Passed by ear 2026-12-05.
  `speech.archetypeTreeDescription` (#933, #1165)
- **A new default is told once, never forced.** If your saved sight zone sound differs from the new recommended one, the settings menu says so once and keeps your choice. (#1662)
- **The report log names each sound cue.** Each one-shot cue is noted when played, and an F8 mark lists the last few from the previous 5 s; contributor-facing. (#1671)

### Fixed

- **Archetype Tree jumps leave the game's memory alone.** The buffers the mod hands the game when it moves the
  Archetype Tree's cursor onto a node are now 64 bytes, well past the 8 the game writes or reads through them. #1798
- **A stop on the way along a guided route no longer says "Reached".** Passing a point of a multi-point route, such as the
  bottom of the fort stairs, plays the soft mark sound and the beep carries on to the next point; only the last point
  says "Reached". #1796 [NEEDS VERIFICATION by ear]
- **A later name prompt no longer borrows an earlier name.** The name confirmation's question says only the name read
  from the prompt just used, never one typed at an earlier prompt minutes before. #1789 [NEEDS VERIFICATION by ear]
- **Release builds speak what test builds did.** Items handed out in scenes, the save lists' places, the shop's
  quantity and a newly learned archetype are now said in release builds too; their hooks had been left out. (#1788)
- **Battle results after a fight with no opening wipe:** a fight that starts without the usual battle wipe now says
  its results line, rather than staying silent after an earlier fight's results.
  [#1764](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1764) [NEEDS VERIFICATION by ear]
- **Repeat on the pad in Key Configuration:** X now says the focused row again there, as R does, and R works again
  right after cancelling a rebind with Esc; both stay silent while the page waits for a key to bind. Part of
  [#1305](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1305), fixing
  [#1756](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1756) and
  [#1753](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1753). [NEEDS VERIFICATION by ear]
- **The Archetype Tree's list goes line by line, and archetype details name their tabs better.** U and Y now step
  through each line as it sits on the tree, from its base out, saying the line's name when it changes ("Mage line"),
  with the study state once the cursor lands and no repeat of the same archetype after. Archetype details open with the
  archetype and the character, on the first tab after a reopen, and name the tabs a switch to the right reaches; a
  first switch to the left may still name the wrong tab. #1728 #219 [NEEDS VERIFICATION by ear]
- **The enemy keys hear the target you choose.** With `battleEnemyList` and `battleTargetSpeech` on, `K` (or its pad
  chord) says the enemy whose name was just said as the target, where it said "No enemy selected" before; with
  `battleEnemyTarget` on too, `J` and `L` start from it. #1725 [NEEDS VERIFICATION by ear]
- **Objects to examine leave out scenery.** The nearby list and the sonar keep only field objects a pickup is tied
  to, so a floor with nothing to interact with stays quiet. `field.examineObjects` #1713 [NEEDS VERIFICATION by ear]
- **Set 3's objects no longer sound like a pickup.** With `field.sampledSounds` on they keep the bell-like hum instead
  of a bright glass chime. #1713
- **The sonar no longer sounds things on another floor.** Something more than 600 units above or below you is left
  out, except the exit the guide leads to; nearer heights still sound higher or lower. A pickup stays "Item" until
  you take it, as a sighted player sees it; the testing `field.pickupNames` setting is gone. #1710
  [NEEDS VERIFICATION by ear]
- **Status lines wait for the event to end.** With "Hold notices for voices" on (testing), the area, date, mission
  and "Autosaving" no longer start in the middle of a scene or field event when you advance its line; they are said
  once you can walk again. #1705 [NEEDS VERIFICATION by ear]
- **Battle lines no longer wait for a key press with NVDA.** With the speech policy on, a battle line queued behind
  another, such as a heal after a hit, is said once the line before should have ended, instead of waiting up to 9
  seconds or until the next key press; and the target name on the target screen is no longer dropped after a long
  turn. #1699 [NEEDS VERIFICATION by ear]
- **The mission line follows the fort's own objective.** In a story dungeon, such as the Northern Border Fort, the
  mission line and L now say the dungeon's current objective, as the game's mission box does, and speak each new
  step. On the fort, O no longer stops at the fire-scene spot after the camp scene; it guides on to the stairs door.
  #1698 [NEEDS VERIFICATION by ear]
- **Battle action lines come right after their hits.** With `battleActionLines` on, each line is said 0.4 seconds
  after the action's last hit, not when the next turn starts, so it no longer waits behind the next turn's lines; a
  heal just after an attack is said at once too. A hit that misses or is nulled now says so, "First ally missed",
  instead of leaving the skill's name alone. #1679 [NEEDS VERIFICATION by ear]
- **The battle-winning hit is said at once.** With `battleActionLines` and `battleEnemyList` on, the action that
  defeats the last enemy says its damage, weakness and "defeated" right after the hit, not about 3 seconds later just
  before "Victory". #1668 [NEEDS VERIFICATION by ear]
- **Bookshelves are no longer items.** In the Novelist's Study, the bookshelves to read were sounded and said as
  items; they are now things to examine, by their book's title, and one beside a thing to examine is no longer
  sounded twice. #1664 [NEEDS VERIFICATION by ear]
- **Guidance stops after a story scene.** When a scene starts, the beacon stops instead of resuming toward the old
  target, and says "Guidance off" once you can move again (the first time, with the key for the next step). Coming back
  on another map says it too. #1581
- **Guidance finds more routes.** Routes now go up stairs the map data leaves out, start from the main area when you
  stand on a stray patch beside it, and head for the edge of the map when the objective lies past it, as on the Main
  Road. #1580
- **Travel map list keys work with the pin on a place (testing).** With the travel map list on, U and Y (LB with the
  D-pad on the pad) now step through the places with the pin resting on one, where they did nothing; the opening
  line with the keys is no longer cut by the place under the pin, which now follows it. #1579 [NEEDS VERIFICATION by ear]
- **Travel map list keys work when the map is opened from the camp (testing).** Later in the game, opening the travel
  map from the Gauntlet Runner's camp menu left U, Y and O doing nothing; the list now checks the same menu the game's
  own pin does. #1579 [NEEDS VERIFICATION by ear]
- **Yes/no questions.** The level-up confirm ("End point allocation?"), and a yes/no that opens under a message line,
  such as a battle event's prompt, say their question before Yes or No, even when a press cut the line; the repeat key
  on an open yes/no says the question, then the focused answer. #1578 [NEEDS VERIFICATION by ear]
- **Battle results after a story fight.** A fight that ends with no "Victory", such as chapter 1's first story fights,
  now says its results line 3 seconds after the results screen comes up, once, and the last action's line, such as the
  killing blow, is said before it instead of after the level-up screens. #1576 [NEEDS VERIFICATION by ear]
- **The command wheel and the guidance beep no longer take the game's keys.** On the keyboard the command wheel is now
  `F6` instead of `C` (Back in a battle), and the guidance beep `Y` instead of `G` (Fae Sight). A key you saved keeps
  its value. `J`, `K` and `L` still belong to the mod in the field, so they no longer turn the camera; the right stick
  does. Part of [#1575](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1575).
  `[NEEDS VERIFICATION by ear]`
- **A first-time tip is no longer said twice.** A tip cut off after it had been speaking for a second and a half now counts as heard; only one cut in its first moments is said once more. #1567
- **Name entry's confirm step says both buttons.** After typing a name you hear how to change it and how to confirm it,
  with your bound keys on the keyboard ("F to change the name, Tab to confirm.") or "Y to change the name, Menu to
  confirm." on a pad. #1566 [NEEDS VERIFICATION by ear]
- **Settings questions by keyboard.** A settings page's Return to default settings and save-changes dialogs say their
  question when a key opens them (Tab, C or Escape, as bound), not only a pad button. #1565 [NEEDS VERIFICATION by ear]
- **Name entry: the pad's on-screen keyboard opens after keyboard typing.** With the testing setting
  `nameEntryKeyboard` on, a pad press opens it even after you typed on the keyboard, so you can switch between them.
  #1542
- **A mouse click's Skip screen is said too, testing.** With `speech.skipSceneQuestion` on, the Skip screen a click
  opens during a movie says "Skip scene?" like the one Start or Escape opens. #1540 [NEEDS VERIFICATION by ear]
- **The field keys no longer leak their first press, testing.** With `field.lockPause` on, the first press of a field
  key that is also a game key, such as L, just after a map loaded turned the camera for a moment; the key is now kept
  from the game in the field while the game still locks the controls, and acts once the lock ends. #1539
  [NEEDS VERIFICATION by ear]
- **Key Configuration says the arrow keys.** Move Cursor Up, Down, Left and Right were said as "Num 8", "Num 2", "Num 4"
  and "Num 6"; they are now said as the arrow keys, and Home, End, Page Up, Page Down, Insert, Delete and Num Lock by
  their own names. #1538 [NEEDS VERIFICATION by ear]
- **The sonar's first-time tip for people names your keys.** It said "press N to pick them, then G"; it now says the
  keys you have bound to step to a thing and to guide you to it. The Game Over and Skip scene lines already name your
  bound Confirm key. #1506 [NEEDS VERIFICATION by ear]
- **Walls stay audible while the guidance beep guides.** The beep no longer ducks the wall sounds: the duck took them
  12 dB down, and by ear they all but vanished. A route ping still softens them briefly. #1484 [NEEDS VERIFICATION by ear]
- **The character no longer walks while the mod's settings menu is open.** With F2 open, the left stick no longer
  reaches the game, so moving the stick doesn't walk the character. #1483
- **People you can listen to are named, testing.** With `field.checkPrompts` on, someone the game prompts you to listen
  to (overhearing) is listed with people by their name and called out as "Igniter Shopper, listen, in reach", not as
  "Something to examine". #1455 [NEEDS VERIFICATION by ear]
- **Equipment says what it asks and what it wears.** The strongest-equipment prompt says "Change equipment? Yes, 1 of 2"
  instead of "1 of 2" alone (#1452), and a slot row says its worn item's stats before its position, "Weapon, Wind God's
  Gale, Attack 350, Hit 96, 2 of 5", with the equipment tables on (testing). The item's effect text is not said yet:
  its source is unknown [NEEDS VERIFICATION]. Game build 548ddc95. #217 [NEEDS VERIFICATION by ear]
- **Opening the Party page with the pad should be spoken.** A press no longer cuts a line said just before the mod saw
  it, the likely cause of the silence (not confirmed from a log); each press stop is logged with what it cut. #1451
- **Battle results say the right amounts once.** After a win the mod no longer says gains from before the fight (a
  fight with no opening wipe, such as a mimic chest) ahead of the results screen's line, and the repeat key no longer
  says that line again after the screen has closed. #1450 [NEEDS VERIFICATION by ear]
- **Moving no longer cuts the battle results line.** With the speech policy on, a menu move or key made while the
  results line is said now waits for it to end, the latest move only. #1450 [NEEDS VERIFICATION by ear]
- **Battle action lines name enemies and keep their order, testing.** An enemy's exception now uses the name the target
  cursor said for it: "Slam Shatter: 516, 522, 495. Spear weak." Two enemies of the same name keep their place
  ("Third enemy"). With the speech policy on, situation banners, new conditions and each member's turn line now wait
  behind the action lines instead of going ahead of them. An ambush's "Enemy turn" waits about 2 seconds for
  "Ambushed", so a battle whose ambush wipe the mod misses still says its first turn. #1449 #855 [NEEDS VERIFICATION
  by ear]
- **Two same battle lines in a row are both said.** With `speech.policy` on, an action's line, a new condition, a turn
  or a result that repeats the line just said is no longer dropped as a repeat. #1449 [NEEDS VERIFICATION by ear]
- **Battle targets keep up with the cursor.** With the speech policy on (testing), moving the target cursor cuts the
  target line still being said instead of queuing behind it, and a skill that covers several enemies says each one's
  own place, not the first one's three times. #1448 [NEEDS VERIFICATION by ear]
- **`O` stops objective guidance when pressed again.** Pressing `O` while the beacon runs stops it and says "Guidance
  off", as `G` does, instead of restarting it. #1445
- **The Party list's warning box says "Warning".** Pressing A on some Party rows opens a warning
  box that was silent (and before that said "1"); it now says "Warning". Its own text isn't read yet. #1417
  [NEEDS VERIFICATION by ear]
- **More people are named, testing.** With `field.peopleNames` on, people the game places through its follower table,
  such as the Paripus Woman on Sunlumeo Street, are called by the name the screen shows instead of "Person", also when
  the people table names them only through their character. #1404 [NEEDS VERIFICATION by ear]
- **"Equipped" stays on the worn item after a sort, testing.** With `equipmentMenu` on, sorting the Equipment item
  list with LB or RB no longer leaves "equipped" on the row the list opened on: it follows the worn item. #1368
  [NEEDS VERIFICATION by ear]
- **Memorandum entries page by page, and the brightness slider's level.** With `speech.memorandumEntries` on
  (testing), an opened entry says its title, "page 1 of 2" and that page only, and each page turn says the page's
  number and text, so the next press no longer cuts a whole entry. With `speech.settingsValues` on (testing), moving
  the Screen Brightness slider says the new level once it stops. #1087 [NEEDS VERIFICATION by ear]
- **Synthesis rows say the HP cost and "Weak".** The Synthesis list says an HP percent cost as the HP the screen shows, such as "136 HP" for 25 percent of 546, and adds "Weak" when the target is weak to the skill, as the skill list does. #924 #1453
- **Enemy sight zones stop at walls and floors (testing).** The `field.sightZones` warning no longer sounds when a wall
  stands between you and the enemy, found the way the wall tones find walls, or when the enemy is more than
  `limits.field.sightZoneHeight` (300 by default) above or below you, on another floor. Its new default sound is the
  pulse, a soft tone that swells in and out; hum, a smooth, steady chord 6 dB louder, joins thump, swell and sizzle as
  choices in `field.sightZoneSound`. #693 [NEEDS VERIFICATION by ear]
- **Quest people are named, testing.** With `field.peopleNames` on, people the game places through its quest table
  are called by the name the screen shows instead of "Person", as follower-table people already are. #687
  [NEEDS VERIFICATION by ear]
- **The guidance beacon finds the fort's stairs.** In chapter 1's fields the beacon's route crosses between floors only where the map has stairs or a ramp, so at the Northern Border Fort it leads from the lower yard up the stairs to the objective instead of saying "no path found", and a door is reached from the side you can walk to. In the chapter's biggest field the route comes in a fraction of a second, where it could take several. #652 [NEEDS VERIFICATION by ear]
- **Battle action lines play the hit sound again.** With `battleActionLines` on, each line with damage plays the ally or enemy hit
  sound just before it's said, placed left to right by who was hit: one per target, 0.15 seconds apart, at most three
  (the first, middle and last). In sound set 3 with `sampledSounds` on, it's the recorded hit. #636
  [NEEDS VERIFICATION by ear]
- **The Followers list names every row.** After the list scrolls past its first page, each row says its own follower,
  archetype and rank, not another row's, also when the game fetches the whole list again on the scroll.
  #199 [NEEDS VERIFICATION by ear]
- **Mastery notices name the member more often.** After a battle in which a member masters an archetype, "name's
  mastery has resulted in continued growth!" and "name's Max HP increased!" now say that member's name even when the
  rank-up wasn't said. #107 [NEEDS VERIFICATION by ear]

### Removed

- **The `battleHitSlotSounds` setting (testing) is gone.** A sound of its own for each enemy slot was declined on
  2026-12-03; grouped action lines say which enemy took a hit instead. An old settings file that still has the key is
  read as before, the key ignored. #855
- **Field "Hit" is no longer said.** A field enemy losing HP says nothing, since the game already plays a sound for it,
  which also ends the false "Hit" during scripted scenes and the doubled "Hit, Hit" before "Ambushed". "Defeated" and
  "Chain hit, defeated" stay; a chain hit that leaves HP is not said either. #696 #1154 #1449

## 0.0.1-unstable.7 - 2026-12-03

### Added

- **Speech policy, testing.** With `speech.policy` on, your own moves and keys cut what is being said, while notices,
  callouts, help lines, the target line and battle events wait their turn and are dropped after 5 seconds of waiting;
  an enemy noticing you or an ambush cuts anything but dialogue, and a line said again within 2 seconds is said once,
  except keys and dialogue (#1326). Covers the first set of lines; the rest follow. [NEEDS VERIFICATION by ear]
- **Opened chests as objects (testing).** With `openedChests` on, a chest you have already opened is said as "Object"
  under Examine instead of "Chest, in reach", and the sonar still sounds it so you don't walk into it (#1306).
  [NEEDS VERIFICATION by ear]
- **People in the reach callout, testing.** With `field.peopleReach` on, a person you come up to is said like a door
  or chest: "Testa, in reach", or "Person, in reach" without a name; someone walking along with you isn't (#1168).
  `[NEEDS VERIFICATION by ear]`
- **Party levels.** With the testing setting Party levels on, each member on the camp Party screen says their level
  after their name (#1101).
- **Battle results say the EXP gained (testing).** With `battleRewardExp` on, the money line as the results close
  starts with the EXP and archetype EXP the battle gave, in words a screen reader says clearly: "Gained 1067
  experience, 467 archetype experience, 444 money, …" (#1092).
- **Battle results said while the results screen is up (testing).** With `battleResultsScreen` on, the rewards line
  comes from the screen's own numbers as it opens, not after it closes; the old line stays the fallback (#1092).
- **Graphics settings say their values.** Graphics Quality, Rendering Scale and Anti-Aliasing now say their setting,
  such as Custom, 100% or SMAA (#1087). Ambient Occlusion and Texture Quality say theirs with the testing setting on.
- **Things to check as examine points (testing).** With `checkPrompts` on, something the game stores as a person but
  prompts you to check, such as a shop's igniter, is said as "Something to examine" under Examine in the nearby list,
  not as a person (#949). [NEEDS VERIFICATION by ear]
- **Examine points (testing).** With `examinePoints` on, the places the game lets you examine, such as a shop window,
  a flower bed or the Luxurious Inn you can't enter, are listed under Examine in the nearby list by the game's name for
  them, even where nothing else stands (#949). [NEEDS VERIFICATION by ear]
- **Equipment gear names and stats.** With `equipmentMenu` on, the list of gear to swap in says each row's item, not
  only its position, and the details key on a slot or a list row says the item's stats (ATK and HIT, or DEF and EVA)
  before its description (#923, #932). [NEEDS VERIFICATION by ear]
- **A sound for each enemy, testing.** With `speech.battleHitSlotSounds` on and hits saying only their number, an
  enemy's hit plays its own sound in the centre: one quick note for the first enemy, two for the second, up to six,
  each a little higher (#855). `[NEEDS VERIFICATION by ear]`
- **The cutscene "Skip?" question works in Release, and from Escape.** With `speech.skipSceneQuestion` on, the
  question is said when Start or Escape opens the skip menu, no longer only in development builds (#809).
  `[NEEDS VERIFICATION by ear]`
- **Field Result box and "Battle!", testing.** With `fieldResult` on, defeating a field enemy says what it gave:
  "Result: 47 experience, 23 archetype experience, 63 money and 92 MAG". With `battleBegins` on, a battle that starts
  without an ambush, as after a field strike, says "Battle!" (#696). `[NEEDS VERIFICATION by ear]`
- **Enemy sight zones (testing).** With `field.sightZones` on, a soft sizzle from a field enemy's side when you come
  near the edge of what it can see before it has noticed you, louder the nearer you are, so you can sneak up behind it
  for the first strike or keep clear. It stops once the enemy notices you (#693). [NEEDS VERIFICATION by ear]
- **Names for things to examine (testing).** With `examineNames` on, a thing the nearby list says as something to
  examine takes the name the game gives the examine point beside it, such as "Shop Igniter" or "Unidentified Corpse"
  (#687). Names in the names table still come first. [NEEDS VERIFICATION by ear]
- **Names for people and doors (testing).** With `peopleNames` on, a person in the nearby list is called by the name
  the game gives them rather than "Person"; with `doorNames` on, a door is "Door to" the place the game says it leads
  (#687). Someone or a door the game gives no name keeps the plain word, and the names table still comes first.
  [NEEDS VERIFICATION by ear]
- **New archetypes are said (testing).** With `newArchetype` on, a member awakening to or learning an archetype says
  "New archetype for Strohl: Warrior". Development builds only until heard in a session (#625) [NEEDS VERIFICATION by
  ear].
- **Battle's Analyse screen speaks (testing).** With `battleAnalyse` on, Analyse says the enemy's name, its level, HP
  and the affinities you have found (with `battleAffinities` on), its skills as you move, the new enemy when you
  switch, and on the details key the skill's description and the enemy's spoils. The enemy's
  race isn't read yet (#255) [NEEDS VERIFICATION by ear].
- **Status page, testing.** With `speech.statusPage` on, Y on the camp Party list says "Status", the member's name,
  level, HP, MP and St, Ma, En, Ag and Lk, and LB and RB say the same for each member you switch to (#218, #156).
  [NEEDS VERIFICATION by ear]
- **Equipment says which gear is equipped.** With `equipmentMenu` on, the list of gear for a slot says "equipped" on
  the item the character is wearing, which the screen marks with an E (#217). [NEEDS VERIFICATION by ear]
- **Shop item descriptions, testing.** In the shop's Buy and Sell lists, the details key (F, or R3 on the pad) reads the
  focused row's description. Off by default; turn on `shopDescriptions` (#197).
- **Shop prices and quantities, testing.** Each Buy and Sell row says its price and how many you own, and the quantity
  step says the count and the total as you change it (development builds only until heard). After a purchase or sale
  it says the total and the money left. Off by default; turn on `shopValues` (#197).
- **Calendar month, testing.** The Calendar says the month it shows when it opens ("Calendar, month 6, …") and when
  the month changes. Off by default; turn on `calendarMonth` (#193).
- **Strike in reach (testing).** With `field.strikeReach` on, a short bright cue from the enemy's side when a field
  enemy comes within reach of your strike in front of you, so attacking then lands the first strike (#186).
- **Battle spoils and level-ups, testing.** With `battleResultsScreen` on, the results line ends with the items the
  screen shows, such as "Spoils: Healing Herb, 2 Copper Ore". With `battleLevelUps` on, each member who leveled up is
  said after a won battle: "Strohl leveled up, 11 to 12" (#166). `[NEEDS VERIFICATION by ear]`
- **Battle skill Weak tag, testing.** The battle skill list says "Weak" after a skill whose element is a weakness you
  have found on the enemy you are targeting, such as "Agi, 4 MP, Weak, 2 of 6" (any weakness with `battleAffinitiesFoundOnly` off). Turn it on with `battleSkillWeak` in
  the settings file's `speech` object (#165). `[NEEDS VERIFICATION by ear]`
- **Battle says a new condition (testing).** With `battleConditions` on, a hit that gives an enemy or party member a
  new condition says it by the game's own name, "Second enemy, Poison"; one the game has no name for is said by
  number, "Enemy, new condition 3" (#164) [NEEDS VERIFICATION by ear].
- **Item menu counts, testing.** The Item screen's list says how many of each item you hold after its name, such as
  "Healing Herb, 3, 2 of 12". Off by default; turn on `itemMenuCounts` (#158). `[NEEDS VERIFICATION by ear]`
- **Status page stats with equipment, EXP and conditions, testing.** With `speech.statusPage` on, the Status page's St
  to Lk now include what equipment adds, as the page shows them, followed by the character's EXP and any conditions
  (#156). ATK, DEF and EXP to the next level aren't said yet. [NEEDS VERIFICATION by ear]
- **Item names in lines, testing.** A line that names an item ("I handed the flask of Parchwater to Edeni.") says the
  item instead of "item". Off by default; turn on `moreTermNames` (#83).

### Changed

- **On by default after the by-ear check.** People in the reach callout, door names, names for things to examine, the
  Field Result box, "Battle!", the battle target cursor, item menu counts, Skill menu Synthesis needs and the status
  page are now on by default; they are no longer testing.
- **Button names follow your bindings.** Tutorial text that shows a button icon now says the button you have bound to
  that action, so Lock On moved to RB says RB (#1229). If the bindings can't be read, or several actions that share the
  icon were moved to different buttons, it says the default button.
- **A field chain kill says "Chain hit, defeated".** It was "Chain defeated", which sounded cut off (#1154).
- **The default wall noise is about 2 dB louder.** The noise hum was a little quiet even at the top wall volume.
  The pad and tones keep their level (#1085).
- **Menu prompts removed.** The testing setting `speech.menuPrompts` is gone: menu screens no longer say "Which item?",
  "Change whose gear?", "Whose skill?" or "Who shall join you in battle?" when they open (#907). A leftover value in
  your settings file is ignored.
- **A stunned enemy's skipped turn is said short.** In place of "Bow Scourge Malmorta cannot move due to Stun!" the
  battle banner says "Second enemy is stunned", by the enemy's place, or "Enemy stunned" when its place isn't known
  (#772). `[NEEDS VERIFICATION by ear]`
- **Smoother enemy sight-zone sounds (testing).** `field.sightZoneSound` picks what the sight-zone warning plays: swell
  (the default: a breathy rush over a soft D major chord, rising and falling every 2 s), pulse (a soft tone that swells
  in and out), thump (a muted heartbeat-like double thump) or sizzle (the first sound). All play at the same level, and
  the warning now starts about 1000 units outside an enemy's sight, up from 500 (#693). `[NEEDS VERIFICATION by ear]`
- **Shop, four fixes (testing, `shopValues`).** The details key on a Buy or Sell row now says a weapon's or armour's stats
  ("Attack 299, Accuracy 99.") before the description; the Buy/Cancel and Sell/Cancel box keeps its row names when you
  move or come back from the quantity step; the quantity box says its starting count and total when it opens; and a
  quantity line is said only when the count or the price changes (#197).
- **More buttons said by name.** Game text that shows a button icon now says RB for the local map and Y for Gallica's
  help, and the battle command wheel's controller line says Item on Menu and Pass on RB (#109, #1094). These are the
  default bindings; a remapped pad still hears them.

### Fixed

- **Weak tag and affinities with the Analyse-all ability.** Once the follower ability that unlocks Analyse data for
  all enemies is yours, the battle skill list's "Weak" and the enemy affinity lines count every affinity of an enemy it
  covers as found, as the screen does, not only those hit in battle (#1409). `[NEEDS VERIFICATION by ear]`
- **Lines said together are all heard on the Windows voice.** With the OneCore voice (no screen reader running), a
  burst of lines, such as the battle results and each rank-up, or a list row and its description, played only its last
  line; now each is said in turn (#1327). `[NEEDS VERIFICATION by ear]`
- **Both lines of a corner exchange are said.** Two different scripted lines opened a millisecond apart are an
  exchange and both are said; the same line twice, or a scripted line and a party bark for one event, say the first
  only (#1325, #926). `[NEEDS VERIFICATION by ear]`
- **Voiced party lines in the field's corner no longer talk over the voice.** Lines such as "We've been spotted!"
  follow the Voiced lines setting; with `auto` and English voice they aren't read (#1245). `[NEEDS VERIFICATION by ear]`
- **Battle results no longer say wrong EXP, money and MAG (testing).** The line after "Victory" summed the enemy
  tables, which isn't what the game awards; money and MAG are now said once, from the purse, as the results close
  (#1092).
- **Return to Title from the System menu asks its question.** The yes/no dialog now says the Return to Title
  question before Yes and No, as the quick menu's already did (#1089). `[NEEDS VERIFICATION by ear]`
- **"Enemy noticed you" covers more chases (testing).** With `field.enemyAwareness` on, the cue now also plays when an
  enemy goes straight into an attack without the game's discovery step, and the enemy-sight-zone warning goes quiet then
  too (#649). `[NEEDS VERIFICATION by ear]`
- **Analyse and the enemy lines say the affinities the game shows (testing).** Found affinities now come from the
  game's own record, so ones found in earlier battles or sessions are said too, not only those this session saw
  (#255) [NEEDS VERIFICATION by ear].
- **Mastery lines name the member.** After a member masters an archetype, "name's mastery has resulted in continued
  growth!" now says that member, the main character speaks under the name you typed rather than "Protagonist", and
  "Max HP increased by value!" leaves out the amount it can't read yet (#108). `[NEEDS VERIFICATION by ear]`
- **Shop icons and mastery notices are quieter.** A shop icon says nothing instead of "shop" before a facility's name,
  and the mastery notice no longer starts with the main character's name as a speaker (#108).
  `[NEEDS VERIFICATION by ear]`

## 0.0.1-unstable.6 - 2026-11-30

### Added

- **Change keys in F2** (testing, off by default): under Controls and keys, a row for each mod key says where it
  works; `Enter` or `A`, then the new key, changes it, and a key another action uses in the same place asks to swap
  them. `Delete` or `X` puts a key back, and "Reset all keys" puts them all back. Settings files now take any key,
  such as `"Space"`, `"Numpad3"` or a Windows code like `"0xBA"` (#1166).
- **First-time tips are said once.** The menus' keys, behind the testing setting `menuKeysOnOpen`, now say on the
  first opening only, not every one. The mod remembers which tips it has said in `tipsHeard` in the settings file, and
  the settings menu's "Replay tips" row makes them say again (#1109). With an NVDA that reports speaking (its `NvdaController3`
  interface), ZoomText or the Windows voices, a tip is remembered only once spoken in full, so one cut off
  by the next line is said again next time; with JAWS or an older NVDA it is remembered when queued. `[NEEDS VERIFICATION by ear]`
- **Name entry: A as Enter, testing.** Behind `nameEntryPadEnter`, pressing A on the pad on the name entry screen also
  presses Enter once, so a name can be finished with only a controller (#1106, ADR 0028). `[NEEDS VERIFICATION by ear]`
- **Settings values on focus, testing.** With `settingsValues` on, most System settings rows, the Sound volumes and
  Graphics' brightness say their current value as the cursor reaches them, before any change, with on/off rows saying
  On or Off (#1087) [NEEDS VERIFICATION by ear].
- **Layered sonar sounds.** Sound set 3 (`soundSet` 3) plays the sonar in three layers an octave apart: a
  long low tone for exits, a swelling bell hum for objects and two mallet notes for people. Exits now sound every
  second loop (`sonarExitEvery`), and `sonarPitch` moves every sonar sound up or down by up to 6 semitones for when it
  clashes with the music (#1085). [NEEDS VERIFICATION by ear]
- **Controller buttons stop ongoing speech.** Pressing a controller button stops whatever announcement is being read
  before what that button opens is spoken, excluding triggers (`LT` and `RT`) and held chord buttons (`LB` and `RB`).
  Heard in the game on 2026-11-29; the setting `padSpeechStop` is now on by default (#1036).
- **Near-field pan glide, sharper centre pan and head-shadow far ear** (testing: `field.nearFieldPan`,
  `field.sharpCentrePan`, `field.headShadow`): close things glide smoothly across stereo as you walk past, straight
  ahead aligns more sharply, and the far ear stays quieter, slightly delayed and low-passed instead of silent (#1035)
  [NEEDS VERIFICATION by ear].
- **Tutorials say what the mod says there.** Behind the testing setting `tutorialGuidance` (off by default), the last
  page of some chapter 1 tutorial pop-ups ends with "From the mod:" and what the mod says on that screen or system.
  The game turns a pop-up's pages where the mod can't hook, so these follow the last page instead of being pages of
  their own (#1030). `[NEEDS VERIFICATION by ear]`
- **Menus say the mod's keys as they open.** Behind the testing setting `menuKeysOnOpen` (off by default), opening the
  menus says the mod's keys that work in menus, with your bindings, after the first screen's line (#1029).
  `[NEEDS VERIFICATION by ear]`
- **Map cursor options** (testing, each its own setting, off by default): north up, so the arrows move it north, west,
  south and east whatever the camera does; hear the sonar and wall tones from the cursor; walls stop it, saying Wall;
  and `H` while it is out walks you to it with auto-walk (#1028).
- **Battle move names, testing.** Behind `battleMoveNames`, the skill a battle's move banner shows is said by name as
  it is used, before its hits, an enemy's or the party's own (#954). `[NEEDS VERIFICATION by ear]`
- **The L3 hold time in battle is a setting.** `limits.battle.statusHold` sets how long `L3` is held before it says
  the party's status instead of reaching the game; 300 milliseconds by default (#941).
- **Battle item counts, testing.** The battle item list says how many of each item you hold after its name, such as
  "Robust Remedy, 11, 1 of 14". Turn it on with `battleItemCounts` in the settings file's `speech` object (#937).
  `[NEEDS VERIFICATION by ear]`
- **Archetype Tree details:** on the tree, the details key (F, or R3 on the pad) says whether the focused archetype is
  studied, or the game's requirement line and the archetypes it needs (#933). [NEEDS VERIFICATION by ear]
- **The nearby list's range is a setting.** `field.nearbyRadius` in `limits` sets how many steps the nearby list
  looks, 5 to 60, 30 by default as before, and shows in the settings menu (#931). `[NEEDS VERIFICATION by ear]`
- **Blocked bump sound** (`field.blockedBump`): a low thud when a move key or the left stick is held in free
  roam for 0.4 seconds with no movement, repeating at most once a second (#929).
- **Continuous field sonar and A/B sound sets** (testing: `field.sonar`, `field.soundFiles`): steady stereo voices for
  up to the 3 nearest people, objects and exits (at most 2 of a kind) with voice-like murmur, shimmer and draft
  timbres, warm wall pads, distance and height shaping, `always` / `held` / `off` modes (`field.sonarMode`), A/B sound
  sets (`field.soundSet`) and `F5` reload (#928) [NEEDS VERIFICATION by ear].
- **The game can go quieter while the mod's settings menu is open.** Its volume in Windows' per-app mixer drops to about
  a third and comes back on close; if the game ends while it's lowered, the next start puts it back. Being tested
  behind `settingsMenuQuietGame` (#927). `[NEEDS VERIFICATION by ear]`
- **Equipment item names:** while testing, a slot's item list says each item's name before its position, from the
  names the game fetches for the rows on view (#923). [NEEDS VERIFICATION by ear]
- **Narration and day count.** With the new `narration` setting (testing, off by default), the day count ("1 day
  remains") and the arrival narration are said, with no speaker and after the line being said, not over it. #908
  [NEEDS VERIFICATION by ear]
- **Menu help lines and descriptions, while tested (off by default)**: the Item and Equipment screens say their prompt
  when they open; F, or R3 on the pad, reads the quick menu row's help line, an item's or worn gear's description, and a
  Settings row's help line, all from text the game already fetched; the quick menu can say its help after each row
  (#907, #560). `[NEEDS VERIFICATION by ear]`
- **A sound library in the settings menu plays each mod cue with its name.** Behind the testing setting
  `soundLibrary`, a Sound library section in the F2 settings menu lists every mod sound cue and plays it on focus or
  Enter/A with its spoken name and meaning (#906, #651). `[NEEDS VERIFICATION by ear]`
- **Landmarks, testing.** Behind `landmarks`, the four nearest named exits on the map, however far, each give a quiet
  chime in turn every few seconds, so you can tell which way they are (#905). `[NEEDS VERIFICATION by ear]`
- **Front and back, and height, in the navigation sounds (testing).** The sonar, wall tones and route pings are
  brighter, reaching up to about 12 kHz, each family in its own colour. `field.behindMuffle` makes those sounds and the
  guidance beep duller and a little quieter when they come from behind; `field.turnPings` plays the sonar's last ping
  and a recent route ping again when you turn the camera; `field.heightPan` moves a sound nearer the centre the farther
  above or below you it is. The angles are `field.behindMuffleDegrees` and `field.turnPingDegrees` in `limits`
  (#903, #839, #650). `[NEEDS VERIFICATION by ear]`
- **Movie subtitles.** With the new `movieSubtitles` setting (testing, off by default), the subtitles of animated
  cutscenes, such as the opening movie, are said in order, with no speaker and after the line being said, not over
  it. #888 [NEEDS VERIFICATION by ear]
- **Dialogue keys: stop, who, line.** Behind the testing setting `dialogueKeys`, in dialogue `P` stops the speech, `O`
  says who is speaking and `U` says the line on screen, even with the reader off (#879). `[NEEDS VERIFICATION by ear]`
- **A map cursor with bookmarks, testing.** Behind `mapCursor`, hold `V` and use the arrow keys, or hold `LB` and push
  the right stick, to move a cursor over the map 5 steps at a time; it says what is there, open floor or wall, and how
  far and which way it is from you, and goes back to you when you let go. While it is out, `B` (`LB` with `R3`)
  bookmarks the spot for this map, `K` and `J` jump to this map's bookmarks, and `G` guides you there with the beep.
  Bookmarks are kept in `map-bookmarks.json` beside the settings file (#877). `[NEEDS VERIFICATION by ear]`
- **A short spoken setup on the first launch.** Behind the testing setting `firstLaunchSetup` (off by default), after
  the welcome the mod says its speech works, asks for full or brief speech (positions on or off) with `Enter` or `A`
  and `Escape` or `B`, saves it, and says where the mod's settings and key help are. The settings menu's Setup section
  runs it again, and is the only way in when the setting is turned on after the first launch (#876).
  `[NEEDS VERIFICATION by ear]`
- **The last session's log is kept.** Starting the game keeps the previous `report-log.txt` as
  `report-log.previous.txt`, so a bug you report after restarting is still in the log (#872).
- **A help key, testing.** `F1`, or `LT` and `RT` held then `Y`, says the mod's keys that work where you are, in
  dialogue, a menu, the field, a battle or the settings menu, with their current bindings. Turn it on with `keyHelp`
  in the settings file's `speech` object (#868). `[NEEDS VERIFICATION by ear]`
- **Battle item tabs, testing.** The battle item list says its tab's name when it opens and when `LB` or `RB`
  switches tabs. Turn it on with `battleItemTabs` in the settings file's `speech` object (#851).
  `[NEEDS VERIFICATION by ear]`
- **Navigation sound files (testing):** with `field.soundFiles` on, the sonar, wall tones and route pings play the
  mod's own sound files from `data/sounds`, which now ship with the mod, instead of plain tones; a missing or damaged
  file plays its tone (#841). [NEEDS VERIFICATION by ear]
- **Route pings.** Each step in the nearby list plays a ping from the place's direction: two high notes when the way is
  straight, two rising notes from the next corner when it bends, one low note when there is no path (#831). Testing:
  `routePings`. `[NEEDS VERIFICATION by ear]`
- **Wall tones.** A low steady tone for each wall near you, ahead, behind, left and right of the screen, louder as the
  wall nears; silent, and said once, on maps with no walking map. The sonar waits while the guidance beep guides or a
  route ping sounds, and the wall tones play softer then (#830). Testing: `wallTones`. `[NEEDS VERIFICATION by ear]`
- **Camera tilt warning.** The field says "Camera looking down" or "Camera looking up" when the camera tilts past a
  limit you can set, "Camera level" when it comes back, and "where am I" ends with the camera's tilt (#828). Testing:
  `cameraTilt`. `[NEEDS VERIFICATION by ear]`
- **Field sonar.** The field plays a short tone for the people, objects and exits nearby, a pitch for each kind, from
  the side it is on screen and louder when nearer: one at a time, cycling through what's nearby, nearest first. Set
  `field.sonarPings` in the settings file's `limits` to hear the nearest few in a row instead (#827). Testing: `sonar`.
  `[NEEDS VERIFICATION by ear]`
- **Clearer bug reports.** `report-log.txt` now starts with one line per part of the mod (speech, settings, sounds,
  updates, hooks and the game tables it reads) saying how it started and how long the slow steps took, names each
  value the mod can't map yet once, and replaces the names you typed for your characters with `<name>`, as it already
  did your user name. A new page explains how to find Windows' own crash details for the game without admin rights:
  [Find crash details](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/find-crash-details.md)
  (#824).
- **The Tutorials list says each tutorial's title.** System > Tutorials says each row's title and place ("Walking
  About, 3 of 23"), and a tutorial pop-up's last page ends with the key that says the mod's keys for where you are
  (#806). Still being tested: the `tutorialList` and `tutorialKeyHint` settings are off for now.
  `[NEEDS VERIFICATION by ear]`
- **Save slots say their date and playtime.** Behind the testing setting `saveSlotDetails`, each save and load slot
  says its in-game date and playtime, read from its save file without changing it, and the details key (R3, or F)
  adds the weekday and time of day. The place and level aren't read yet (#773, #934). `[NEEDS VERIFICATION by ear]`
- **Stunned field enemies are said.** When an enemy near you in the field is stunned, the mod says "Enemy stunned"
  once, so you know it can be struck into a battle with the advantage. Testing, off by default:
  `field.stunCallouts` (#772). `[NEEDS VERIFICATION by ear]`
- **Battle's Order menu is read.** The menu LB opens in a battle says Party, Tactics or Escape and its position as you
  move, and its Tactics submenu says each tactic's name (#771). Testing: `battleOrderMenu`.
  `[NEEDS VERIFICATION by ear]`
- **Enemy HP keys in battle, for testing.** With the `battleEnemyKeys` setting on, `K` and `J` step to the next or
  previous enemy hit and say its HP, such as "Second enemy, 50 of 300", and `L` says every enemy's in one line. With
  `battleEnemyPad` on, `LB` held with D-pad `Down`, `Up` or `Left` does the same. `F` and the right stick press stay
  with the game in battle (#767). `[NEEDS VERIFICATION by ear]`
- **Duplicate key or pad-chord bindings are caught.** When two actions in the same place are bound to the same key or
  button chord in `settings.json`, at launch or on reload, the mod speaks and logs the clash once, keeps the first
  action bound, and leaves the later one unbound until fixed (#755).
- **A spoken settings menu, testing.** `F2`, or `LT` and `RT` held then `View`, opens the mod's own settings on any
  screen: each setting says its name and value, `Left` and `Right` change it and save it to `settings.json` at once,
  and `F` or `R3` says what it does. The game gets no input while it is open. Turn it on with `settingsMenu` in the
  settings file's `speech` object (#754). `[NEEDS VERIFICATION by ear]`
- **The System menu and the shop are named.** The in-game System menu says each row (Load, Save, Tutorial, Story, Config,
  Return to Title) and the shop's top menu says Buy, Sell, Appraise or Listen. Buy and Sell rows say their item's
  name where it is known (not weapons or armour yet); prices and counts are not read. Opening a quest no longer says
  "1 of 9" (#733, #736, #197, #194). `[NEEDS VERIFICATION by ear]`
- **Dialogue choices say how many options, not all of them.** When a choice opens, the mod says "Choice, 3 options"
  and then the focused option, instead of reading every option at once. Move the cursor to hear the others (#730).
- **Field sounds wait while the game takes over.** The guiding beep and "in reach" call-outs go quiet when a menu,
  dialogue or cutscene starts, and the beep picks up again toward the same thing when you can walk again, unless you
  are on another map by then (#702). The beep waits a second after you can walk again, so a pause between the lines of
  a scene doesn't bring it back (#709). Whether a scripted walk quiets them too isn't known yet.
- **Scan by direction:** hold RB and push the right stick to hear the nearest thing that way, such as "Left: Chest,
  3 steps left"; the camera stays still. On the keyboard, U says the nearest thing ahead, left, right and behind.
  Still being tested, so it's off unless you turn on `field.stickScan`
  ([#701](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/701)). [NEEDS VERIFICATION by ear]
- **Compass directions:** the nearby list can say compass points, such as "north-east", that stay the same however
  the camera turns. North is the top of the game's map. Still being tested, so it's off unless you turn on
  `field.compass` ([#700](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/700)). [NEEDS VERIFICATION by ear]
- **Battle enemy looks, testing.** Behind `battleEnemyLooks`, `I` in a battle says what the enemy the enemy keys are
  on looks like, from descriptions written for the mod and keyed by the enemy's name, or by its enemy id for a variant
  that looks different; none are written yet, so it says the name and "no description yet" (#699).
  `[NEEDS VERIFICATION by ear]`
- **Nearby categories, and names for things that aren't people.** In the field, `]` and `[` move the nearby list
  between Everything, People, Doors and exits, Chests and items, Enemies and Examine; `N`, the steps and `G` keep to
  the category (#697). Contributors can name a thing on a map, such as a display case that talks, so the list says
  its name and kind instead of "Person" (#687). `[NEEDS VERIFICATION by ear]`
- **Field strikes are said.** Behind the testing setting `fieldStrikes`, a strike that takes HP from a field enemy says
  "Hit", and one that takes the last says "Defeated" (#696). `[NEEDS VERIFICATION by ear]`
- **Battle banners are read.** The short banner during a turn, such as a boss powering up, "Attack rose!", "Not
  enough MP!" or "Gained one Turn Icon!", is read once, after the hits. A name in it isn't read yet. The setting
  `speech.battleBanners` turns it off (#692, #661). `[NEEDS VERIFICATION by ear]`
- **The game's message log says where you are.** Behind the testing setting `messageLog`, opening the message log
  says its name and the focused line's position, and each move the new position; the lines' words are still to come
  (#685). `[NEEDS VERIFICATION by ear]`
- **Closing a conversation stops its line.** When you close the dialogue window before a line has finished, the line
  stops, as a screen reader stops when you move away. What the next screen says still plays (#676).
- **The installer says where the mod is.** At the end of an install it says the mod's folder, naming your own folders
  ("your AppData folder, Local, Programs, Reloaded-II, ...") instead of reading out the path, and that `uninstall.cmd`
  in that folder removes the mod (#675). `[NEEDS VERIFICATION by ear]`
- **The install check says the mod's version.** `check-install.ps1`, which the installer also runs at the end, now says
  "The mod is version ..." for the copy in Reloaded-II's mods folder, so you can hear which one you have (#674).
  `[NEEDS VERIFICATION by ear]`
- **The installer asks how much of the screen you can see.** None keeps every part of the mod on. Some keeps menus,
  dialogue and battle on, without the automatic call-outs in the field, the corner advice or the guidance beep. Most
  says only what is hard to read, such as tutorials, battle numbers and affinities, with the mod's sounds off. Any
  setting can still be changed afterwards, and an install over an earlier one keeps your settings unless you choose to replace them (#663).
  `[NEEDS VERIFICATION by ear]`
- **The load message can be turned off.** `speech.loadMessage` set to `false` leaves out "Metaphor accessibility
  loaded" as the game starts. A line saying the mod is off, or that part of it couldn't start, is always said.
  ([#661](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/661))
- **The current mission.** When the main mission changes, the mod says `Mission:`, its title and its current
  objective, once you're back in the field, and `L` says it after the place name. After a save load, `L` names the
  area as well as the region, such as "Principality of Oceana, Forsaken Tower" (#658, #742, #743).
- **Guide me to the objective.** Behind the testing setting `objectiveGuidance`, `O` starts the guidance beep toward
  the current objective's marker on the map, placed from the game's own minimap data, or a hand-written waypoint; on a
  map the game gives no minimap it says "Objective guidance isn't ready for this area" (#652).
  `[NEEDS VERIFICATION by ear]`
- **Nearby height:** the nearby list can say "above" or "below" for a thing on another level, such as up a flight of
  stairs. Still being tested, so it's off unless you turn on `field.nearbyHeight`
  ([#650](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/650)). [NEEDS VERIFICATION by ear]
- **Enemy awareness sounds (testing):** with `field.enemyAwareness` on, a sharp sound from the enemy's side and
  "Enemy noticed you" when a field enemy notices you, and a falling sound when it gives up (#649). Which enemy states
  mean this is still a guess. [NEEDS VERIFICATION by ear]
- **Doors and chests in reach.** Walking up to a door or chest says "Door, in reach" on its own, once, where the
  game's action prompt would show; it's said again after you move away or turn and come back (#644).
  `[NEEDS VERIFICATION by ear]`
- **Sound cues can overlap and come from the left or right.** Two cues at once both play, and the mod can now hold a
  steady tone that moves and changes pitch, ready for guidance and wall sounds (#637). `[NEEDS VERIFICATION by ear]`
- **A status key.** In a battle, H, or L3 on the pad, pressed on its own, says each party member's HP, then the
  enemies' (#631). Outside a battle both keys reach the game as before, so L3 still recentres the world map.
  `[NEEDS VERIFICATION by ear]`
- **Ambushed battles are named (testing).** A battle the enemy starts by striking first says "Ambushed"
  (`speech.battleStart`, off until heard). The player's own advantage isn't told apart yet (#626).
  `[NEEDS VERIFICATION by ear]`
- **The level-up point screen, testing.** It says its heading and each stat's name, and `F` or `R3` reads the stat's
  description. Turn it on with `levelUpPoints` in the settings file's `speech` object (#624).
  `[NEEDS VERIFICATION by ear]`
- **The game-over screen is read.** Its voiced line is spoken, then "Fantasy is Dead. Press A to continue." once the
  voice ends; if you last used the keyboard it says "Press Space to continue" (#623). `[NEEDS VERIFICATION by ear]`
- **"Save complete" is read.** The small pop-up after saving is spoken (#622). `[NEEDS VERIFICATION by ear]`
- **A welcome on first launch.** The first time the game starts with the mod, the title screen says which version is
  running and that `N`, `L` and `G` are the field keys, once (#617). `[NEEDS VERIFICATION by ear]`
- **The mod is in Installed apps.** The install adds it to Installed apps in Windows Settings, for your user only and
  without admin rights; Uninstall there runs the mod's own uninstall, which also removes the entry (#614).
  `[NEEDS VERIFICATION by ear]`
- **An installer exe beside the zip.** Each release also carries one file, `metaphor-accessibility-VERSION-installer.exe`:
  open it and it says a welcome line, checks the files it carries ("Download checked"), and runs the same spoken
  installer as the zip, in its window. A damaged download says "This download is damaged" and installs nothing. It is
  not signed yet, so Windows warns before it runs (#608). `[NEEDS VERIFICATION by ear]`
- **Yes and No buttons.** The installer asks each question in a small window with Yes and No buttons, which your
  screen reader reads, instead of asking you to type an answer. Where it can't find the game, you choose
  `METAPHOR.exe` in Windows' Open window (#607). `[NEEDS VERIFICATION by ear]`
- **One file to open after extracting.** The zip's top level holds `Install Metaphor accessibility.cmd` beside the
  mod's folder: extract the zip and press Enter on it, with no search through the mod's files (#604).
  `[NEEDS VERIFICATION by ear]`
- **A mark key for reports.** Press `F8` when something goes wrong: two short clicks, and a numbered marker with the
  time goes into `report-log.txt`. The log also lists each screen and menu move the mod said nothing for. Nothing is
  sent anywhere. The Alpha feedback form asks when you pressed it (#597). `[NEEDS VERIFICATION by ear]`
- **Key Configuration bindings, testing.** Behind `keyConfigBindings`, the game's Key Configuration page says each
  action with its key or mouse button and its place, the device tab's name when you switch, the "press a key" prompt
  when you rebind, and only the new key once it is set (#589, #564). Controller bindings aren't named yet.
  `[NEEDS VERIFICATION by ear]`
- **Corner advice (testing).** `field.cornerAdvice` says the advice Gallica and the party give in the top-left corner
  as you roam, with the speaker's name, after the line before it (#587). `[NEEDS VERIFICATION by ear]`
- **Hear the name typed so far.** Behind the testing setting `nameReadBack`, R3 on the name entry screen reads back the
  name typed so far (#585). `[NEEDS VERIFICATION by ear]`
- **Update notice.** Once per game start the mod asks GitHub for its newest release, and the title screen says "A
  newer version of the mod is available:" and the version when there is one. It sends nothing about you;
  `"checkForUpdates": false` in `settings.json` turns it off. See
  [Turn off the update check](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/how-to/turn-off-the-update-check.md) (#576). `[NEEDS VERIFICATION by ear]`
- **Brightness question, testing.** With `speech.brightnessQuestion` on, B on the Screen Brightness setting says the
  dialog's question, "Confirm brightness?", before Yes and No (#562). `[NEEDS VERIFICATION by ear]`
- **Autosave notice (testing).** `speech.autosaveNotice` says "Autosaving" when the game autosaves in the field,
  after the dialogue or line before it (#543). `[NEEDS VERIFICATION by ear]`
- **Battle confirm prompts:** Retry says its question, then Yes or No; the other confirm prompt says "Confirm" then Yes or No
  (#262, #257). Testing setting `battleConfirms`. [NEEDS VERIFICATION by ear]
- **Battle skill costs and Synthesis list, testing.** Behind `battleSkillCosts`, the battle skill list says each
  skill's HP or MP cost after its name, such as "4 MP". Behind `battleSynthesis`, the Synthesis list says each
  Synthesis by name, with its turn icons and cost when both settings are on (#692, #260). `[NEEDS VERIFICATION by ear]`
- **Battle formation, testing.** Behind `battleFormation`, a battle says "row changed" with the member when a party
  member moves between the front and back row (#259). `[NEEDS VERIFICATION by ear]`
- **Battle party screen, testing.** Behind `battlePartyScreen`, the battle Order menu's Party screen says each
  member's name, HP and MP (#258). `[NEEDS VERIFICATION by ear]`
- **Knock-outs are said.** The hit that takes a party member to 0 HP adds "knocked out" ("Strohl 40, knocked out"), one
  that defeats an enemy adds "defeated", and a heal from 0 HP adds "revived" (#254). `[NEEDS VERIFICATION by ear]`
- **Battle enemy keys from the targeted enemy (testing).** With `speech.battleEnemyTarget` and
  `speech.battleEnemyList` on, `K`, `J` and `L` start from the enemy the target cursor is on, and from the first enemy
  when there is no target yet (#253). `[NEEDS VERIFICATION by ear]`
- **The battle turn line.** As each side's turn starts, the mod says "Your turn, 4 actions" or "Enemy turn"
  (`speech.battleTurnLine`) (#252).
- **The battle command wheel, read aloud.** Behind `battleCommandWheel`, `C` in a battle says the command
  wheel's commands with the keyboard key for each, and `LB` held with D-pad `Up` says them with the controller's
  buttons. `LB` with D-pad `Up` no longer steps to the enemy before; `J` still does (#252).
- **Sound cues can be turned off and their volume set.** The mod can now play short sounds of its own, explained in
  [sound cues](https://github.com/Sour-Dev-Home/metaphor-accessibility/blob/main/docs/players/reference/sound-cues.md); `soundCues` and `soundCueVolume` in `settings.json` control
  them. The battle hit sounds arrive with spoken battle hits (#247, #636). `[NEEDS VERIFICATION by ear]`
- **The Archetype Tree, testing.** The character pick says each character, and the tree says each archetype its
  cursor reaches, with its line and rank. Turn it on with `archetypeTree` in the settings file's `speech` object
  (#220). `[NEEDS VERIFICATION by ear]`
- **Party menu is on.** The camp Party screen says its name and each member with their position; the setting
  `partyMenu` is now on by default. Heard in the game on 2026-11-29 for the Party screen; Status and Tactics still
  need work (#218).
- **The Equipment screen says names.** Each character row says the member and their archetype ("Strohl, Warrior, 2 of
  8"); in the slot list the first row says the archetype and the others their slot and what is worn in it ("Weapon,
  Broadsword, 2 of 5"); and taking an item another character wears asks the game's own question before the
  character's place. The list of items for a slot is still said by place (#217). `[NEEDS VERIFICATION by ear]`
- **The Item screen says each item and tab.** Opening the list says "Item", the tab and the focused row; each row says
  its item name and its place ("Tonic, 2 of 12"), including on the weapon, armour, gear and accessory tabs and after a
  wrap to the end, and switching tabs says the tab's name. Choosing who uses an item names each party member after the
  protagonist. Quantities are not said yet (#216). `[NEEDS VERIFICATION by ear]`
- **Skill menu is on.** The camp Skill screen says its name, each character and skill by name with its position, and
  the Archetype or Synthesis tab when it changes. Heard in the game on 2026-11-29; the setting `skillMenu` is now on by
  default (#215).
- **The Followers list says each follower.** Each row says the follower's name, their archetype and their place in the
  list. The rank and the rank-up notice aren't read yet (#199). Still being tested: the `followerList` setting is off
  for now. `[NEEDS VERIFICATION by ear]`
- **The quest list says each quest's name.** Each row says the quest's name and its place ("Wolf Hunt, 1 of 4"), and
  opening a quest says its name and description. Its state and deadline aren't read yet (#194). Still being tested:
  the `questList` setting is off for now. `[NEEDS VERIFICATION by ear]`
- **The Calendar says the day.** Opening the Calendar says "Calendar, Waters Day, day 12 of 30", and each move says the
  weekday and the day you land on (the five weekdays are as heard in a test session). The month, events and discounts
  aren't spoken yet (#193). `[NEEDS VERIFICATION by ear]`
- **Auto-walk:** while the guidance beep guides, H, or LB with Y on the pad, walks you toward it; any button, key or
  stick you press stops it, as do arriving, a line, a menu, a battle or a new area. It needs a controller connected.
  Still being tested, so it's off unless you turn on `field.autoWalk`
  ([#184](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/184)). [NEEDS VERIFICATION by ear]
- **A beep that guides you to something nearby.** In the field, `G`, or `LB` with the D-pad's Right, starts a
  repeating beep toward the thing you last stepped to, or the nearest you aren't already at: from its side, higher
  ahead, faster as you near it. It says when you reach it; press again to stop (#183). `K` and `J` step through the
  nearby list from the keyboard. `[NEEDS VERIFICATION by ear]`
- **What is near, and where am I.** In the field, `N` says the people, doors, chests and enemies near you, nearest
  first, with rough steps and a direction from the camera, as on screen (#686); `LB` with the D-pad's Down and Up
  steps through them. `L`, or `LB` with Left, says the place name the game last showed (#181). `[NEEDS VERIFICATION by ear]`
- **How a battle ended (testing).** "Victory", "Escaped" or "Defeated" as a battle ends (`speech.battleEnd`, off
  until heard). The results screen's EXP, money and spoils aren't read yet (#166). `[NEEDS VERIFICATION by ear]`
- **Battle affinities and reward EXP, testing.** Behind `battleAffinities`, the enemy keys and the target cursor add
  the affinities you have found by hitting that enemy with a skill this session, such as "weak to Fire, resists Ice";
  turn `battleAffinitiesFoundOnly` off to hear them all. Behind `battleRewardExp`, the rewards line adds the beaten
  enemies' EXP and archetype EXP from the game's tables (#164, #255, #166). `[NEEDS VERIFICATION by ear]`
- **Tutorial pop-ups say what they are.** When a tutorial opens, the mod reads its title, how many pages it has, and
  its first page. Each page you turn to is read as "Page 2 of 3" and its text (#118). `[NEEDS VERIFICATION by ear]`
- **Buttons named in tutorials.** Behind the testing setting `buttonNames`, the dash, dodge and Fae Sight buttons say
  RT, B and LT on a controller, and button icons say "key" after keyboard input (#109). `[NEEDS VERIFICATION by ear]`
- **No more gaps where the screen shows a skill, an item or a button.** Text that names a skill or a status condition
  now says its name, as after "Required Skill:". Items, Archetypes, attributes, buttons and other icons, which the mod
  can't name yet, say what kind of thing goes there ("item", "button") instead of leaving a gap, as does the action a
  new key binding clashes with (#108, #109, #564). `[NEEDS VERIFICATION by ear]`
- **A name the mod can't read says "name".** Behind the testing setting `nameStandIn`, a line's name tag whose name
  can't be read says "name" instead of leaving a gap (#107). `[NEEDS VERIFICATION by ear]`
- **Levels for positions, battle hits and speaker names.** `speech.positions` is `always` (as before), `firstFocus` or
  `never`; an older `true` or `false` still works. `speech.battleHitSpeech` is `summary` (as before), `numbers` or `both`;
  the last two are testing and work only with `battleHitNumbers` on, else they act as `summary`. `speech.speakerNames` is `onChange` (as before), `always` or `never`. All
  three are in the settings menu (#664). `[NEEDS VERIFICATION by ear]`
- **Settings for positions, enemy max HP and sound volumes.** `speech.positions` and `speech.battleEnemyMaxHp` leave out
  "of total" and "of max HP"; `limits.cues` sets the sonar, guidance beep and other sounds' volumes under
  `soundCueVolume`. Where am I says the camera tilt as its own line, and the tilt warning adds "press right stick to
  recenter" on the controller. Ctrl+R reads the typed name back, and the name question says it (#664, #854, #852, #856,
  #828, #585, #850). `[NEEDS VERIFICATION by ear]`
- **Save and load slots are read.** Each slot says "Slot 3"; the load list's first row says "Autosave". The place,
  playtime and whether a slot is empty aren't read yet (#622). `[NEEDS VERIFICATION by ear]`
- **Battle target cursor (testing).** With `speech.battleTargetSpeech` and `speech.battleEnemyList` on, moving the
  target cursor to an enemy says it with its HP and place: "Second enemy, 840 of 1320, 2 of 3" (#253).
  `[NEEDS VERIFICATION by ear]`
- **Battle start stun.** Behind `battleStartStun`, a battle that starts with enemies stunned says how many:
  "All 3 enemies stunned" (#772, #626).
- **Battle results text (testing).** With `battleResultsText` on, a won battle's results screen text, such as
  "Purification Result", is said once after "Victory", and the money line from `battleRewards` now says how much you
  hold: "Gained 240 money, 1240 in all, and 30 MAG" (#921).
- **Battle reserve list, testing.** Behind `battlePartyScreen`, the allies you can swap in from the Order menu's Party
  screen are said by name with their position (#922). `[NEEDS VERIFICATION by ear]`
- **Battle party swaps, testing.** Behind `battleFormation`, swapping a reserve ally in says who came in for whom:
  "Strohl, in for Hulkenberg" (#258). `[NEEDS VERIFICATION by ear]`
- **Battle banner names and rewards (testing).** `speech.battleBannerNames` says who a banner is about ("Bow Scourge
  Malmorta cannot move due to Stun!"), and `speech.battleRewards` says the money and MAG a won battle gave ("Gained 240
  money and 30 MAG"). EXP and spoils aren't read yet (#739, #166). `[NEEDS VERIFICATION by ear]`
- **Battle's skill and item lists are read**: "Skills" or "Items" as the list opens, then each skill or item's name
  and "n of total" as you move. F, or R3 on the pad, reads the focused one's description (#247). Past the first
  screen each row keeps its own name as the list scrolls; one whose name isn't known is said by its position.
  `[NEEDS VERIFICATION by ear]`
- **Battle hits are read.** Each hit says its damage, such as "34", or "34 healed". After the action, one line says
  who changed: party members by slot, such as "Ally 1 89, Ally 2 120", and each enemy with its HP left, numbered when
  there are several. Misses and blocked hits aren't read yet, and names aren't known yet (#247).
  `[NEEDS VERIFICATION by ear]`
- **Battle enemy list, turn counts, HP and MP key, hit numbers only (testing).** `speech.battleEnemyList` numbers a
  battle's enemies from its start and lets `K`, `J` and `L` take in every enemy, hit or not ("First enemy, 840 of 1320,
  1 of 3"). The turn line now cuts in ahead of queued hits, and a change in the turn icons mid-turn says the new count
  ("2 actions, 3 half"). `speech.battleHpMp` adds `M` for the party's HP and MP, and `speech.battleHitNumbers` says
  each hit's number alone with the hit sound placed left to right by enemy (#750, #252, #695, #692, #855).
  `[NEEDS VERIFICATION by ear]`

### Changed

- **More features on by default, and new sound defaults.** These passed by ear on 2026-11-30 and are now on in a
  normal install: the battle turn line, start stun, command wheel and Synthesis list, the item and gear descriptions,
  the blocked bump and the sonar (mode Always). Navigation sound set 3 is the default (was 1), wall sound is noise (was tone), and the sonar sounds 2 of a kind (was 1) (#1165, #1085).
- **Sound library on by default.** The settings menu's Sound library section, which plays every mod sound cue with its
  name and meaning, passed by ear on 2026-11-29; the setting `soundLibrary` is now on by default (#1165).
- **Navigation sound files on by default.** The designed navigation sounds (set 1 unless you change it) passed by ear
  on 2026-11-29, so `soundFiles` is now on by default. The sonar's first-time tips name the sound you hear: the active
  set's, or a plain tone with the files off (#1165).
- **The settings menu is sorted by task.** F2's sections are now Start, Dialogue and story, Menus, Battle, Exploring,
  Sounds and volume, Controls and keys, and Help and tips; Start repeats the settings a new player changes most. Rarely
  changed rows wait behind "Show advanced settings", off by default. A feature being tested says so after its value and
  is listed last in its group, and a setting whose parent is off says "needs" and the parent's name. `settings.json`
  keeps its keys (#1174). `[NEEDS VERIFICATION by ear]`
- **Pickups are on.** Things to pick up on the ground are listed in the nearby list as "Item" and sound in the sonar as
  objects; one you have taken drops out on the next press or scan. Heard in the game on 2026-11-29; the setting
  `field.pickups` is now on by default (#1156).
- **Every sound is 10 louder by default.** The sound cue volume, the sonar's loudest and quietest levels, the wall tones,
  the route pings and the sound library rows are each up 10 (capped at 100). Volumes you have set yourself stay (#1151).
- **F2's long sections have groups.** Speech and Field are split into groups such as Battle, Dialogue or Map cursor:
  `Page Down` and `Page Up`, or `RT` and `LT`, jump between groups and say each one's name, and the position counts
  within the group. `Shift` with `Page Down` and `Page Up`, or `RB` and `LB`, still jump a whole section (#1098).
  `[NEEDS VERIFICATION by ear]`
- **The battle status key is B.** It was H, which the mod kept from the game in a battle, so H raises your defences
  (Guard) again. L3 held stays the pad's status button. On the pad, `LB` with D-pad Left steps to the enemy before,
  and every enemy's HP moves to `LB` with D-pad Right.
  ([#1007](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/1007)) [NEEDS VERIFICATION by ear]
- **The mod's settings menu runs one way everywhere.** Left turns a setting off, picks the first choice or lowers a
  number; Right turns it on, picks the last choice or raises it; neither wraps past an end. Enter, or A on the pad,
  turns a setting over. A layout line on opening, naming the sections and their keys, is being tested behind
  `settingsMenuIntro` (#959, #927). `[NEEDS VERIFICATION by ear]`
- **Exits to one place are one row.** When two exits in the nearby list lead to the same place, the list says it once,
  at the nearest, such as "Dorm, 2 ways, nearest 3 steps ahead". It applies to exits the names table names (#956).
  `[NEEDS VERIFICATION by ear]`
- **Half actions are counted as their own unit.** The battle turn line says "0 actions, 1 half action" or "3 half
  actions" rather than "1 half" (#936).
- **Enemy HP without the maximum says just the number.** With `battleEnemyMaxHp` off, an enemy's HP line says
  "First enemy, 840" instead of "840 left" (#854). `[NEEDS VERIFICATION by ear]`
- **Holding LB or RB works again, testing.** In a menu, such as a battle's item list, `LB` and `RB` reach the game at
  once, so its tabs page as usual. Where the mod's chords work, in a battle and in the field, a held `LB` or `RB` stays
  the mod's until you let go, however long you hold it, so you can keep it down while you press the D-pad again and
  again. Let go without pressing anything else, and the game gets a tap, as before. The tap's length is
  `shoulders.tapLength` in the settings file's `limits` (#835). `[NEEDS VERIFICATION by ear]`
- **LB and RB wait until you let go.** In the field and in a battle, `LB` (and `RB` in the field) reaches the game
  when you let go, so the mod's chords, `LB` with `RB` for the reader and `LB` with the D-pad, no longer open the
  popularity ranking, the map or Tactics, and the chord's D-pad press no longer reaches the game either (quick save,
  the memorandum). Tapped alone, they still open them. The battle's `LB` chords (`battleEnemyPad`) are on by default
  now (#811).
- **The mission line reads its objective as its own sentence:** "Mission: The Final Battle. Put an end to the
  kingdom's madness", with no colon read out between them (#743). [NEEDS VERIFICATION by ear]
- **Where am I goes broad to narrow.** `L` says the region, then the area, such as "Principality of Oceana, Forsaken
  Tower", also after loading a save in a dungeon (#742). `[NEEDS VERIFICATION by ear]`
- **Battle banner names are on by default.** A battle banner says who it is about, such as "Bow Scourge Malmorta
  cannot move due to Stun!", without switching `battleBannerNames` on (#739). Heard by ear on 2026-11-24.
- **The guidance beep leads around walls.** It now points at the next turn of a walking route over the map's walkable
  area, not straight through buildings, and plans again if you stray or get stuck. Where it can't find a route it
  points straight and says "No path found, pointing straight" once (#690). `[NEEDS VERIFICATION by ear]`
- **A new objective is spoken too.** When the mission box's objective moves on under the same main mission, the mod
  says the mission line again, once, back in the field (#658). `[NEEDS VERIFICATION by ear]`
- **Reporting a problem is linked from the start.** The README, the player docs and the release notes point to the
  report steps. The Alpha feedback form's log box now says to paste the log's text or attach the file, and to use
  `report-log.previous.txt` after a restart (#597).
- **Fourteen more features are on by default.** Dialogue keys, corner advice, the guidance pause, the shoulder hold or
  tap, objective guidance, wall tones, field strike callouts, the autosave notice, the Archetype Tree, the settings menu,
  key help, settings help, battle item tabs and battle affinities no longer need switching on (#879, #587, #702, #811,
  #652, #830, #696, #543, #220, #754, #868, #560, #851, #164). All but battle affinities were heard by ear.
- **Might not work yet:** battle affinities (#913) and "Couldn't escape!" (#256) couldn't be checked by ear and ship
  untested. "Couldn't escape!" is a battle banner, so it is on with `battleBanners`.
- **Twelve more tested features are on by default.** The return to title question, choice delay, button names, name
  read-back, camera tilt, battle Order menu, battle list views, Item menu, quest list, Followers list, battle start and
  battle banners are heard by ear and no longer need switching on (#810, #814, #109, #585, #828, #771, #737, #216,
  #194, #199, #626, #692).
- **Six more tested features are on by default.** The learned System setting values, stun callouts, the enemy HP keys
  `K`, `J` and `L`, the shop menu, the window close stop and term names are heard by ear and no longer need switching
  on (#770, #772, #767, #736). The pad's enemy chords are still being tested.
- **Five tested features are on by default.** Save slots, the Calendar's day grid, the System menu's rows, battle
  knock-out and defeat outcomes, and "Choice, N options" are heard by ear and no longer need switching on (#622, #193,
  #733, #254, #730). The Calendar's events and month, and a revive outcome, are not checked yet.
- **Speaker names: new default "unvoiced lines only"; movie subtitles only for a different voice language.** A voiced
  line no longer says its speaker (the repeat key still does); unvoiced lines keep the name on change. With
  `speech.movieSubtitles`, a cutscene's subtitles are read only when the voice is Japanese, after the line and never
  over it (#1153, #1150). `[NEEDS VERIFICATION by ear]`
- **The sonar reaches a little farther and far things sound quieter.** It has its own range, 40 steps by default
  (`sonarRange`), while the nearby list keeps 30; volume now drops fastest close by, down to 14 at the edge
  (`sonarQuietest`). A testing beat grid (`sonarGrid`) gives each sound its own turn so none play at once (#1085).
  `[NEEDS VERIFICATION by ear]`
- **The sonar is slower and quieter.** One sound per kind (two by default since #1085), once every 3 seconds, each about half a second
  long and fading in and out, at most volume 60. Seven new settings (`sonarPerKind`, `sonarVoices`, `sonarLoop`,
  `sonarSpacing`, `sonarLength`, `sonarLoudest`, `sonarQuietest`) turn it back up (#1110).
- **The settings menu has fewer, shorter rows.** Sonar is one row that says off, always or while held, and the sound
  volume at 0 stands for the old "Sound cues" switch. Battle rows lose the leading "Battle": "Hits", not "Battle hits".
  Your settings file keeps working as it is (#1174).
- **Designed sonar sounds, testing.** With `soundFiles` on, sound set 1 plays a soft mallet for people, a bell for
  objects and a low plucked string for exits, and the enemy gave-up cue rings and bends down; set 2 keeps the earlier
  sounds (#1085).

### Fixed

- **F2 fixes from the by-ear session.** Choosing a preset is one write, so it reads back as itself and says only its own
  result (#1198). "Replay tips" and the other rows that close F2 keep A or Enter from the game until it is let go, and
  "Hear the key list" reads with F2 open (#1199). "Navigation sound set" is now "Sound set" (#1201).
- **The objective key works in the first open areas.** `O` now guides to the point that leads on in areas like the
  one before the first enemy area, and in an area with no marker at all it says "No marker here; explore to
  continue" (#1097). `[NEEDS VERIFICATION by ear]`
- **Command wheel on R3, testing:** holding `R3` in a battle says the command wheel; a quick press still reaches the
  game's Auto Battle. The hold time is `battle.commandWheelHold`, 400 ms by default (#1094).
- **F2 keeps typed text from the game.** With the settings menu open on a name entry screen, letters no longer reach the
  name, and the name's Enter hint stays quiet (#1086). `[NEEDS VERIFICATION by ear]`
- **Field sounds after review** (testing): overlapping loud sounds are softly limited instead of crackling, the
  guidance beep and route pings stay on their side at a nearby corner, the blocked bump no longer thuds while standing
  still after a pad is unplugged, `F5` reloads the sound files without pausing the game, enemy alerts get the
  head-shadow far ear, and each `F8` mark notes the sound set and sonar voices in the report log (#928, #929, #1035).
- **Corner advice says one line per event.** When the scripted and the party bark open within 5 milliseconds of each
  other, only the first is said (#926). `[NEEDS VERIFICATION by ear]`
- **Battle status on the pad:** hold L3 to hear the party's HP; a tap reaches the game again, so Retry works (#925).
- **Battle Synthesis list, testing:** the turn cost says the 2 icons the screen shows, not the table's 1 (#924).
- **Menu prompts finish.** "Which item?" and "Change whose gear?" are no longer cut off by the first row's line. Part of [#923](https://github.com/Sour-Dev-Home/metaphor-accessibility/issues/923). [NEEDS VERIFICATION by ear]
- **Battle party screen, testing:** each member's row is said too, "front row" or "back row" (#922).
- **Battle reward EXP comes as you win, for every enemy.** With `battleRewardExp` on (testing), the EXP is said as
  "Victory" plays rather than with the money after the results close, and an enemy the mod couldn't tell apart by name
  or HP no longer leaves the EXP out: each enemy is known by the game's own table id (#921).
- **Battle skill list after Analyze:** opening a member's skills after looking at an enemy with Analyze says the
  member's own skills from the first row, not the enemy's (#920). [NEEDS VERIFICATION by ear]
- **A route to a door or chest in a wall no longer says "No path found".** When the cell nearest the target is on
  the wall's far side, the guide tries the other cells around the target until one the player can reach, and a target
  whose height matches no floor near the player (an objective on a raised floor) takes the nearest cell at any height
  (#918, #919). `[NEEDS VERIFICATION by ear]`
- **Equipment says the current archetype.** With `equipmentMenu` on, the character list and the archetype slot say
  the character's own archetype, such as an advanced one, not only its line (#857). `[NEEDS VERIFICATION by ear]`
- **Typing a name no longer fires the mod's keys:** a T or an R in a name at new game turned the dialogue reader off or
  asked for a repeat. While the name entry screen is up, the letter, digit and bracket keys go to the game only (#807).
  [NEEDS VERIFICATION by ear]
- **The game-over screen names the key you'd press.** With Button Display on Auto, it now says "Press Space to
  continue" after keyboard input and "Press A" after pad input, following the buttons the game draws, where it could
  say A on a keyboard (#778). `[NEEDS VERIFICATION by ear]`
- **System settings say On and Off.** With learned setting values on, the System page's on/off rows say Off or On instead
  of 0 or 1, and Button Display says Auto or Type 1 to 4 instead of 0 to 4 (#770). `[NEEDS VERIFICATION by ear]`
- **The reader key works outside dialogue.** `T`, or `LB` with `RB`, now turns the reader off and on in the field and
  over a tutorial pop-up, so a reader turned off before a pop-up can be turned back on (#769).
  `[NEEDS VERIFICATION by ear]`
- **Each battle numbers its enemies afresh.** A battle fought soon after another no longer goes on from its count
  ("Seventh enemy"); its enemies are numbered from the first again (#750). Testing: `battleNumberReset`.
  `[NEEDS VERIFICATION by ear]`
- **Battle lists name their rows after a wrap.** Moving up from the first row of a battle skill or item list to the
  last, and on up from there, now says each row's name, not only its position, also right after switching item tabs
  (#737). Testing: `battleListViews`. `[NEEDS VERIFICATION by ear]`
- **The shop's lists and confirm are named.** Buy says each weapon and armour's name, which were said by place; Sell
  says each tab's name as it opens and as you switch tabs, which were silent; Buy no longer opens on "Sell All"; and the
  purchase's confirm says Buy or Cancel instead of "1 of 2" (#736). `[NEEDS VERIFICATION by ear]`
- **Load list name:** a screen reusing a closed menu's cursor is no longer named for the closed menu (#732).
- **Wall tones are heard.** The steady hum was too quiet to hear: `field.wallVolume` now
  defaults to 90 (was 50), and a wall's loudness falls in a straight line over the range instead of dropping off
  near the wall (#1155). `[NEEDS VERIFICATION by ear]`

### Removed

- **Distance tiers is removed.** The testing setting `distanceTiers` and its pings are gone: volume follows the
  distance curve everywhere, and wall noise plays whenever Wall sound is noise. A settings file that still has
  `distanceTiers` loads fine and the key is ignored (#1211).

