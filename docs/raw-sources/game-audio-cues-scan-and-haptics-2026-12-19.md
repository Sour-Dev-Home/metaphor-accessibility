# Games' scan cues, cue glossaries and haptic cues, and the guidelines on haptics (#2283)

- **Source:** web pages read with a fetch tool on 2026-12-19; each section names its URL. Quotes are short and were
  returned by the fetch tool as exact; anything else is paraphrase.
  1. Naughty Dog, "The Last of Us Part II: Accessibility Features Detailed", 2020-06-09,
     `https://naughtydog.com/blog/THE_LAST_OF_US_PART_II_ACCESSIBILITY_FEATURES_DETAILED`.
  2. Microsoft, Xbox Accessibility Guideline 103, "Additional channels for visual and audio cues",
     `https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/103` (archived page, its
     `updated_at` 2026-12-02; it points to docs.xbox.com for the live copy).
  3. Microsoft, Xbox Accessibility Guideline 110, "Haptic feedback",
     `https://docs.xbox.com/build/game-principles/accessibility/xag-deep-dives/xag-110-haptic-feedback` (no date on the
     page).
  4. Game Accessibility Guidelines, "Include toggle/slider for any haptics",
     `https://gameaccessibilityguidelines.com/include-toggle-slider-for-any-haptics/` (no date on the page).
  5. Xbox Wire, Forza Motorsport's Blind Driving Assists, 2023-04-27,
     `https://news.xbox.com/en-us/2023/04/27/forza-motorsport-accessibility-features-blind-driving/`.
  6. Family Gaming Database, Street Fighter 6 accessibility entry,
     `https://www.familygamingdatabase.com/accessibility/Street+Fighter+6` (a third-party review, not Capcom's).
  7. Matthew Gallant's talks page, `https://gangles.ca/talks/`.
- **Saved:** 2026-12-19.
- **Game build:** none; these are other games and platform guidelines, not Metaphor: ReFantazio.
- **Not read:** the Game Accessibility Conference 2020 talk "Accessibility in The Last of Us Part II: A 3-Year
  Development Journey" (Emilia Schatz, Matthew Gallant; a video, linked from source 7, not watched); Capcom's own Street
  Fighter 6 manual (not found by two searches; press articles were not used); Morelli et al., "VI-Tennis: a
  vibrotactile/audio exergame for players who are visually impaired", FDG 2010, DOI 10.1145/1822348.1822368 (ACM, only
  its listing seen). No study of left/right localisation of a gamepad's two rumble motors was found in two searches.
  Already saved: TLOU2's option lists in
  [`tlou2-accessibility-options-2026-11-21.md`](tlou2-accessibility-options-2026-11-21.md), XInput's vibration API in
  [`xinput-set-state-2026-12-09.md`](xinput-set-state-2026-12-09.md).

## 1. The Last of Us Part II (Naughty Dog blog, 2020-06-09)

**Enhanced listen mode:**

- "Enables the ability to scan for items |Circle| and enemies |Square| while in listen mode."
- "Send out a scan triggering audio cues at the target's location."
- "The pitch of the sound changes based on the target's height relative to you."
- With navigation assistance, "pressing |L3| while in listen mode will direct the player towards the most recently
  scanned item or enemy."
- Scan Range: "Adjust the maximum distance of Enhanced Listen Mode scans." (10 m to 30 m.)
- Scan Time: "Adjust time for an Enhanced Listen Mode scan to reach its maximum distance." (1 s to 5 s.)
- Input: "Hold |R1| to listen. Release to stop listening." (A toggle option exists.)

**Traversal audio cues:** "Plays a sound cue for:" "Jumpable gaps, climbable ledges, and squeeze-throughs"; "Areas that
require crouching or going prone"; "Interacts and pick-ups"; "Nearby breakable glass"; "Gaining or losing movement
control"; and, with ledge guard, when it activates.

