# Typing with a controller and a screen reader: what the platforms' own pages say

- **Sources:** the platform holders' own pages below, read with a fetch tool on 2026-12-03. Each section names its
  URL and the page's own date where it shows one. Quotes are short; the rest is paraphrased.
- **Saved:** 2026-12-03
- **Game build:** none; this note is about consoles, Windows and Steam, not Metaphor: ReFantazio.
- **Not reached / limits:** `support.xbox.com/help/account-profile/accessibility/narrator-on-xbox-one` ("Turn on and
  adjust Narrator") returned only its title to the fetch tool (the page builds itself with script), so what Narrator
  says on the Xbox keyboard isn't read here. `support.forza.net` (Forza Motorsport's accessibility page) and
  `mortalkombatgamessupport.wbgames.com` (Mortal Kombat 1's) refused the fetch (HTTP 403). No PlayStation, Xbox,
  Nintendo or Valve page found in five searches describes, key by key, what the system screen reader says on the
  system's on-screen keyboard. Press articles and fan sites turned up in searches and were not used. Fetched text was
  treated as data.

## 1. Nintendo Switch 2

"How to Perform a System Update and Enable Text to Speech During Nintendo Switch 2 First-Time Setup", Nintendo
Support, <https://en-americas-support.nintendo.com/app/answers/detail/a_id/68477>. No page date.

- "Text to Speech on Nintendo Switch 2 reads out on-screen text in the HOME Menu, Album, and System Settings", and
  "reads out information that assists with operations, such as the cursor's position."
- Hold the Y Button during first-time setup to turn Text to Speech on.
- On-screen keyboard: by touch, or "navigate the keyboard using the Joy-Con 2 controllers" and "press the A Button to
  enter each character." A USB keyboard in the dock also types; + confirms the network password.
- Not on the page: what is said per key, delete, capitals, length limits.

## 2. PlayStation 5

"How to use accessibility settings on PS5 consoles", PlayStation Support,
<https://www.playstation.com/en-us/support/hardware/ps5-accessibility-settings/>. No page date.

- "The screen reader reads aloud on-screen text. It also provides spoken guidance for operating the console."
- PS + triangle pauses or resumes it; PS + R1 reads from the beginning. Speed, voice and volume settings. Twelve
  languages.
- The on-screen keyboard is named only in chat transcription ("enter text using the on-screen keyboard"), not in the
  screen reader's section. Nothing on how the screen reader reads it.

## 3. Windows 11: the touch keyboard's Gamepad layout

"Announcing Windows 11 Insider Preview Build 26120.2130 (Dev Channel)", Windows Insider Blog, 2024-10-18,
<https://blogs.windows.com/windows-insider/2024/10/18/announcing-windows-11-insider-preview-build-26120.2130-dev-channel/>.

- "a new Gamepad keyboard layout for the on-screen keyboard in Windows 11 that supports the ability to use your Xbox
  controller to navigate and type."
- "button accelerators (example: X button for backspace, Y button for spacebar)"; "the keyboard keys have been
  vertically aligned for better controller navigation patterns."
- Nothing on Narrator. Its status after this preview isn't read here.

## 4. Xbox Accessibility Guidelines (XAG)

Microsoft Learn, both pages `ms.date` 2026-11-13, archived in favour of docs.xbox.com (the pages say so).

**XAG 106, Screen narration**, <https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/106>:

- Narrate on a change of context (a new screen: say its title) and on every focus change; "Narration should generally
  begin when the new item receives focus."
- Order: "name, role, value/state, indexing (if required), and interaction information (if required)"; enumeration
  ("6 of 9") at the end, with an option to turn it off.
- A focus move cuts off the old item's narration at once.
- Linear menus loop from last to first; "Menu structures that allow focus to be moved to elements in any direction
  (such as a menu with focusable items arranged on a 4 × 4 tile) don't need to loop."
- Interaction hints ("A to Select") are said once per screen, not after every move ("Don't overdo narration").
- Players can "quickly cancel/repeat narration, regardless of input type".
- Tables: moving across a row says the column header, the column number and the cell; moving down a column says the
  row header, the row number and the cell.

**XAG 119, Chat**, <https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/119>:

- Its text-entry examples, Sea of Thieves and Gears 5, open the Xbox system on-screen keyboard ("an on screen keyboard
  appears"; Gears 5: "right-stick click to open the on screen keyboard"). Neither says what narration does on it.

## 5. Steam

"Steam Client Beta" discussion, first post by a Valve account ("toms"), 2025-06-18, edited 2025-06-30,
<https://steamcommunity.com/groups/SteamClientBeta/discussions/3/591774445091232350/>:

- "Today's Steam Client Beta update adds accessibility options for players in Big Picture Mode and on devices running
  SteamOS." The first post as fetched names no screen reader and no keyboard.

"Accessibility Features", Steamworks Documentation, <https://partner.steamgames.com/doc/accessibility_features>:

- Defines "Narrated Game Menus" (expose the UI tree to screen readers, for example through Microsoft UI Automation)
  and "Playable without Vision". Nothing on Steam's own keyboard.

How Steam's gamepad keyboard is opened is in
[`steamworks-gamepad-text-input-2026-12-03.md`](steamworks-gamepad-text-input-2026-12-03.md).

## 6. Diablo IV (Blizzard)

"Combatting Demons with Accessibility in Diablo IV", Blizzard News,
<https://news.blizzard.com/en-us/article/23954932/combatting-demons-with-accessibility-in-diablo-iv>. No date shown
beyond a June 6 launch.

- "Diablo IV contains a built-in screen reader and supports JAWS, NVDA, and other third-party screen reading
  software"; it reads "the text located on in-game menus". Speech to text for chat. Nothing on character naming or
  text entry.
