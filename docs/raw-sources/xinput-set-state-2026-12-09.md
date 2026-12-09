# XInput: XInputSetState and XINPUT_VIBRATION, the call that drives a pad's motors (#915)

- **Source:** Microsoft Learn, Win32 API reference (`xinput.h`, each page updated 2024-02-22):
  [XInputSetState](https://learn.microsoft.com/en-us/windows/win32/api/xinput/nf-xinput-xinputsetstate),
  [XINPUT_VIBRATION](https://learn.microsoft.com/en-us/windows/win32/api/xinput/ns-xinput-xinput_vibration); and the
  Windows SDK 10.0.26100.0 header `Include/10.0.26100.0/um/Xinput.h`, for `XUSER_MAX_COUNT`.
- **Saved:** 2026-12-09.
- **Game build:** none; this is the Windows API, not the game. That the game imports `XInputSetState` from
  `XINPUT1_4.dll` on build `548ddc95…` is in [`input-route-2026-11-16.md`](input-route-2026-11-16.md).

## XInputSetState

"Sends data to a connected controller. This function is used to activate the vibration function of a controller."

```cpp
DWORD XInputSetState(
  [in]      DWORD            dwUserIndex,
  [in, out] XINPUT_VIBRATION *pVibration
);
```

- `dwUserIndex`: "Index of the user's controller. Can be a value from 0 to 3."
- `pVibration`: "Pointer to an XINPUT_VIBRATION structure containing the vibration information to send to the
  controller."
- Return value: "If the function succeeds, the return value is **ERROR_SUCCESS**. If the controller is not connected,
  the return value is **ERROR_DEVICE_NOT_CONNECTED**. If the function fails, the return value is an error code defined
  in WinError.h. The function does not use *SetLastError* to set the calling thread's last-error code."
- Requirements: header `xinput.h`; library `Xinput.lib`, `Xinput9_1_0.lib`; DLL `Xinput1_4.dll`, `Xinput9_1_0.dll`.

## XINPUT_VIBRATION

```cpp
typedef struct _XINPUT_VIBRATION {
  WORD wLeftMotorSpeed;
  WORD wRightMotorSpeed;
} XINPUT_VIBRATION, *PXINPUT_VIBRATION;
```

- `wLeftMotorSpeed`: "Speed of the left motor. Valid values are in the range 0 to 65,535. Zero signifies no motor use;
  65,535 signifies 100 percent motor use."
- `wRightMotorSpeed`: the same, for the right motor.
- Remarks: "The left motor is the low-frequency rumble motor. The right motor is the high-frequency rumble motor. The
  two motors are not the same, and they create different vibration effects."

## Xinput.h (Windows SDK 10.0.26100.0)

```c
// User index definitions
#define XUSER_MAX_COUNT                 4
```