**Ledge guard:** "Guards against falling off ledges with additional audio and vibration feedback." "Prevents you from
falling from ledges that will kill you."

**Combat vibration cues:** "Enables vibration cues to assist with combat." "Plays a vibration cue for:" "Incoming enemy
melee attacks", "Aiming at an enemy", "Landing a shot on an enemy". Guitar: "Enables a vibration cue when the correct
guitar note for story progression is selected."

**Audio cue glossary:** "These audio cues are catalogued in an audio glossary that you can refer back to at any time."
"Browse and listen to various audio cues that appear throughout gameplay."

## 2. XAG 103: additional channels

- Haptics: "Haptic rumbling patterns of a controller can be used as an additional way to alert a player of visual or
  audio information". "Haptics should be used in conjunction with at least one other type of cue, because some players
  might choose to disable the haptics on their input device or could be using a device that doesn't have haptic
  capability." Players "might choose to disable haptic vibrations if it causes irritation or pain."
- Examples of scan and proximity cues: in Assassin's Creed Valhalla, "Odin's Sight" performs "a quick scan of their
  nearby surrounding environment", with "a spatial audio cue of where that item appears". In Gears 5, the "Fabricator
  Ping" "emits a ping that increases in volume and frequency the closer the player gets to the fabricator."
- Distinct event sounds: Grounded "implemented distinct sounds for different types of attack scenarios", a "hollow"
  swing for a miss, a contact sound, and an "explosion" when an enemy is killed. In Killer Instinct, "audio cues for
  giving, receiving, and blocking an attack are properly stereo panned."

## 3. XAG 110: haptic feedback

- Goal: "Ensure players can configure haptic feedback", "supporting players who benefit from it as an additional output
  modality" and "players who prefer to disable it due to discomfort or pain."
- If haptics are supported, players can: "Turn it off."; "Adjust intensity across a wide range (from off to maximum).";
  "Rely on other feedback. Haptic feedback is never the sole channel — always paired with visual and/or auditory
  indicators."
- "haptics can also cause distraction, discomfort, or pain for players with sensory-processing conditions or chronic
  pain."
- The page says nothing on directional haptics or distinct patterns.

## 4. Game Accessibility Guidelines: haptics toggle

"haptics – controller rumble etc – can cause discomfort, pain, and even injury." "So at a minimum always offer the
ability to turn of it off." "This applies even for platforms that have a system wide toggle". "If you are using multiple
types of haptics for different purposes (e.g. an occasional cue to warn you of enemy proximity" "alongside a frequent
cue for atmospherics) allow each type to be controlled independently".

## 5. Forza Motorsport, Blind Driving Assists (Xbox Wire, 2023-04-27)

Cues give "audible information about their position and orientation on track, approach and progress through turns", and
"information about the car, such as how much deceleration is needed, when to shift". Players can "listen to detailed
descriptions, as well as a preview of each audio cue they will encounter on-track"; "There's a learning curve while you
discover how to drive by relying on the audio cues"; they can "enable each set of cues individually as well as adjust
their pitch and volume." No word on vibration.

## 6. Street Fighter 6 (Family Gaming Database, third party)

"There's a sound effect that plays to let you know how far away from your opponent you are"; it "changes depending on
whether you're on the right or left of them, and varies in frequency depending on your distance." Its "Informative
Vibration" entry: "Controller vibration indicates events or interactions in the game, echoing visual and audio cues."
The page does not mention the hit-type sounds; press coverage (not used) names "High/Mid/Low Attack Hit Symbol Sound"
options `[NEEDS VERIFICATION]` against Capcom's manual.

## 7. Gallant's talks page

Lists "Accessibility in The Last of Us Part II: A 3-Year Development Journey", Game Accessibility Conference 2020, with
Emilia Schatz; description: "With over 60 accessibility settings, The Last of Us Part II is the most ambitious game
Naughty Dog has ever made". Video linked; no slides listed.
