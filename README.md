# GIMX Cockpit

**A Windows app for [GIMX](https://github.com/matlo/GIMX): start/stop, profile editor and live view in one window,
with an improved `gimx.exe`.** Built for driving a PC wheel (for example a Simucube direct drive base)
on a PS5 through a Brook wheel adapter, but it works with any GIMX wheel setup.
With **Gran Turismo 7 telemetry**: extra effects on your wheel (engine, rev limiter, wheelspin,
lock-up, kerbs and bumps, gear shifts, impacts), and own effect settings for every Gr.1–Gr.4 car.
New in 2.0: a new look with a side menu, a **Dashboard** with lap times and the tyres seen from above,
the **LEDs and display of a Fanatec wheel**, and all settings on one page.

![Dashboard](docs/screenshots/dashboard.png)

> Unofficial project based on GIMX. Not affiliated with the GIMX author, Sony, Logitech, Brook or any wheel maker.

## Download

Get the latest **`GimxCockpit-x.y.z.zip`** from the [Releases](../../releases) page.
It contains everything: GIMX Cockpit, the improved `gimx.exe` and all DLLs. No installation needed.

## Features

A full walk-through of every page and feature: **[What GIMX Cockpit can do](docs/features.md)**.

**Drive**
- Start and stop GIMX with one button; pick the profile and the COM port of the GIMX adapter
- **Automatic restart** if GIMX stops (for example when the adapter connection drops), with a configurable delay
- **Reconnect button on the wheel**: hold it for 1 second and GIMX restarts right away
- Live view: two animated wheels, *Your wheel* (what your wheel does) and *In game*
  (what GIMX sends to the console, including the buttons pressed right now),
  rev LEDs showing how far the wheel is turned, pedals and force feedback
- Session info: steering range the game asks for, running time, automatic restarts, last interruption

**Dashboard**
- Finds the PS5 on your network with one click (*Settings* → *Detect*) and shows what Gran Turismo 7 sends
- Three wheels side by side: your real wheel, what GIMX sends to the console, and the steering wheel in the car
- rpm, gear, speed, shift lights, throttle and brake; the **tyres seen from above** with temperature and slip
- **Lap times:** the running lap and every completed lap with the gap to your best
- The effects right now, and **fuel**: laps left, fuel per lap, enough to the finish or not
- Record the telemetry to CSV

**GT7 FFB**
- **Telemetry effects on your wheel**, on top of the game's force feedback: engine vibration (a smooth
  sine that follows the rpm), rev limiter, wheelspin, lock-up, kerbs and bumps, gear shifts, impacts
- **GT7 force feedback strength per car** (25–150 %): makes the game's own force stronger or weaker, live, no GIMX restart
- One overall strength slider plus a 0–200 % slider for each effect, with a value box (1 % steps with arrows or mouse wheel)
- **Test each effect on its own:** ▶ next to an effect plays it for 3 seconds (*Impact*: one single hit) at its current strength, no driving needed
- **Own settings per car:** every Gr.1–Gr.4 car remembers its effect strengths and its GT7 force feedback strength and loads them when you drive it again;
  pick any car to set it up without driving; optionally, tuning a car changes your standard settings at the same time
- Switch the effects on and off in the app or with the **FFB button on your wheel**, also while driving.
  They pause by themselves in menus
- Safe by design: the added force is capped, fades in and out, and stops by itself if GIMX Cockpit stops sending

**Wheel LEDs**
- A Fanatec steering wheel connected to the PC (e.g. converted with an SRM USB kit) shows GT7's shift lights on its
  rev LEDs, lock-up/wheelspin, fuel, last lap, finish and lap time on its side LEDs, and the gear on its display
- Each effect can be switched off, tested and given its own colours; a live picture shows what the wheel shows (Fanatec wheels only)

**Log**
- Every GIMX message with a timestamp, filter for the important ones, copy or save to a file

**Settings**
- **Your GIMX profile**, framed and saved with *Save*:
  - Create and edit GIMX profiles without the GIMX config editor
  - Assign steering and pedals by moving them; calibrate the pedals (released position and full travel)
  - Assign buttons on a drawn wheel: click a button in the picture, press the button on your wheel (or the other way round).
    Includes the H-shifter (gears 1–6, R) and a button box (L4, R4, L5, R5, Reconnect, FFB)
  - **PS button for the G27 emulation**: the G27 has no PS button, but a Brook adapter logs in with
    Share + Start pressed together. GIMX Cockpit maps one wheel button to both
  - Force feedback: device, wheel base range, invert, and gains for steering force, spring, damper and vibration
  - Emulated wheels: Logitech G27 (for Brook adapters), Logitech G29 (PS4), Thrustmaster T300RS (PS4)
  - Profiles are normal GIMX configuration files: they keep working with the GIMX launcher,
    settings the app does not show are kept, and a `.bak` backup is made before each save
