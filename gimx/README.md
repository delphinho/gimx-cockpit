# The improved gimx.exe

GIMX Cockpit ships with a modified build of [GIMX](https://github.com/matlo/GIMX) 8.0
(`gimx.exe` and `libgimxinput.dll`). This folder holds everything needed to rebuild them,
as required by the GPL-3.0:

| Path | What it is |
|------|------------|
| `gimx-cockpit.patch` | All changes, as a patch against the GIMX tag `v8.0` (it also applies to the current GIMX master) |
| `source/` | The complete GIMX 8.0 source with the patch applied. Changed files carry a "Modified for GIMX Cockpit" note in their header |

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

## How the binaries were built

`gimx.exe` and `libgimxinput.dll` were cross-compiled with MinGW-w64 (`x86_64-w64-mingw32-gcc`)
from `source/` and linked against the libraries of the official GIMX 8.0 Windows release
(`libgimx*.dll`, `SDL2.dll`, `libxml2-2.dll`, ...), so they work with those DLLs unchanged.
`libgimxinput.dll` exports the same functions as the original.

The usual GIMX build (MSYS2 MinGW 64-bit, `make` in `source/`, as described in the GIMX project)
should work with the patched source as well; it has not been tested with this patch.
