# JBL Quantum Audio Switch

Windows tray tool that switches the default audio devices when a **JBL Quantum headset with a USB dongle** is turned on or off.

The USB base station stays plugged into the PC. Windows therefore often keeps showing the headset device even after the headset is off. This program queries the dongle's actual link state and then switches:

- **Headset on:** playback to the Game device, chat/communications and microphone to the Chat device
- **Headset off:** back to the fallback device, for example speakers

If several JBL dongles are plugged in at the same time, the tool watches all of them. It switches to the headset that is currently on.

## Supported headsets

The tool recognizes common JBL Quantum wireless models with a 2.4 GHz dongle:

- HIDV1: Quantum 350, 360, 360P, 360X, 600, 610, 800, 810, 910, 910P, 910X
- HIDV3: Quantum 520, 520X, 650, 650X, 850, 950, 950X
- Quantum One, if the dongle reports the same link state

Wired models without a dongle, Quantum TWS, and stream microphones are not included.

So far only the Quantum 950 and Quantum 650 have been tested. Other models are recognized from the known dongle IDs, but it is not guaranteed that they will work immediately.

## Requirements

- Windows 10 or Windows 11
- JBL Quantum headset with USB dongle
- .NET Framework 4.x (already included with Windows 10/11)

## Start

1. Run `dist\JblQuantumAudioSwitch.exe`
2. On first start, choose the fallback device, for example your speakers
3. The program stays in the notification area of the taskbar

Optional:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

This copies the EXE to `%LOCALAPPDATA%\JblQuantumAudioSwitch` and starts it.

## Usage

Right-click the tray icon:

- Refresh status
- Switch to headset now
- Switch to fallback device now
- Settings
- Exit

In Settings you can set fallback devices, microphone switching, and auto-start.

Diagnostics without the tray:

```bat
dist\JblQuantumAudioSwitch.exe --diagnose
```

## Build from source

```bat
build.bat
```

The build uses the Windows compiler `csc.exe` and runs the protocol tests.

## Notes

- QuantumENGINE can run at the same time. The tool opens the HID interface in shared mode.
- If the headset was already on before the PC started, the status can stay unknown for a short time until the dongle answers. Turning the headset off and on again helps.
- This project is unofficial and is not affiliated with JBL or HARMAN.
- Only the Quantum 950 and Quantum 650 have been tested so far. Other models may need extra work before they switch correctly.