- **Connection:** PS5 address with *Detect*, gimx.exe, profile folder
- **App:** waiting time before restarting GIMX, **update notice** (at start GIMX Cockpit asks GitHub for the latest
  release and shows a link if it is newer; can be switched off)

![GT7 FFB](docs/screenshots/gt7-ffb.png)

![Settings](docs/screenshots/profile.png)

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
- **Telemetry effects:** mixes the GT7 effects from GIMX Cockpit into the force feedback of your wheel;
  the engine vibration plays as a smooth sine effect on the wheel.

You can also use GIMX Cockpit with an original GIMX installation (choose its `gimx.exe` under *Settings*);
these features are then not available.

### Using SimHub or other telemetry apps

GT7 sends its telemetry to port 33740, and **only one program per PC** can receive it. So SimHub (or any other
telemetry app) and GIMX Cockpit cannot both read GT7 on the same PC. If you want both, run SimHub on **another PC**;
a phone or tablet dashboard works too, as each device asks GT7 for the data on its own.

One thing to know: GIMX Cockpit asks GT7 for packet B, which includes the steering angle and the car's motion. If
another device asks for the smaller packet A, GT7 may send that instead; then the in-game wheel, the bump part of
*Kerb / bump* and *Impact* can be missing while that device is connected. All other effects keep working.

## Requirements

- Windows 10 or 11, 64 bit (.NET Framework 4.8, included in Windows)
- A GIMX adapter with the GIMX firmware for the wheel you emulate, and its USB driver
  (see the [GIMX project](https://github.com/matlo/GIMX))
- For PS5: a wheel adapter such as a Brook Ras1ution, and the G27 emulation

## Getting started

**New to GIMX Cockpit? Follow the [step-by-step setup guide](docs/setup-guide.md)**
(wheel base, rim and pedals, with screenshots). The short version:

1. Unzip the release anywhere, for example `C:\GIMX Cockpit`, and run `GimxCockpit.exe`.
2. **Settings:** *New …*, choose the emulated wheel (for a Brook adapter: *Logitech G27*),
   then assign steering, pedals and buttons. Set *Wheel base range* to the range set in your wheel's software.
   Assign the **PS** button and, if you like, **Reconnect** and **FFB** in the button box. *Save*.
3. **Drive:** choose the profile and the COM port of the GIMX adapter.
4. **GT7 telemetry (optional):** switch on the PS5, *Settings* → **Detect**, then under *GT7 FFB*
   switch on *Telemetry effects*. Start with a low *Telemetry effects* strength.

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
| *Detect* finds no PS5 | Switch the PS5 on (a menu is enough), check that PC and PS5 are on the same network, or type the PS5's IP (PS5: *Settings → Network → Connection Status*) |
| GT7 Telemetry shows no data | Allow GIMX Cockpit through the Windows firewall (incoming UDP, port 33740). Close other telemetry apps on this PC (SimHub …): only one program per PC can receive the GT7 data. Run them on another PC instead |
| No telemetry effects on the wheel | GIMX must be running with the improved gimx.exe, *Enrich FFB* must be ON and the car's engine running. Try *Test vibration* or ▶ next to an effect |
| Telemetry effects too strong | Lower *Strength* or single effects; a high torque setting on the wheel base makes them stronger too |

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
| `src/Core` | GIMX profiles, process runner, output parser, SDL input, GT7 telemetry and effects |
| `src/UI` | Windows Forms user interface |
| `assets`, `icon` | Wheel pictures and app icon |
| `gimx` | Patch and full source of the improved gimx.exe |
| `docs` | Setup guide, feature walk-through and screenshots |
| `tests` | Tests, fake GIMX and fake PS5 scripts, screenshot programs |
| `tools` | Generator for the wheel pictures |

## License

GIMX Cockpit is free software under the **GNU General Public License v3.0** (see [`LICENSE`](LICENSE)).
It includes a modified build of GIMX by Mathieu Laurendeau (GPL-3.0). Third-party components and
trademarks: see [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md).

Thanks to Mathieu Laurendeau and the GIMX contributors for GIMX.
