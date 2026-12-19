# What a PC program can drive on each pad's motors and haptics: SDL, Steam Input, DualSense and Switch Pro (#2288)

- **Source:** read with a web fetch on 2026-12-19:
  - SDL 3 wiki: [SDL_RumbleGamepad](https://wiki.libsdl.org/SDL3/SDL_RumbleGamepad),
    [SDL_RumbleGamepadTriggers](https://wiki.libsdl.org/SDL3/SDL_RumbleGamepadTriggers),
    [SDL_SendGamepadEffect](https://wiki.libsdl.org/SDL3/SDL_SendGamepadEffect).
  - SDL source on `main` (read 2026-12-19, no commit pinned by the fetch):
    [`src/joystick/hidapi/SDL_hidapi_ps5.c`](https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_ps5.c)
    and [`SDL_hidapi_switch.c`](https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_switch.c).
  - Steamworks: [ISteamInput](https://partner.steamgames.com/doc/api/ISteamInput) (the first half of the page).
  - dekuNukem, [Nintendo_Switch_Reverse_Engineering: `rumble_data_table.md`](https://github.com/dekuNukem/Nintendo_Switch_Reverse_Engineering/blob/master/rumble_data_table.md).
  - DJm00n's gist, forked from Ohjurot's `DualSense_WASAPI_Vibration.cpp`:
    [DualSense haptics through audio channels 3 and 4](https://gist.github.com/DJm00n/f5e3062d54cc675827e5578f904efe0d)
    (created 2022-04-13).
  - A web search summary of [PC Gamer](https://www.pcgamer.com/hardware/controllers/dualsense-pc-gamers-have-been-vindicated-at-last-as-haptic-support-is-finally-here-though-no-thanks-to-sony/)
    on DualSense haptics over Bluetooth on Windows (a secondary source; the article itself was not fetched).
- **Saved:** 2026-12-19.
- **Game build:** none; these are libraries, APIs and community notes, not the game. What the game imports for pads
  on build `548ddc95…` is in [`controller-output-imports-2026-12-19.md`](controller-output-imports-2026-12-19.md).

Quotes are exact; text outside quotes is a summary.

## SDL 3: the two-motor call, trigger motors and raw effects

`SDL_RumbleGamepad`:

```c
bool SDL_RumbleGamepad(SDL_Gamepad *gamepad, Uint16 low_frequency_rumble, Uint16 high_frequency_rumble, Uint32 duration_ms);
```

- `low_frequency_rumble`: "the intensity of the low frequency (left) rumble motor, from 0 to 0xFFFF."
- `high_frequency_rumble`: "the intensity of the high frequency (right) rumble motor, from 0 to 0xFFFF."
- "Each call to this function cancels any previous rumble effect, and calling it with 0 intensity stops any rumbling."
- "This function requires you to process SDL events or call SDL_UpdateJoysticks() to update rumble state."
- "This function is available since SDL 3.2.0."

`SDL_RumbleGamepadTriggers(SDL_Gamepad *gamepad, Uint16 left_rumble, Uint16 right_rumble, Uint32 duration_ms)`:
"This is currently only supported on Xbox One gamepads." Since SDL 3.2.0.

`SDL_SendGamepadEffect(SDL_Gamepad *gamepad, const void *data, int size)`: "the data to send to the gamepad." The
page has no remarks on what the data means or which pads take it. Since SDL 3.2.0.

## SDL's DualSense driver (`SDL_hidapi_ps5.c`)

- Licence: the zlib licence, "Copyright (C) 1997-2026 Sam Lantinga"; "3. This notice may not be removed or altered
  from any source distribution."
- The output report's `DS5EffectsState_t` has `Uint8 ucRumbleRight;` and `Uint8 ucRumbleLeft;`.
- Connection kinds, in comments: "// Connected over USB", "// Connected over Bluetooth, using enhanced reports",
  "// Connected over Bluetooth, using simple reports (DirectInput enabled)"; "// Bluetooth reports need a CRC at the end
  of the packet (at least on Linux)"; "// Nothing to do, enhanced mode is a one-way ticket".
- Rumble, in comments: "// Enable rumble emulation", "// Enable improved rumble emulation on 2.24 firmware and newer",
  "// Shift to reduce effective rumble strength to match Xbox controllers", "// Disable audio haptics", "// Leaving
  emulated rumble bits off will restore audio haptics".
- `HIDAPI_DriverPS5_RumbleJoystick` keeps the top byte of each motor value:
  `ctx->rumble_left = (low_frequency_rumble >> 8);`, `ctx->rumble_right = (high_frequency_rumble >> 8);`, then sends
  the effects report.

So SDL drives a DualSense's two "emulated" rumble values through a HID output report, over USB and Bluetooth, and
turns the audio haptics off while it does.

## SDL's Switch Pro driver (`SDL_hidapi_switch.c`)

- `EncodeRumble`: "High-band frequency and low-band amplitude are actually nine-bits each so they" "take a bit from the
  high-band amplitude and low-band frequency bytes respectively". Each motor gets four bytes of frequency and
  amplitude, neutral when both amplitudes are zero.
- `HIDAPI_DriverSwitch_ActuallyRumbleJoystick`: "Experimentally determined rumble values. These will only matter on
  some controllers as tested ones"; it uses fixed `k_usHighFreq = 0x0074` and `k_ucLowFreq = 0x3D` (encoded values,
  not hertz).
- "// How often you have to refresh a long duration rumble to keep the motors running" above
  `#define RUMBLE_REFRESH_FREQUENCY_MS 50`; above `RUMBLE_WRITE_FREQUENCY_MS`: "If you send commands more frequently
  than this, you can turn off the controller".

So SDL maps the two-motor call onto the Switch Pro's HD rumble at fixed frequencies; it does not expose the frequency.

## The Switch's HD rumble encoding (dekuNukem)

- "The encoding algorithm for frequency is log2((double)freq/10.0)*32.0."
- "The algorithm for amplitude is split in 3 range indexes (idx < 16, 16 <= idx < 32, idx < 128)".
- "The high frequency and low amplitude are encoded and must always add the "control" byte to the HA/LF byte."
- The example code fills `byte[0]` to `byte[3]` per actuator, high band first, and comments "//Left linear actuator."
- No licence was visible on the page.

## Steam Input (ISteamInput)

- `TriggerVibration`: "Trigger a vibration event on supported controllers." "This API call will be ignored for
  incompatible controller models." "This generates the traditional "rumble" vibration effect." "The Steam Controller
  (2015), Steam Controller (2026), and Steam Deck will translate rumble into haptics automatically".
- `TriggerVibrationExtended`: adds "Xbox Impulse Trigger motor values"; "On Windows support for Xbox Impulse Trigger
  motor values requires user installation".
- `TriggerSimpleHapticEvent`: "Currently only the Steam Controller (2015), Steam Controller (2026), and Steam Deck
  support haptic pulses." Its `nGainDB` "is combined with the user's haptic strength setting."
- The part read says nothing on whether Steam Input passes a program's own XInput rumble on to a PlayStation or
  Switch pad it presents as an Xbox pad.

## DualSense haptics as audio (community)

- The gist's title: "Minimal demo to get the DualSense controller vibrating using the haptic feedback (Audio device
  channel 3 and 4)"; its header says "Probably the only 4 channel audio device on your computer."
- It uses WASAPI (`IAudioClient`, `IAudioRenderClient`) in exclusive mode, writes a 20 Hz sine to channels 3 and 4
  (indices 2 and 3) and zeroes the others. No licence is shown.
- No Sony documentation of the channel layout was found.
- The search summary of PC Gamer: Windows' Bluetooth stack doesn't carry Sony's own audio-over-Bluetooth link, so the
  audio haptics generally need USB on Windows `[NEEDS VERIFICATION]` (secondary).
