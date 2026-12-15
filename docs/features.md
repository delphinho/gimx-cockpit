# What GIMX Cockpit can do

GIMX Cockpit is a Windows app that runs [GIMX](https://github.com/matlo/GIMX) for you. It lets you drive
on a console with a PC wheel, for example a Simucube direct drive base on a PS5 through a Brook
adapter. This page walks through every page of the app and every feature. For a first setup, follow the
[setup guide](setup-guide.md).

**Contents**
1. [Overview](#1-overview)
2. [Drive](#2-drive)
3. [Dashboard](#3-dashboard)
4. [GT7 FFB](#4-gt7-ffb)
5. [Wheel LEDs](#5-wheel-leds)
6. [Settings](#6-settings)
7. [Log](#7-log)
8. [Buttons on your wheel](#8-buttons-on-your-wheel)
9. [The improved gimx.exe](#9-the-improved-gimxexe)
10. [Safety and privacy](#10-safety-and-privacy)
11. [Limits](#11-limits)

---

## 1. Overview

The menu on the left leads to the pages. Below it you always see whether **GIMX** runs, whether **GT7** sends
data, and whether a Fanatec **wheel** for the LEDs is found. **Start GIMX / Stop GIMX** is at the top right on
every page.

| Page | What it is for |
|------|----------------|
| **Drive** | Start and stop GIMX, watch your wheel, the pedals and the force feedback live |
| **Dashboard** | Gran Turismo 7 live: the three wheels, rpm, gear, speed, the tyres from above, lap times, effects and fuel |
| **GT7 FFB** | The extra force-feedback effects from GT7's telemetry: on/off, strengths, own settings per racing car |
| **Wheel LEDs** | Shift lights, side LEDs and the gear display of a Fanatec wheel on this PC |
| **Settings** | Your GIMX profile (wheel, pedals, buttons, force feedback), the PS5 address, gimx.exe and the app |
| **Log** | Every message from GIMX, with filter, copy and save |

Everything comes in one zip with the improved `gimx.exe` and all DLLs. There is nothing to install:
unzip it and run `GimxCockpit.exe`.

## 2. Drive

![Drive](screenshots/drive.png)

**Connection**
- **Profile:** the GIMX profile to use.
- **GIMX adapter:** the COM port of your GIMX adapter. ↻ scans for ports again.
- **Restart automatically if it stops:** if GIMX ends, for example because the adapter connection
  dropped, GIMX Cockpit starts it again after a short delay (*Waiting time before restarting GIMX* under *Settings*, 3 seconds by default).
- **Show force feedback:** shows the force from the game as a bar.
- **Start GIMX / Stop GIMX** (top right) starts and stops GIMX. The menu on the left shows *Stopped*,
  *Starting …*, *Running*, *Stopping …* or *Restarting* next to *GIMX*.

**Session**
- **Steering range in game:** the range the game asks for (it changes with the car, e.g. 900° or 540°).
- **Running time**, **Automatic restarts** and **Last interruption** (time and reason).

**Live**
- **Your wheel:** what your real wheel does, in degrees.
- **In game:** what GIMX sends to the console, with the buttons pressed right now lit up. If the game
  asks for more range than your wheel base has, it says so, for example *stretched (900° on your 540°)*.
- **Throttle**, **Brake**, **Clutch** and **Force feedback** as bars.

**Important messages** lists the GIMX messages that matter (connection lost, wheel re-initialised,
steering range changed …). The full list is under *Log*.

## 3. Dashboard

![Dashboard](screenshots/dashboard.png)

Gran Turismo 7 can send live data (speed, rpm, gear, pedals, tyres, suspension, steering angle …) over
the home network. The Dashboard shows it; nothing is set here.

### 3.1 Connect to the PS5

1. Switch on the PS5 (a menu is fine). PC and PS5 must be on the same network.
2. *Settings* → *Connection* → **Detect**. GIMX Cockpit asks the network for PlayStation consoles and fills in the
   address. It is saved; press *Detect* again only if the address changes (or type it in yourself).
3. Open the *Dashboard* and drive. The line at the bottom shows *GT7 connected to … · 60 packets/s*.

GIMX Cockpit asks GT7 for its data (a one-byte UDP packet to port 33739, repeated about every 2 seconds) and receives it on
port **33740**. If Windows asks whether to allow GIMX Cockpit on the network, allow it for private networks.

### 3.2 What it shows

- **rpm, gear and speed**, the **shift lights** (as on a Fanatec wheel, see [Wheel LEDs](#5-wheel-leds)),
  **throttle** and **brake**.
- **Steering: three wheels.** *Your wheel* (the wheel base), *Sent to the PS5* (what GIMX sends to the console,
  with the buttons pressed right now lit up) and *In GT7* (the steering wheel in the car, as GT7 reports it).
  If all three agree, the whole chain from your hands to the car works as it should.
- **Lap times:** the running time of the current lap, then every completed lap with the gap to your best lap:
  green = best lap, yellow = close (within the *close* time of the lap-time LEDs, 0.5 s by default), red = slower.
  GT7 sends only the last and the best lap time, so GIMX Cockpit measures the running lap itself (without time in pause).
- **Tyres, seen from above:** each tyre at its place, coloured by temperature (blue cold, green around 80 °C,
  yellow around 100 °C, red 120 °C and more), with the °C and its **slip** next to it: 1.00 means the tyre rolls
  freely, above 1 it spins (accelerating), below 1 it locks (braking).
- **Effects right now:** how strong each force-feedback effect is at this moment. *Adjust the strengths* leads to
  *GT7 FFB*.
- **Fuel:** what is in the tank, the laps it lasts (after the first full lap), the fuel per lap, and whether it
  is enough to the finish.
- **Record CSV** writes the telemetry and the computed effects to a CSV file in the `recordings` folder next to
  `GimxCockpit.exe`. It is meant for tuning the effects.

GT7 sends no damage, no tyre compound and no tyre wear, so the Dashboard can't show those.

## 4. GT7 FFB

![GT7 FFB](screenshots/gt7-ffb.png)

GIMX Cockpit can turn GT7's telemetry into **extra effects on your wheel**: you feel the engine, the rev
limiter, wheelspin, locking wheels, kerbs and bumps, gear shifts and impacts on top of the force feedback
the game sends. It can also make **GT7's own force feedback** stronger or weaker for each car.
GT7 must send its data (see [3.1](#31-connect-to-the-ps5)).

### 4.0 GT7 force feedback strength

The **Strength** card has a slider **GT7 force feedback** (25–150 %, default 100 %, marked on the slider). It scales the
force GT7 itself sends, for example to calm down a car that is too heavy, or to give a light one more weight.

- It works **live** while GIMX runs: no restart, and whether the telemetry effects are on or off. The card shows the
  strength GIMX uses right now.
- Like the effect strengths it is kept **per car** for Gr.1–Gr.4 cars (see [4.2](#42-own-settings-for-every-racing-car));
  road cars use the standard value. When you change cars, the new strength is reached smoothly within a second.
- During menus, pauses and loading the strength of the car you drove last stays.
- **Above 100 %** the strongest forces can't get stronger than your wheel base allows: they are cut off and details are
  lost there. Below 100 % nothing is lost.
- It changes the steering force (constant force); spring and damper effects stay as the game sends them.
- If GIMX Cockpit stops sending (closed or crashed while GIMX runs), GIMX goes back to 100 % within a second or two.
- It needs the improved `gimx.exe` of GIMX Cockpit 2.1 or newer.

### 4.1 The effects

Switch them on with **Telemetry effects** at the top of the page. They work in the background on every page while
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
- **Telemetry effects** in the *Strength* card (0–100 %, default 35 %) sets all effects at once.
- Each effect has its own slider from **0 to 200 %** (default 100 %, marked on the slider). The thin bar under its name shows how strong it is right now. Turn down what you do not like,
  0 % switches an effect off.
- Every slider has a value box next to it: type a value and press Enter. In the box or on a clicked slider the
  arrow keys and the mouse wheel change the value by 1 %, with Shift by 10 %.
- Your wheel base's own strength setting scales the effects too: with a strong base at a high
  torque setting, start with a low *Strength*.

**On and off**
- The **Telemetry effects** switch, or the **FFB** button on your wheel (assign it in the button box under
  *Settings* › *Buttons*). The FFB button works while you drive.
- The effects **pause by themselves** in menus and whenever the engine is not running. They play while
  you drive and in replays.
- **▶ next to each effect** plays that effect on its own for 3 seconds (*Impact*: one single hit, exactly as
  while driving), at the strength it has now (the car's or the standard one), so you can feel and tune it without driving. Press ■ to stop early. GIMX must be running.
- **Test vibration** plays a gentle fixed vibration at the chosen strength, so you can check the effects
  reach your wheel without starting GT7. It stops when you leave the page.

### 4.2 Own settings for every racing car

![Settings for](screenshots/car-settings.png)

GT7 tells which car you drive. The card **Settings for** shows it with its group. For **Gr.1, Gr.2, Gr.3 and Gr.4
cars** the strengths are kept per car:

- Move a *Strength* slider (GT7 force feedback or telemetry effects) or any effect slider while driving such a car: the car gets its own settings, saved at once.
  The card says *Own settings*, and values that differ from your standard settings are blue.
- The next time you drive that car, its settings are loaded by themselves.
- The list at the top of the card picks what the sliders show and change: the standard settings or any
  Gr.1–Gr.4 car (✓ = has its own settings), also while GT7 isn't running. A car you start driving is picked by itself.
- **Reset to standard** forgets the car's own settings. The list *Cars with their own settings* shows every car
  that has some; **Show** picks one, ✕ removes one.
- Road cars and all other cars use your **standard settings**; moving a slider there changes the standard ones.
- Switch off *Remember settings per car (Gr.1–Gr.4)* to use the standard settings for every car.
- Switch on *Also change my standard settings* to change your standard settings too while you tune a racing car:
  a slider move then goes into this car's settings and into the standard ones.

The car names and groups come from the [gt7info](https://github.com/ddm999/gt7info) car list that is built into the
app. A car GT7 added after that list is shown as *Car #number* and uses the standard settings.

## 5. Wheel LEDs

![Wheel LEDs](screenshots/wheel-leds.png)

With a Fanatec steering wheel connected to the PC over USB (for example converted with an SRM kit), GIMX Cockpit
drives the wheel's LEDs and display from the GT7 telemetry. Only Fanatec wheels are supported. Every effect can be
switched on or off, has its own colours (click a colour field to choose another one) and a ▶ button that shows it on the wheel for a
few seconds. **Default colours** puts all colours back. The picture on the left shows live what the wheel shows, also without a wheel.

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

## 6. Settings

![Settings: the GIMX profile](screenshots/profile.png)

### 6.1 GIMX profile

The framed part at the top is your **GIMX profile**. Everything in it is saved in the profile's file with **Save**.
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

### 6.2 Connection and app

![Settings: connection and app](screenshots/settings.png)

These are saved at once.

- **GIMX program (gimx.exe):** normally the improved `gimx.exe` from the zip, found automatically. You can
  point GIMX Cockpit to an original GIMX installation; then the features of the improved gimx.exe
  (steering range scaling, wheel reconnect, telemetry effects) are not available.
- **Folder with the GIMX profiles:** where GIMX keeps its profiles (`%APPDATA%\gimx\config`).
- **Waiting time before restarting GIMX:** 1–60 seconds. If GIMX stops by itself while you drive (for example
  because the adapter's USB connection dropped), GIMX Cockpit starts it again after this time, as long as
  *Restart automatically* is on (*Drive*). After more than 5 restarts in a minute it waits longer.
- **Updates:** *Check GitHub for a new version of GIMX Cockpit at start* (on by default). If a newer release
  exists, a link to it appears at the top of the window. Only the question for the latest release is sent
  (GitHub sees your IP address, as with any website); switch it off to never ask.
- **PlayStation 5 IP address** with **Detect** (see [3.1](#31-connect-to-the-ps5)). Only needed for the
  GT7 pages.

Settings are stored in a plain text file, `%APPDATA%\GimxCockpit\settings.txt`.

## 7. Log

Every GIMX message with a timestamp. *Important only* filters out the routine lines; you can copy the log or
save it to a file. When something goes wrong, this is the first place to look.

## 8. Buttons on your wheel

| Button (button box) | What it does | Sent to the console? |
|---------------------|--------------|----------------------|
| **PS** | Share + Start together: logs in at the Brook adapter, opens the PS menu | Yes |
| **Reconnect** | Hold for 1 second while GIMX runs: restarts GIMX right away (for when the console lost the wheel). Then press PS | No |
| **FFB** | Press to switch the telemetry effects on or off, also while driving | No |

## 9. The improved gimx.exe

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
- **GT7 force feedback per car:** scales the force GT7 sends by the strength GIMX Cockpit asks for, live and smoothly.

## 10. Safety and privacy

- **Bounded force:** the telemetry effects add at most about 15 % of full force on top of the game's force,
  fade in and out over 0.2 seconds, and fade out by themselves within a quarter of a second if GIMX Cockpit
  stops sending (closed, crashed, switched off). With the effects off and *GT7 force feedback* at 100 %, the force
  from the game reaches the wheel unchanged.
- **GT7 force feedback strength:** limited to 25–150 %, changes at most 100 % per second, never beyond full force,
  and goes back to 100 % by itself when GIMX Cockpit stops sending.
- **Update check:** the only other connection GIMX Cockpit makes is the update check to github.com, which you
  can switch off in *Settings*.
- **Reading only:** GIMX Cockpit only reads the telemetry GT7 broadcasts on your network. It does not sign in
  to the console, does not change anything on it and sends nothing to it except the request for the data.
  The effects only go to your own wheel.
- **Your files:** profiles are backed up (`.bak`) before each save.

## 11. Limits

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
