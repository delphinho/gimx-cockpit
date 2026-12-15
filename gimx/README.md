# The improved gimx.exe

GIMX Cockpit ships with a modified build of [GIMX](https://github.com/matlo/GIMX) 8.0
(`gimx.exe`, `libgimxinput.dll` and `libgimxserial.dll`). This folder holds everything needed to rebuild them,
as required by the GPL-3.0:

| Path | What it is |
|------|------------|
| `gimx-cockpit.patch` | All changes, as a patch against the GIMX tag `v8.0` |
| `source/` | The complete GIMX 8.0 source with the patch applied. Changed files carry a "Modified for GIMX Cockpit" note in their header, new files a "Written for GIMX Cockpit" note |

GIMX is written by Mathieu Laurendeau and licensed under the GPL-3.0. This is an unofficial
modification, not supported by the GIMX author.

## What was changed

**Wheel reconnect (`shared/gimxinput/src/sdl/sdlinput.c`)**
If the wheel, pedals or another input device drop off USB for a moment, GIMX now picks them up
again when they come back (SDL hotplug), instead of carrying on without them.

**Clear errors when the adapter connection is lost (`core/mainloop.c`, `core/controller.c`)**
A read or write error on the adapter's serial port now ends GIMX with an error exit code and a
timestamped message saying what happened. GIMX Cockpit uses this to restart GIMX automatically.

**Steering range scaling (`core/controller.c`, `core/config_reader.c`, `core/args.c`, ...)**
Games set the steering range of the emulated wheel (for example 900° or 540° depending on the car).
With the physical range of your wheel base given in the profile

```xml
<force_feedback wheel_range="540"> ... </force_feedback>
```

(or `--wheel-range 540` on the command line), GIMX scales the steering so that:

- up to the range of your wheel base, the car steers **1:1** with your wheel;
- if the car needs more than your wheel base turns, the steering is **stretched** so that full lock
  of your wheel base is full lock in the game (like a fixed range on a Fanatec base).

`wheel_range="0"` or no attribute keeps the original GIMX behaviour. The GIMX config editor
(`shared/gimxconfigeditor`) reads and writes the new attribute too.

**Safe serial port settings (`shared/gimxserial/src/windows/gserial.c`)**
GIMX used to keep whatever settings another program had left on the adapter's COM port and only
set the baud rate. Now flow control, character replacement and "abort on error" are switched off
explicitly (with "abort on error", a single transmission error stops all reads and writes), a pending
error state is cleared and stale bytes are dropped when the port is opened. DTR and RTS keep their level.

**Status output at most 30 times per second (`core/controller.c`)**
With `--status`, GIMX printed a line every refresh period (up to 250 per second). It now prints at
most every 1/30 s; the next line always shows the latest state, so nothing is lost. This saves CPU
and keeps the main loop from waiting when the program reading the output is slow.

**Console (re)initialisation in the log (`core/haptic/source/haptic_source_lg.c`)**
When the console, or a wheel adapter such as a Brook, initialises the emulated Logitech wheel, it sends
a fixed sequence (stop all forces, centering spring, extended command 0x04, wheel range). GIMX now logs
*"the console initialised the wheel"*, and a warning with a counter when it happens again while
running, which is what a reconnect of the wheel adapter looks like. Repeats within 5 seconds count once.

**Telemetry effects (`core/tele_fx.c`, `core/tele_fx.h`, `core/haptic/sink/haptic_sink_os.c`)**
GIMX Cockpit can read the telemetry that Gran Turismo 7 sends over the network and add extra effects
to the steering force: engine vibration, rev limiter, wheelspin, lock-up, kerbs/bumps and gear shifts.
GIMX Cockpit works out how strong each effect should be and sends the values to `127.0.0.1:29810`
(UDP, about 100 packets per second, a fixed 40-byte layout described in `tele_fx.c`; the 36-byte packets of
GIMX Cockpit before 2.1 are still accepted). The new
`tele_fx` module receives them and the OS haptic sink (the one GIMX uses for wheels it has no
special driver for, such as a Simucube) mixes them into the force GT7 sends:

- the engine vibration plays as a hardware **sine** effect on the wheel, so it is smooth even though
  GIMX only updates the force about 89 times per second;
- the short effects (rev limiter, wheelspin, lock-up, kerb/bump, shift) are added to the constant force;
- the added force is capped at 5000 of 32767, fades in and out over 0.2 s, and fades out by itself
  if no packet arrives for 250 ms (for example when GIMX Cockpit is closed or the effects are switched off);
- with no effect active, the sink behaves exactly as before.

Nothing is sent to the console: the effects only reach your own wheel.

**Strength of the game's force per car (`core/tele_fx.c`, `core/haptic/sink/haptic_sink_os.c`)**
The same packet carries a strength for the constant force GT7 sends (25 to 150 %, 100 % = unchanged), which
GIMX Cockpit takes from the settings of the car being driven. The OS sink multiplies the console's constant force
by it, live, without a restart:

- a new strength is reached smoothly (at most 100 % per second), so changing cars never gives a jolt;
- without packets for one second (GIMX Cockpit closed or crashed) the strength goes back to 100 % the same way;
- the result is capped at full scale, so above 100 % the strongest forces are cut off;
- spring and damper effects are not changed;
- at 100 %, and without telemetry effects, the sink passes the console's force through exactly as before.

**Smooth sine effect (`shared/gimxinput/src/sdl/sdlinput.c`)**
A periodic (sine) effect used to be started again on every update, which resets its phase and turns the
waveform into a rough buzz. It is now started once and then only updated (magnitude and period). The
constant force and all other effects are handled as before.

## How the binaries were built

`gimx.exe`, `libgimxinput.dll` and `libgimxserial.dll` were cross-compiled with MinGW-w64 (`x86_64-w64-mingw32-gcc`)
from `source/` and linked against the libraries of the official GIMX 8.0 Windows release
(`libgimx*.dll`, `SDL2.dll`, `libxml2-2.dll`, ...), so they work with those DLLs unchanged.
`libgimxinput.dll` and `libgimxserial.dll` export the same functions as the originals.

The usual GIMX build (MSYS2 MinGW 64-bit, `make` in `source/`, as described in the GIMX project)
should work with the patched source as well; it has not been tested with this patch.
