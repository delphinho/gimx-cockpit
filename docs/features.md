# What GIMX Cockpit can do

GIMX Cockpit is a Windows app that runs [GIMX](https://github.com/matlo/GIMX) for you. It lets you drive
on a console with a PC wheel, for example a Simucube direct drive base on a PS5 through a Brook
adapter. This page walks through every tab and every feature. For a first setup, follow the
[setup guide](setup-guide.md).

**Contents**
1. [Overview](#1-overview)
2. [Drive tab](#2-drive-tab)
3. [Profile tab](#3-profile-tab)
4. [GT7 Telemetry tab](#4-gt7-telemetry-tab)
5. [Log tab](#5-log-tab)
6. [Settings tab](#6-settings-tab)
7. [Buttons on your wheel](#7-buttons-on-your-wheel)
8. [The improved gimx.exe](#8-the-improved-gimxexe)
9. [Safety and privacy](#9-safety-and-privacy)
10. [Limits](#10-limits)

---

## 1. Overview

| Tab | What it is for |
|-----|----------------|
| **Drive** | Start and stop GIMX, watch your wheel, the pedals and the force feedback live |
| **Profile** | Set up your wheel, pedals, buttons and force feedback |
| **GT7 Telemetry** | Read Gran Turismo 7 data and add extra effects to the steering force |
| **Log** | Every message from GIMX, with filter, copy and save |
| **Settings** | gimx.exe, profile folder, restart delay, PS5 address |

Everything comes in one zip with the improved `gimx.exe` and all DLLs. There is nothing to install:
unzip it and run `GimxCockpit.exe`.

## 2. Drive tab

![Drive tab](screenshots/drive.png)

**Connection**
- **Profile:** the GIMX profile to use.
- **GIMX adapter:** the COM port of your GIMX adapter. ↻ scans for ports again.
- **Restart automatically if it stops:** if GIMX ends, for example because the adapter connection
  dropped, GIMX Cockpit starts it again after a short delay (set under *Settings*, 3 seconds by default).
- **Show force feedback:** shows the force from the game as a bar.
- **Start / Stop** (top right) starts and stops GIMX. The badge next to the title shows *Stopped*,
  *Starting …*, *Running*, *Stopping …* or *Interrupted – restarting*.

**Session**
- **Steering range in game:** the range the game asks for (it changes with the car, e.g. 900° or 540°).
- **Running time**, **Automatic restarts** and **Last interruption** (time and reason).

**Live**
- **Your wheel:** what your real wheel does, in degrees.
- **In game:** what GIMX sends to the console, with the buttons pressed right now lit up. If the game
  asks for more range than your wheel base has, it says so, for example *stretched (900° on your 540°)*.
- **Throttle**, **Brake**, **Clutch** and **Force feedback** as bars.

**Important messages** lists the GIMX messages that matter (connection lost, wheel re-initialised,
steering range changed …). The full list is in the *Log* tab.

## 3. Profile tab

![Profile tab](screenshots/profile.png)

Profiles are normal GIMX configuration files. They keep working with the GIMX launcher, settings
GIMX Cockpit does not show are kept, and a `.bak` backup is made before each save.

- **New … / Save / Save as …** and **Emulated wheel:** Logitech G27 (for Brook adapters, also on PS5),
  Logitech G29 (PS4) or Thrustmaster T300RS (PS4).
- **Wheel and pedals:** *Assign* and then move the steering wheel or press a pedal. Pedals can be
  **calibrated** (released position and full travel), steering can be inverted. The live value shows next to each axis.
- **Buttons:** click a button in the picture and press the button on your wheel, or the other way round.
  Blue numbers show which wheel button is assigned. Right-click removes an assignment.
  Next to the wheel are the **H-shifter** (1–6, R) and the **button box** (L4, R4, L5, R5, **Reconnect**, **FFB**).
  Buttons can only be assigned while GIMX is stopped.
- **PS button on the G27:** the G27 has no PS button, but a Brook adapter logs in with Share + Start
  pressed together. GIMX Cockpit puts both on the wheel button you assign to *PS*.
- **Force Feedback:** the device that gets the force, the **wheel base range** (the same value as in your
  wheel base software), *Invert force direction*, and the gains for **steering force**, **spring**,
  **damper** and **vibration**.

**Wheel base range** is what makes the steering 1:1: up to that range the car steers exactly as
far as your wheel; if a car needs more, the steering is stretched so that you still reach full lock.

## 4. GT7 Telemetry tab

![GT7 Telemetry tab](screenshots/telemetry.png)

Gran Turismo 7 can send live data (speed, rpm, gear, pedals, tyres, suspension, steering angle …) over
the home network. GIMX Cockpit reads it, shows it, and can turn it into **extra effects on your wheel**:
you feel the engine, the rev limiter, wheelspin, locking wheels, kerbs and bumps, and gear shifts on top
of the force feedback the game sends.

### 4.1 Connect to the PS5

1. Switch on the PS5 (a menu is fine). PC and PS5 must be on the same network.
2. *Settings* → **Detect**. GIMX Cockpit asks the network for PlayStation consoles and fills in the
   address. It is saved; press *Detect* again only if the address changes (or type it in yourself).
3. Open the *GT7 Telemetry* tab and drive. The status line shows *GT7 connected to … (60 packets/s)*.

GIMX Cockpit asks GT7 for its data (a one-byte UDP packet to port 33739, repeated about every 2 seconds) and receives it on
port **33740**. If Windows asks whether to allow GIMX Cockpit on the network, allow it for private networks.

### 4.2 What the tab shows

- **Three wheels:**
  - *Real wheel*: your wheel base,
  - *To console (GIMX)*: what GIMX sends to the console,
  - *In-game (GT7)*: the steering wheel in the car, as GT7 reports it.

  If all three agree, the whole chain from your hands to the car works as it should.
- **rpm, gear, speed**, **throttle** and **brake**.
- **Slip** of each wheel: 1.00 means the tyre rolls freely. Above 1 it spins (accelerating), below 1 it locks (braking).
- **Tyre temperatures**, coloured blue (cold), green (around 80 °C), amber (around 100 °C) and red (120 °C and more).
- **Effect preview:** how strong each effect is right now. Each effect has its own slider (see below).

### 4.3 Telemetry effects on your wheel

Switch them on with **Enrich FFB with telemetry: ON**. They work in the background on every tab while
GIMX runs.

| Effect | When you feel it | How it feels |
|--------|------------------|--------------|
| **Engine vibration** | Whenever the engine runs; stronger with throttle and rpm | A smooth hum whose pitch follows the rpm |
| **Rev limit** | When the rpm reach the shift lights / limiter | A fast buzz that grows towards the limiter |
| **Wheelspin** | When the driven wheels spin under throttle | A coarse rumble |
| **Lock-up** | When a wheel locks under braking (ordinary braking does not count) | A slow, heavy shudder |
| **Kerb / bump** | Kerbs, bumps, crests and landings (from the suspension and the vertical acceleration of the car) | Short jolts |
| **Shift** | On each gear change | A short kick |
| **Impact** | When you hit a wall or another car (a sudden jump of the car's horizontal acceleration) | A hard jolt that dies away within half a second |

**Strength**
- **Strength** (top, 0–100 %, default 35 %) sets all effects at once.
- Each effect has its own slider from **0 to 200 %** (default 100 %). Turn down what you do not like,
  0 % switches an effect off.
- Your wheel base's own strength setting scales the effects too: with a strong base at a high
  torque setting, start with a low *Strength*.

**On and off**
- The **ON/OFF** button in the tab, or the **FFB** button on your wheel (assign it in the button box of
  the *Profile* tab). The FFB button works while you drive.
- The effects **pause by themselves** in menus and whenever the engine is not running. They play while
  you drive and in replays.
- **▶ next to each effect** plays that effect on its own for 3 seconds (*Impact*: one single hit, exactly as
  while driving), at the strength it has now (the car's or the standard one), so you can feel and tune it without driving. Press ■ to stop early. GIMX must be running.
- **Test vibration** plays a gentle fixed vibration at the chosen strength, so you can check the effects
  reach your wheel without starting GT7. It stops when you leave the tab.

### 4.4 Own settings for every racing car

![The Car card](screenshots/car-settings.png)

GT7 tells which car you drive. The **Car** card shows its name and group. For **Gr.1, Gr.2, Gr.3 and Gr.4
cars** the strengths are kept per car:

- Move *Strength* or any effect slider while driving such a car: the car gets its own settings, saved at once.
  The card says *Own settings for this car loaded*, and values that differ from your standard settings are blue.
- The next time you drive that car, its settings are loaded by themselves.
- **Reset to standard** forgets the car's own settings. The list *Cars with their own settings* shows every car
  that has some; ✕ removes one.
- Road cars and all other cars use your **standard settings**; moving a slider there changes the standard ones.
- Untick *Remember settings per car (Gr.1–Gr.4)* to use the standard settings for every car.
- Tick *Also change my standard settings* to change your standard settings too while you tune a racing car:
  a slider move then goes into this car's settings and into the standard ones.

The car names and groups come from the [gt7info](https://github.com/ddm999/gt7info) car list that is built into the
app. A car GT7 added after that list is shown as *Car #number* and uses the standard settings.

### 4.5 LEDs and display of a Fanatec wheel

With a Fanatec steering wheel connected to the PC over USB (for example converted with an SRM kit), GIMX Cockpit
drives the wheel's LEDs and display from the GT7 telemetry. Only Fanatec wheels are supported. Every effect can be
switched on or off, has its own colours (click a colour field to choose another one) and a ▶ button that shows it on the wheel for a
few seconds. **Default colours** puts all colours back.

| Effect | LEDs | What it shows |
|---|---|---|
| **Shift lights** | 9 top LEDs | The LEDs fill up (3 yellow, 3 red, 3 blue) towards the rpm where GT7 flashes its own shift light, and from there on all blink blue. They start at 70 % of that rpm (adjustable) |
| **Lock-up** | 3 left and 3 right | A locking wheel: 1 to 3 LEDs on each side from the bottom up, by how much it locks |
| **Wheelspin** | 3 left and 3 right | The same for wheelspin; when both happen at once, the stronger one shows |
| **Fuel** | bottom left and right | Yellow when the fuel lasts for less than 3 laps, red for less than 2; nothing if it lasts to the finish |
| **Last lap** | all 6 side LEDs | White for 3 s when the last lap of a race begins |
| **Finish** | all 6 side LEDs | A white checkered pattern for 5 s at the end of the race |
| **Gear** | display | The gear (R, N, 1-8) on the wheel's display; blank in menus |
| **Lap time** | all 6 side LEDs | For 2 s after each lap: green = best lap, yellow = at most 0.5 s slower (adjustable), red = slower |

- When several effects want the same LEDs, the finish comes first, then lock-up or wheelspin, then lap time and last lap,
  then fuel. Lock-up and wheelspin stay dark below about 10 km/h.
- The fuel use per lap is measured over the last three laps; before the first full lap the warning goes by the tank
  level (yellow below 10 %, red below 5 %). A lap with a pit stop doesn't count. Without fuel use there is no warning.
- GT7 sends only the last and the best lap time, so the lap-time light comes at the line, not during the lap. Whether
  GT7 counts invalid laps in the best lap is not known.
- GT7 sends no race flags and no start lights, so the side LEDs can't show those.
- **Which LED is which?** lights the six side LEDs one after another.
- The gear uses Fanatec's command for the 3-character display (also shown by wheels with an OLED). Its ▶ test shows
  "123", then the gears.
- With all effects off, GIMX Cockpit leaves the LEDs alone (for the Fanatec App, for example). Close the Fanatec App
  while driving: it controls the same LEDs.
- GIMX Cockpit looks for the wheel every few seconds, so it can be plugged in at any time. The PS5 and GIMX are not
  involved: the LEDs are driven from the GT7 telemetry on the PC.
- It uses the LED and display commands of Fanatec wheels and was tested on a ClubSport Steering Wheel Formula V2 /
  Podium F1 rim with an SRM USB kit (firmware 7.x): rev LEDs, side LEDs and the gear on its OLED.

**Record CSV** writes the telemetry and the computed effects of a lap to a CSV file in the `recordings`
folder next to `GimxCockpit.exe`. It is meant for tuning the effects.

## 5. Log tab

Every GIMX message with a timestamp. *Important only* filters out the routine lines; you can copy the log or
save it to a file. When something goes wrong, this is the first place to look.

## 6. Settings tab

![Settings tab](screenshots/settings.png)

- **GIMX program (gimx.exe):** normally the improved `gimx.exe` from the zip, found automatically. You can
  point GIMX Cockpit to an original GIMX installation; then the features of the improved gimx.exe
  (steering range scaling, wheel reconnect, telemetry effects) are not available.
- **Folder with the GIMX profiles:** where GIMX keeps its profiles (`%APPDATA%\gimx\config`).
- **Delay before an automatic restart:** 1–60 seconds.
- **Updates:** *Check GitHub for a new version of GIMX Cockpit at start* (on by default). If a newer release
  exists, a link to it appears at the top of the window. Only the question for the latest release is sent
  (GitHub sees your IP address, as with any website); untick it to never ask.
- **PlayStation 5 IP address** with **Detect** (see [4.1](#41-connect-to-the-ps5)). Only needed for the
  *GT7 Telemetry* tab.

Settings are stored in a plain text file, `%APPDATA%\GimxCockpit\settings.txt`.

## 7. Buttons on your wheel

| Button (button box) | What it does | Sent to the console? |
|---------------------|--------------|----------------------|
| **PS** | Share + Start together: logs in at the Brook adapter, opens the PS menu | Yes |
| **Reconnect** | Hold for 1 second while GIMX runs: restarts GIMX right away (for when the console lost the wheel). Then press PS | No |
| **FFB** | Press to switch the telemetry effects on or off, also while driving | No |

## 8. The improved gimx.exe

The bundled `gimx.exe` is GIMX 8.0 with these changes (source and details in [`gimx/`](../gimx/)):

- **Wheel reconnect:** if a wheel or pedal set drops off USB for a moment, GIMX picks it up again.
- **Clear errors:** a lost adapter connection ends GIMX with an error code and a timestamped reason, so
  GIMX Cockpit can restart it.
- **Steering range scaling:** 1:1 steering up to your wheel base range, stretched beyond it.
- **Safer adapter connection:** the COM port is set up completely.
- **Lighter status output:** at most 30 status lines per second.
- **Reconnects in the log:** when the console or the Brook re-initialises the wheel, the log says so.
- **Telemetry effects:** receives the effect values from GIMX Cockpit and mixes them into the force feedback
  of your wheel; the engine vibration plays as a smooth sine effect on the wheel.

## 9. Safety and privacy

- **Bounded force:** the telemetry effects add at most about 15 % of full force on top of the game's force,
  fade in and out over 0.2 seconds, and fade out by themselves within a quarter of a second if GIMX Cockpit
  stops sending (closed, crashed, switched off). With the effects off, the force from the game reaches the
  wheel unchanged.
- **Update check:** the only other connection GIMX Cockpit makes is the update check to github.com, which you
  can switch off in *Settings*.
- **Reading only:** GIMX Cockpit only reads the telemetry GT7 broadcasts on your network. It does not sign in
  to the console, does not change anything on it and sends nothing to it except the request for the data.
  The effects only go to your own wheel.
- **Your files:** profiles are backed up (`.bak`) before each save.

## 10. Limits

- The telemetry features are for **Gran Turismo 7** only.
- The telemetry effects need the **improved gimx.exe** and a wheel that GIMX drives through its generic
  force feedback output (for example a Simucube). They have been tested with a Simucube 3 Pro.
- *Kerb / bump* reads the suspension, so it can also react when the whole car shakes. At the rev limiter it is
  turned down by itself; a kerb hit right at the limiter is felt more weakly.
- GT7 does not report the surface (tarmac, grass, gravel), so there are no surface effects.
- **Only one program per PC** can receive GT7's telemetry. To use SimHub or another telemetry app as well, run it
  on another PC (or use a phone or tablet dashboard). If that device asks GT7 for the smaller packet A, the in-game
  wheel, the bump part of *Kerb / bump* and *Impact* can be missing while it is connected.
- *Impact* reacts to sudden jumps of the car's acceleration above anything normal driving shows (hard braking
  and kerbs stayed well below it in test laps). Turn its slider down if contact-heavy races feel too busy.
