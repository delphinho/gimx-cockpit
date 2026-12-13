# Third-party software

The GIMX Cockpit release zip contains, besides GIMX Cockpit itself (GPL-3.0, see `LICENSE`):

| Component | Files | License | Source |
|-----------|-------|---------|--------|
| GIMX 8.0, modified | `gimx.exe`, `libgimxinput.dll`, `libgimxserial.dll` | GPL-3.0 | `gimx/` in this repository |
| GIMX 8.0 libraries | `libgimxcontroller.dll`, `libgimxfile.dll`, `libgimxgpp.dll`, `libgimxhid.dll`, `libgimxlog.dll`, `libgimxpoll.dll`, `libgimxprio.dll`, `libgimxtime.dll`, `libgimxtimer.dll`, `libgimxudp.dll`, `libgimxusb.dll` | GPL-3.0 | https://github.com/matlo/GIMX (tag `v8.0`) |
| SDL 2.0.10 (as patched by GIMX) | `SDL2.dll` | zlib | https://www.libsdl.org (GIMX's changes: see the GIMX repository) |
| SDL_GameControllerDB | `gamecontrollerdb.txt` | zlib | https://github.com/gabomdq/SDL_GameControllerDB |
| libxml2 | `libxml2-2.dll` | MIT | https://gitlab.gnome.org/GNOME/libxml2 |
| libusb | `libusb-1.0.dll` | LGPL-2.1 or later | https://github.com/libusb/libusb |
| GNU libiconv | `libiconv-2.dll` | LGPL-2.1 or later | https://www.gnu.org/software/libiconv/ |
| GNU gettext runtime (libintl) | `libintl-8.dll` | LGPL-2.1 or later | https://www.gnu.org/software/gettext/ |
| XZ Utils (liblzma) | `liblzma-5.dll` | 0BSD / public domain | https://tukaani.org/xz/ |
| zlib | `zlib1.dll` | zlib | https://zlib.net |
| gt7info car list (built into `GimxCockpit.exe`, from `assets/gt7-cars.tsv`) | – | MIT No Attribution | https://github.com/ddm999/gt7info |

The DLLs other than `libgimxinput.dll` and `libgimxserial.dll` are the unchanged files of the official GIMX 8.0
Windows release, which takes them from MSYS2 (sources of the MSYS2 packages:
https://github.com/msys2/MINGW-packages and https://repo.msys2.org/mingw/sources/).

PlayStation, PS5, the PlayStation button symbols and Gran Turismo are trademarks of Sony Interactive Entertainment.
Logitech, G27, G29, Thrustmaster, T300RS, Brook, Simucube, Fanatec and other product names are
trademarks of their respective owners. They are used here only to describe what the software works
with. This project is not affiliated with any of these companies or with the GIMX project.
