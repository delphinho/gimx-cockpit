# GIMX Cockpit

**A Windows app for [GIMX](https://github.com/matlo/GIMX): start/stop, profile editor and live view in one window,
with an improved `gimx.exe`.** Built for driving a PC wheel (for example a Simucube direct drive base)
on a PS5 through a Brook wheel adapter, but it works with any GIMX wheel setup.

![Drive tab](docs/screenshots/drive.png)

> Unofficial project based on GIMX. Not affiliated with the GIMX author, Sony, Logitech, Brook or any wheel maker.

## Download

Get the latest **`GimxCockpit-x.y.z.zip`** from the [Releases](../../releases) page.
It contains everything: GIMX Cockpit, the improved `gimx.exe` and all DLLs. No installation needed.

## Features

**Drive**
- Start and stop GIMX with one button; pick the profile and the COM port of the GIMX adapter
- **Automatic restart** if GIMX stops (for example when the adapter connection drops), with a configurable delay
- **Reconnect button on the wheel**: hold it for 1 second and GIMX restarts right away
- Live view: two animated wheels, *Your wheel* (what your wheel does) and *In game*
  (what GIMX sends to the console, including the buttons pressed right now),
  rev LEDs showing how far the wheel is turned, pedals and force feedback
- Session info: steering range the game asks for, running time, automatic restarts, last interruption

**Profile**
- Create and edit GIMX profiles without the GIMX config editor
- Assign steering and pedals by moving them; calibrate the pedals (released position and full travel)
- Assign buttons on a drawn wheel: click a button in the picture, press the button on your wheel (or the other way round).
  Includes the H-shifter (gears 1–6, R) and a button box (L4, R4, L5, R5, Reconnect)
- **PS button for the G27 emulation**: the G27 has no PS button, but a Brook adapter logs in with
  Share + Start pressed together. GIMX Cockpit maps one wheel button to both
- Force feedback: device, wheel base range, invert, and gains for steering force, spring, damper and vibration
- Emulated wheels: Logitech G27 (for Brook adapters), Logitech G29 (PS4), Thrustmaster T300RS (PS4)
- Profiles are normal GIMX configuration files: they keep working with the GIMX launcher,
  settings the app does not show are kept, and a `.bak` backup is made before each save

**Log**
- Every GIMX message with a timestamp, filter for the important ones, copy or save to a file

![Profile tab](docs/screenshots/profile.png)

## The improved gimx.exe

The bundled `gimx.exe` is GIMX 8.0 with these changes (details and source in [`gimx/`](gimx/)):

- **Wheel reconnect:** if a wheel or pedal set drops off USB for a moment, GIMX picks it up again.
- **Clear errors:** a lost adapter connection ends GIMX with an error code and a timestamped reason,
  so GIMX Cockpit can restart it.
- **Steering range scaling:** enter the range of your wheel base in the profile (*Wheel base range*).
  Up to that range the car steers 1:1 with your wheel; if a car needs more, the steering is stretched
  so you still reach full lock.
- **Safer adapter connection:** the COM port is set up completely instead of inheriting settings
  that can make a single transmission error stop the connection.
- **Lighter status output:** at most 30 status lines per second instead of up to 250.
- **Reconnects in the log:** when the console or the Brook re-initialises the wheel while GIMX runs,
  the log says so, with a counter.

You can also use GIMX Cockpit with an original GIMX installation (choose its `gimx.exe` under *Settings*);
these features are then not available.

## Requirements

- Windows 10 or 11, 64 bit (.NET Framework 4.8, included in Windows)
- A GIMX adapter with the GIMX firmware for the wheel you emulate, and its USB driver
  (see the [GIMX project](https://github.com/matlo/GIMX))
- For PS5: a wheel adapter such as a Brook Ras1ution, and the G27 emulation

## Getting started

**New to GIMX Cockpit? Follow the [step-by-step setup guide](docs/setup-guide.md)**
(wheel base, rim and pedals, with screenshots). The short version:

1. Unzip the release anywhere, for example `C:\GIMX Cockpit`, and run `GimxCockpit.exe`.
2. **Profile tab:** *New …*, choose the emulated wheel (for a Brook adapter: *Logitech G27*),
   then assign steering, pedals and buttons. Set *Wheel base range* to the range set in your wheel's software.
   Assign the **PS** button and, if you like, **Reconnect** in the button box. *Save*.
3. **Drive tab:** choose the profile and the COM port of the GIMX adapter.

### Startup order (PS5 with a Brook adapter)

Cable once: Brook in a USB port of the PS5 (rear ports are the most reliable), the GIMX adapter's PC end
in the PC and its other end in the Brook. Then each time:

1. Switch on the wheel base and wait until it is ready.
2. Switch on the PS5 (this powers the Brook).
3. In GIMX Cockpit press **Start** and wait for *Running*.
4. Press your **PS** button (Share + Start) to log in at the Brook.
5. Start the game.

If the console loses the wheel while driving: hold **Reconnect** for 1 second, then press **PS**.

## Troubleshooting

| Problem | What to do |
|---------|------------|
| *gimx.exe not found* | Choose it under *Settings*, or keep GIMX Cockpit in the folder of the release zip |
| No COM port / adapter not found | Check the adapter's USB driver, then press the refresh button next to the port |
| The PS button does nothing | Make sure the profile is saved and GIMX was started after saving. Then *Stop* → *Start* and press PS again |
| The game stops reacting, GIMX still *Running* | The Brook lost the console. Hold Reconnect (or *Stop* → *Start*), then press PS |
| Steering too fast or too slow | *Wheel base range* must match the range set in your wheel base's software |
| Message *adjust your wheel range to …* | You are using an original gimx.exe; the improved one scales the steering itself |

## Building from source

The app is plain C# 5 / WinForms on the .NET Framework 4.x.

- **Windows:** run `build.cmd`. It uses the C# compiler that comes with Windows, no Visual Studio needed.
- **Linux/macOS:** run `build.sh` (needs Mono's `mcs`). It also builds the tests:
  `mono build/CoreTests.exe` and `mono build/RunnerTests.exe`.

Copy `build\GimxCockpit.exe` next to `gimx.exe` and the GIMX DLLs (or into your GIMX folder).

The wheel graphics in `assets/` are generated by `tools/wheel_vector.py`
(`python3 tools/wheel_vector.py ps|plain`, then render the SVG to a 1310 px wide PNG, e.g. with `rsvg-convert`).

| Folder | Content |
|--------|---------|
| `src/Core` | GIMX profiles, process runner, output parser, SDL input |
| `src/UI` | Windows Forms user interface |
| `assets`, `icon` | Wheel pictures and app icon |
| `gimx` | Patch and full source of the improved gimx.exe |
| `tests` | Tests and fake GIMX scripts for them |
| `tools` | Generator for the wheel pictures |

## License

GIMX Cockpit is free software under the **GNU General Public License v3.0** (see [`LICENSE`](LICENSE)).
It includes a modified build of GIMX by Mathieu Laurendeau (GPL-3.0). Third-party components and
trademarks: see [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md).

Thanks to Mathieu Laurendeau and the GIMX contributors for GIMX.
