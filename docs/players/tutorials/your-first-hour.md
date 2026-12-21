# Your first hour with the mod

> **Draft for testers.** This is written for the stable release `v0.1.0`. Lines marked `[NEEDS VERIFICATION]` have not been heard in the
> game with a screen reader. Written for NVDA.

This walks you from the download to your first battle: what to install, what you should hear at the first launch, the
few keys to learn first, the settings worth changing, and what the mod says in a fight. It links to the pages that hold
the full detail instead of repeating them. Features marked "testing" are off in a normal install, so this page does not
rely on them.

## Before you start

You need the game on PC, NVDA running, and the mod's download. The newest download is the pre-release on the
[releases page](https://github.com/Sour-Dev-Home/metaphor-accessibility/releases). Pre-releases may change or break
between versions.

## Step 1: Download and install

1. Download the file ending in `-installer.exe` from the latest release, or the zip.
2. Follow [Install the mod](../how-to/install-the-mod.md). The installer speaks each step and asks its questions in
   Yes and No windows. If Windows warns about the file, that page says what to press.
3. Near the end it asks how much of the screen you can see. If you see none of it, answer Yes to the first question;
   every part of the mod then stays on. You can change any of it later.
4. It ends by running an install check and saying where the mod is. Press any key to close the window.

If the download came as a zip, the page also says how to check it
([Check a download](../how-to/check-a-download.md)).

## Step 2: First launch

1. Open the shortcut the installer put on your desktop, "Metaphor ReFantazio with accessibility". Do not start the game
   from Steam. `[NEEDS VERIFICATION]` Whether Steam also works.
2. When the game starts you should hear one of three messages, once. "Metaphor accessibility loaded" means the mod is
   running. The other two mean it is off; if you hear one of them, or nothing, open
   [Troubleshoot the mod](../how-to/troubleshoot.md).
3. The first time, the title screen adds a welcome: the mod's name and version, then "is running. In the field, N says
   what's near you, L says where you are, Y guides you." It is said once. `[NEEDS VERIFICATION]` By ear with NVDA.
4. Then the mod asks whether lists and menus should say full or brief. Press `Enter` or `A` for full, with positions
   such as "3 of 37". Press `Escape` or `B` for brief, with just the name. Any other key skips it, and the
   settings menu can run it again. `[NEEDS VERIFICATION]` By ear with NVDA.

The mod speaks through your screen reader. The game's own voiced lines are the actors; what the mod reads of them is a
setting, covered in step 4.

## Step 3: The keys to learn first

The full list, with the controller buttons, is in [Keys and what the mod speaks](../reference/keys-and-speech.md).
These are the ones to learn first. Keyboard keys are given first, then the controller.

- The repeat key. In a dialogue window, press `R`, or `X` on the controller, to hear the last line again in full.
- The details key. In a menu, press `F3`, or press the right stick in (`R3`), to hear more about the entry you are on.
  Some entries have no more to say yet, and the mod says "No more details".
- Where am I. Walking in the field, press `L`, or hold `LB` and press D-pad Left, to hear where you are.
- What is near. In the field, press `N` to hear what is near you, nearest first. `K` steps to the next thing on that
  list and `J` to the previous one. On the controller, hold `LB` and press D-pad Down or Up.
- Guide me. In the field, press `Y`, or hold `LB` and press D-pad Right, and the mod guides you to a nearby thing with
  a beep.
- Settings. Press `F2` on any screen, or hold `LT` and `RT` and press `View` on the controller, to open the mod's
  settings menu. `Escape` or `B` closes it.
- Automatic speech on and off. In a dialogue window or a menu, `T`, or `LB` and `RB` held together, turns what the
  mod says by itself off and on again. It says how to turn it back on.
- Mark a moment. If something was wrong or the mod said nothing, press `F8`, or hold `LT` and `RT`, then press `Menu`, for one
  second. It writes a note to the report log. [Report a problem](../how-to/install-the-mod.md#report-a-problem) says
  what to attach.
- Laptop keys. If your F-keys need `Fn`, each has a second key: `.` for `F3`, backtick for `F2`, `\` for `F8`, and `/`
  says the keys where you are, like `F1`. The [keys page](../reference/keys-and-speech.md#keys-and-buttons) lists all.

The mod also says short tips as you go, once each, the first time you reach something: the first menu, the settings
menu, a sound kind, the world map and the battle commands. `[NEEDS VERIFICATION]` By ear; see
[Known issues](../reference/known-issues.md) for what does not speak yet.

## Step 4: Settings worth changing

Press `F2`. The mod says "Mod settings", the section and the first setting. The first section, Start, holds the few
settings a new player changes most. In the menu:

1. `Up` and `Down` move between settings. Each says its name and value.
2. `Left` and `Right` change the value. The mod saves at once and says "saved".
3. `F3` or `R3` says what the setting does.
4. `Page Down` and `Page Up` jump between groups, and `Shift` with them jumps between sections.

In Start, look at these:

- Voiced lines. What the mod says for lines the actors speak: nothing, the speaker's name only, or the full line. The
  default is auto. See [Change how voiced lines are read](../how-to/change-how-voiced-lines-are-read.md).
- Positions. Whether lists and menus say "Tonic, 3 of 37" or just the name. The default is always. Choose the name
  alone if the positions slow you down.
- Sound volume. How loud the mod's sounds are, from 0, which is off, to 100. The default is 60.
- Battle hit speech. What each hit in a battle says. The default is a summary, such as "Second enemy, 45".
- Replay tips. Says the tips again.

Every setting, its default, and the file it lives in is in [Settings](../reference/settings.md). You can change keys
in the menu, in Controls and keys, and in the file, which that page explains.

## Step 5: Your first fight

Everything here is on by default. You will hear each hit as it lands, with the target and the number, such as "Second
enemy, 45", followed by whether it knocked someone out. A battle that starts with the enemy striking first begins with
"Ambushed". Banners, such as a boss warning or a stun, are read with the name of who they are about.

Keys in a fight:

- `F6`, or hold `LB` and press D-pad Left, or hold `R3`, says the command wheel: each command and the key or button for
  it. A quick `R3` press still does Auto Battle.
- `K` and `J`, or `LB` held with D-pad Down and Up, step to the next and previous enemy and say its HP. They know
  only the enemies you have hit so far, so with none hit yet they say "No enemy hit yet".
- `L`, or `LB` held with D-pad Right, says every enemy's HP in one line.
- `L3` held for about a third of a second says the party's HP.
- The repeat key and the details key work as before.

Saying whose turn it is, the party's HP and MP, and what an enemy looks like are still being tested and are off in a
normal install. [Keys and what the mod speaks](../reference/keys-and-speech.md#in-a-battle) lists what a fight says and
what is missing. `[NEEDS VERIFICATION]` By ear: the whole of this step has not been played blind end to end.

## If something goes wrong

If the mod goes quiet, open [Troubleshoot the mod](../how-to/troubleshoot.md). If the game closes, see
[Find crash details](../how-to/find-crash-details.md). To report either, mark the moment with `F8`, then follow
[Report a problem](../how-to/install-the-mod.md#report-a-problem).
