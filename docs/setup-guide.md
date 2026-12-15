# Setup guide: wheel base, rim and pedals

This guide walks you through setting up a PC wheel (wheel base, rim and pedals) with GIMX Cockpit,
from the first start to driving on the console. The examples use a Simucube wheel base with a
Brook adapter on a PS5, but the steps are the same for other wheels.

**Contents**
1. [What you need](#1-what-you-need)
2. [Prepare the hardware](#2-prepare-the-hardware)
3. [Install GIMX Cockpit](#3-install-gimx-cockpit)
4. [Create a profile](#4-create-a-profile)
5. [Steering](#5-steering)
6. [Pedals](#6-pedals)
7. [Force feedback and steering range](#7-force-feedback-and-steering-range)
8. [Buttons, paddles and shifter](#8-buttons-paddles-and-shifter)
9. [Save](#9-save)
10. [Connect and drive](#10-connect-and-drive)
11. [Check in the game](#11-check-in-the-game)
12. [Optional: GT7 telemetry effects](#12-optional-gt7-telemetry-effects)

---

## 1. What you need

- A Windows 10 or 11 PC (64 bit). It stays on while you drive: GIMX runs on it.
- Your wheel: **wheel base**, **rim** and **pedals**, connected to the PC by USB as usual.
- A **GIMX adapter**: the USB adapter that GIMX uses to talk to the console.
  It needs the GIMX firmware that matches the wheel you emulate:

  | Emulated wheel in GIMX Cockpit | Adapter firmware |
  |--------------------------------|------------------|
  | Logitech G27 (for Brook adapter) | `EMUG27.hex` |
  | Logitech G29 (PS4) | `EMUG29PS4.hex` |

  Flashing the firmware is done with the GIMX tools, see the [GIMX project](https://github.com/matlo/GIMX).
  The T300RS emulation is marked as unfinished in GIMX and has no firmware.
- **For PS5:** a wheel adapter that accepts a G27, such as a Brook Ras1ution. A PS5 does not accept
  an emulated G27 or G29 directly.

## 2. Prepare the hardware

1. **Wheel base software** (for example Simucube True Drive): choose the profile you want to use and
   note its **steering range** (for example 540° or 900°). You will enter the same number in GIMX Cockpit.
2. **Pedals:** connect them as usual. Pedals plugged into the wheel base or into a hub often appear in
   Windows as a separate device (for example "SC-Link Hub" or "Pedal Input"). That is fine.
3. **GIMX adapter:** plug its PC end into the PC. Windows shows it as a **COM port**
   (Device Manager → *Ports (COM & LPT)*, for example *COM4*). If it does not show up, install the
   USB driver of the adapter (many adapters use a Silicon Labs CP210x USB-to-serial chip).
4. **Console side:** plug the Brook into a USB port of the PS5 (the rear ports are the most reliable)
   and the console end of the GIMX adapter into the Brook.

## 3. Install GIMX Cockpit

1. Download `GimxCockpit-x.y.z.zip` from the [Releases](../../../releases) page.
2. Unzip it into a folder of your choice, for example `C:\GIMX Cockpit`. Keep all files together.
3. Run `GimxCockpit.exe`.

GIMX Cockpit finds the included `gimx.exe` by itself. Profiles are stored where GIMX keeps them
(`%APPDATA%\gimx\config`), so existing GIMX profiles show up too.

## 4. Create a profile

Open **Settings** in the menu on the left. The framed part at the top is your GIMX profile.

1. Click **New …**, enter a name (for example *Simucube PS5*) and confirm with **OK**.
2. Under **Emulated wheel** choose the wheel GIMX pretends to be.
   For a PS5 with a Brook adapter: **Logitech G27 (for Brook adapter)**.

![A new profile](screenshots/guide-1-new-profile.png)

The new profile already has sensible defaults (for example force feedback on the first device that
supports it). Everything below can be changed later.

## 5. Steering

In the card **Wheel and pedals**, row **Steering**:

1. Click **Assign**. The hint says *"Now turn the wheel clearly …"*.
2. Turn your wheel a good bit to one side. GIMX Cockpit takes the axis that moved and shows it
   below the row (for example *Simucube 3 Pro, axis 1*).
3. **Check the direction:** turn the wheel to the right. The bar must move to the right and the angle
   must go up. If it goes the other way, tick **Invert**.

![Steering and pedals assigned](screenshots/guide-2-steering-pedals.png)

*Steering at 45°, throttle at 70 %, brake at 10 %. In this example the Simucube shows up as "SC-Link Hub"
and the pedals as "Pedal Input". The clutch is not used.*

## 6. Pedals

For each pedal, in the rows **Throttle**, **Brake** and **Clutch** (clutch is optional):

1. Click **Assign**, then press the pedal all the way down (*"Now press the pedal all the way …"*).
   The pedal's axis is shown below the row.
2. Click **Calibrate** and follow the dialog:
   - take your foot off the pedal and click **Next**;
   - press the pedal all the way down two or three times and release it, then click **Done**.

   ![Calibrating a pedal](screenshots/guide-3-calibrate.png)

   The row then says *calibrated*. The bar now goes from 0 % (released) to 100 % (fully pressed).
3. Check: released = 0 %, fully pressed = 100 %. If a pedal works the wrong way round, tick **Invert**
   and calibrate it again.

> Load-cell brakes: calibrate with the force you really use when braking hard, not with all your
> strength, otherwise you never reach 100 % while driving.

## 7. Force feedback and steering range

In the card **Force Feedback**:

![Force feedback](screenshots/guide-4-force-feedback.png)

1. **Device:** choose your **wheel base**. Its name can differ from the product name (the Simucube in
   these screenshots is listed as *SC-Link Hub*). *(no force feedback)* turns force feedback off.
2. **Wheel base range (degrees):** enter the **same number as in your wheel base software**
   (step 2), for example `540`. This is important:
   - up to this range, the car steers **1:1** with your wheel;
   - if a car needs more (for example 900°), the steering is **stretched** so you still reach
     full lock;
   - `0` turns this off (original GIMX behaviour).

   If you change the range in the wheel base software later, change it here too.
3. **Invert force direction:** only tick it if the wheel pulls the wrong way in the game
   (away from the centre instead of back to it).
4. **Steering force**, **Spring**, **Damper**, **Vibration:** how much of each effect from the game
   reaches your wheel. Start with 100 % and lower what feels too strong. With a strong direct drive
   base, lower *Steering force* first. The screenshot shows a setup for a strong direct drive base:
   steering force 35 %, spring and damper off, which many direct drive users prefer.

## 8. Buttons, paddles and shifter

In the card **Buttons** you see the wheel of the emulated console wheel, plus an H-shifter and a button box.

**Assigning** works both ways round:
- click a button in the picture (it gets a yellow ring), then press the button on your wheel; **or**
- press the button on your wheel first, then click the button in the picture.

A blue number next to a button shows which button of your wheel is assigned. A button of your
wheel can only have one job: assigning it again moves it. **Right-click** a button in the picture to
remove its assignment, **Esc** cancels, **Clear all buttons** starts over.

![Assigning the PS button](screenshots/guide-5-buttons.png)

*The PS button was clicked (yellow ring) and waits for a button on the wheel. ✕ lights up because
it is being pressed on the wheel right now. The blue numbers are the assigned wheel buttons.*

What to assign:

| In the picture | What it is |
|----------------|------------|
| **L1 / R1** (paddles behind the wheel) | Shift paddles: down / up in most games |
| **L2 / R2, L3 / R3** | Shoulder and stick buttons |
| **□ △ ○ ✕** | Face buttons (✕ is usually *confirm*) |
| **D-pad** (right, below ✕) | Menus and in-car settings |
| **Share / Options** (bottom) | Share and pause menu |
| **PS** (bottom) | Logs in at the Brook adapter and opens the PS menu. On the G27 emulation this button presses Share + Start together, which is what a Brook expects. **Assign it**, you need it every time |
| **Shifter 1–6, R** | Only if you have an H-shifter |
| **Button box L4, R4, L5, R5** | Extra G27 buttons, used by some games |
| **Button box: Reconnect** | Not sent to the console. Held for 1 second while GIMX runs, it restarts GIMX: handy when the console loses the wheel while driving |
| **Button box: FFB** | Not sent to the console. Switches the Gran Turismo 7 telemetry effects on and off, also while driving (see step 12) |

## 9. Save

Click **Save**. The yellow *● not saved* note disappears. GIMX always uses the **saved** file:
if you start GIMX with unsaved changes, GIMX Cockpit asks whether to save first.

## 10. Connect and drive

Open **Drive** in the menu on the left.

![Drive](screenshots/drive.png)

1. **Profile:** choose your profile.
2. **GIMX adapter:** choose the COM port of the adapter (step 2). The ↻ button scans again.
3. Leave **Restart automatically if it stops** ticked.
4. Start in this order:
   1. switch on the wheel base and wait until it is ready;
   2. switch on the PS5 (this powers the Brook);
   3. click **Start** in GIMX Cockpit and wait until it says **Running**;
   4. press your **PS** button to log in at the Brook;
   5. start the game.

The **Live** card shows *Your wheel* (your real wheel) and *In game* (what the console gets,
including the buttons pressed right now). If the game asks for a different steering range than your
wheel base, the In-game wheel says so (for example *stretched (900° on your 540°)*).

## 11. Check in the game

- **Steering:** turning right steers right; at full lock of your wheel the car's wheels are at full lock.
  If the car steers too quickly or too slowly, the *Wheel base range* does not match the wheel base software.
- **Pedals:** in the game's controller settings or telemetry, full throttle and full brake reach 100 %.
- **Force feedback:** the wheel pulls back to the centre when driving straight, and you feel the road.
  If it pulls away from the centre, tick *Invert force direction*.
- **Buttons:** shift up and down with the paddles; open and close the pause menu.

If the console loses the wheel while driving: hold **Reconnect** for 1 second, then press **PS**.
For other problems see *Troubleshooting* in the [README](../README.md#troubleshooting).

## 12. Optional: GT7 telemetry effects

In Gran Turismo 7, GIMX Cockpit can add extra effects to your wheel: engine vibration, rev limiter,
wheelspin, lock-up, kerbs and bumps, gear shifts and impacts. The **Dashboard** shows GT7's live data.

1. Switch on the PS5. PC and PS5 must be on the same network.
2. *Settings* → *Connection* → **Detect**. The PS5's address is filled in and saved.
3. Open **GT7 FFB** and switch on **Telemetry effects**. In the *Strength* card set **Telemetry effects** low
   (for example 20–35 %), especially with a strong wheel base.
4. With GIMX running, press **Test vibration**: you should feel a gentle hum. Press it again to stop.
5. Drive. Tune the single effects with their sliders; switch everything off with the **FFB** button on your wheel.
6. Is GT7's own force too strong or too weak for a car? Change **GT7 force feedback** in the *Strength* card while
   you drive it: it applies at once, and Gr.1–Gr.4 cars remember it.

![GT7 FFB](screenshots/gt7-ffb.png)

If Windows asks whether GIMX Cockpit may use the network, allow it for private networks. All details:
[What GIMX Cockpit can do](features.md#4-gt7-ffb).
