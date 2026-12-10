using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace GimxCockpit.Core
{
    /// <summary>Minimal SDL2 binding. On Windows the SDL2.dll of the GIMX installation is used,
    /// so device names and input numbers are exactly the ones GIMX sees.</summary>
    static class Sdl
    {
        const string Lib = "SDL2";
        public const uint INIT_JOYSTICK = 0x200, INIT_GAMECONTROLLER = 0x2000;

        [DllImport(Lib)] public static extern int SDL_Init(uint flags);
        [DllImport(Lib)] public static extern int SDL_InitSubSystem(uint flags);
        [DllImport(Lib)] public static extern void SDL_QuitSubSystem(uint flags);
        [DllImport(Lib)] public static extern IntPtr SDL_GetError();
        [DllImport(Lib)] public static extern int SDL_SetHint([MarshalAs(UnmanagedType.LPStr)] string name, [MarshalAs(UnmanagedType.LPStr)] string value);
        [DllImport(Lib)] public static extern void SDL_PumpEvents();
        [DllImport(Lib)] public static extern void SDL_FlushEvents(uint min, uint max);
        [DllImport(Lib)] public static extern int SDL_NumJoysticks();
        [DllImport(Lib)] public static extern IntPtr SDL_JoystickNameForIndex(int index);
        [DllImport(Lib)] public static extern IntPtr SDL_JoystickOpen(int index);
        [DllImport(Lib)] public static extern void SDL_JoystickClose(IntPtr j);
        [DllImport(Lib)] public static extern int SDL_JoystickNumAxes(IntPtr j);
        [DllImport(Lib)] public static extern int SDL_JoystickNumButtons(IntPtr j);
        [DllImport(Lib)] public static extern int SDL_JoystickNumHats(IntPtr j);
        [DllImport(Lib)] public static extern short SDL_JoystickGetAxis(IntPtr j, int axis);
        [DllImport(Lib)] public static extern byte SDL_JoystickGetButton(IntPtr j, int button);
        [DllImport(Lib)] public static extern byte SDL_JoystickGetHat(IntPtr j, int hat);
        [DllImport(Lib)] public static extern int SDL_JoystickInstanceID(IntPtr j);
        [DllImport(Lib)] public static extern void SDL_JoystickUpdate();
        [DllImport(Lib)] public static extern int SDL_IsGameController(int index);
        [DllImport(Lib)] public static extern IntPtr SDL_GameControllerNameForIndex(int index);
        [DllImport(Lib)] public static extern IntPtr SDL_GameControllerOpen(int index);
        [DllImport(Lib)] public static extern void SDL_GameControllerClose(IntPtr c);
        [DllImport(Lib)] public static extern short SDL_GameControllerGetAxis(IntPtr c, int axis);
        [DllImport(Lib)] public static extern byte SDL_GameControllerGetButton(IntPtr c, int button);
        [DllImport(Lib)] public static extern void SDL_GameControllerUpdate();
        [DllImport(Lib)] public static extern int SDL_GameControllerAddMappingsFromRW(IntPtr rw, int freerw);
        [DllImport(Lib)] public static extern IntPtr SDL_RWFromFile([MarshalAs(UnmanagedType.LPStr)] string file, [MarshalAs(UnmanagedType.LPStr)] string mode);

        public static string Str(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            var bytes = new List<byte>();
            for (int i = 0; ; i++) { byte b = Marshal.ReadByte(p, i); if (b == 0) break; bytes.Add(b); }
            return System.Text.Encoding.UTF8.GetString(bytes.ToArray());
        }

        public static string Error() { return Str(SDL_GetError()); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetDllDirectory(string path);

        /// <summary>Make the SDL2.dll of GIMX loadable (Windows).</summary>
        public static void UseGimxFolder(string gimxDir)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT && !string.IsNullOrEmpty(gimxDir) && Directory.Exists(gimxDir))
                SetDllDirectory(gimxDir);
        }
    }

    /// <summary>One opened input device with its current state.</summary>
    public sealed class InputDevice
    {
        public string Name;
        public int GimxId;               // index among devices with the same name (GIMX "id")
        public bool IsGameController;
        public int[] Axes = new int[0];
        public bool[] Buttons = new bool[0]; // physical buttons followed by 4 per hat (up, right, down, left) like GIMX
        public int PhysicalButtons;
        internal IntPtr Handle;

        public string Display { get { return GimxId == 0 ? Name : Name + " (" + (GimxId + 1) + ")"; } }
        public InputRef Ref(int index) { return new InputRef { DeviceName = Name, DeviceId = GimxId, Index = index }; }
        public bool Matches(InputRef r) { return r != null && r.DeviceName == Name && r.DeviceId == GimxId; }
    }

    /// <summary>Reads joysticks, wheels and pedals through SDL, the same way GIMX does on Windows.</summary>
    public sealed class InputManager : IDisposable
    {
        public List<InputDevice> Devices = new List<InputDevice>();
        public bool Available { get; private set; }
        public string ErrorText { get; private set; }
        bool open;
        int lastCount = -1;
        InputRef watchOnly;   // while GIMX runs: only this device is opened (reconnect button)

        public bool Init(string gimxDir)
        {
            try
            {
                Sdl.UseGimxFolder(gimxDir);
                Sdl.SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
                Sdl.SDL_SetHint("SDL_TIMER_RESOLUTION", "0");
                if (Sdl.SDL_Init(Sdl.INIT_JOYSTICK | Sdl.INIT_GAMECONTROLLER) < 0)
                {
                    ErrorText = "SDL could not be started: " + Sdl.Error();
                    return false;
                }
                // GIMX loads the same controller database
                string db = string.IsNullOrEmpty(gimxDir) ? null : Path.Combine(gimxDir, "gamecontrollerdb.txt");
                if (db != null && File.Exists(db))
                {
                    var rw = Sdl.SDL_RWFromFile(db, "rb");
                    if (rw != IntPtr.Zero) Sdl.SDL_GameControllerAddMappingsFromRW(rw, 1);
                }
                Available = true;
                open = true;
                Refresh();
                return true;
            }
            catch (DllNotFoundException)
            {
                ErrorText = "SDL2.dll not found. Please set the GIMX folder in Settings.";
                return false;
            }
            catch (BadImageFormatException)
            {
                ErrorText = "The SDL2.dll of GIMX does not match this version (32/64 bit). Please use the other GimxCockpit file.";
                return false;
            }
            catch (EntryPointNotFoundException ex)
            {
                ErrorText = "SDL2.dll is too old: " + ex.Message;
                return false;
            }
        }

        void CloseAll()
        {
            foreach (var d in Devices)
            {
                if (d.Handle == IntPtr.Zero) continue;
                if (d.IsGameController) Sdl.SDL_GameControllerClose(d.Handle); else Sdl.SDL_JoystickClose(d.Handle);
                d.Handle = IntPtr.Zero;
            }
            Devices.Clear();
        }

        /// <summary>(Re)open all devices.</summary>
        public void Refresh()
        {
            if (!Available) return;
            CloseAll();
            Sdl.SDL_PumpEvents();
            int n = Sdl.SDL_NumJoysticks();
            lastCount = n;
            var seen = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                var d = new InputDevice();
                d.IsGameController = Sdl.SDL_IsGameController(i) != 0;
                d.Name = d.IsGameController ? Sdl.Str(Sdl.SDL_GameControllerNameForIndex(i)) : Sdl.Str(Sdl.SDL_JoystickNameForIndex(i));
                int id; seen.TryGetValue(d.Name, out id); d.GimxId = id; seen[d.Name] = id + 1;
                if (watchOnly != null && !d.Matches(watchOnly)) continue;
                if (d.IsGameController)
                {
                    d.Handle = Sdl.SDL_GameControllerOpen(i);
                    d.Axes = new int[6]; d.PhysicalButtons = 21; d.Buttons = new bool[21];
                }
                else
                {
                    d.Handle = Sdl.SDL_JoystickOpen(i);
                    if (d.Handle == IntPtr.Zero) continue;
                    d.Axes = new int[Math.Max(0, Sdl.SDL_JoystickNumAxes(d.Handle))];
                    d.PhysicalButtons = Math.Max(0, Sdl.SDL_JoystickNumButtons(d.Handle));
                    int hats = Math.Max(0, Sdl.SDL_JoystickNumHats(d.Handle));
                    d.Buttons = new bool[d.PhysicalButtons + 4 * hats];
                }
                if (d.Handle != IntPtr.Zero) Devices.Add(d);
            }
            Poll();
        }

        /// <summary>Read the current state. Returns true if devices were plugged or unplugged.</summary>
        public bool Poll()
        {
            if (!open) return false;
            Sdl.SDL_PumpEvents();
            Sdl.SDL_FlushEvents(0, 0xFFFF);
            Sdl.SDL_JoystickUpdate();
            bool changed = Sdl.SDL_NumJoysticks() != lastCount;
            foreach (var d in Devices)
            {
                if (d.IsGameController)
                {
                    for (int a = 0; a < d.Axes.Length; a++) d.Axes[a] = Sdl.SDL_GameControllerGetAxis(d.Handle, a);
                    for (int b = 0; b < d.Buttons.Length; b++) d.Buttons[b] = Sdl.SDL_GameControllerGetButton(d.Handle, b) != 0;
                }
                else
                {
                    for (int a = 0; a < d.Axes.Length; a++) d.Axes[a] = Sdl.SDL_JoystickGetAxis(d.Handle, a);
                    for (int b = 0; b < d.PhysicalButtons; b++) d.Buttons[b] = Sdl.SDL_JoystickGetButton(d.Handle, b) != 0;
                    for (int h = 0; h < (d.Buttons.Length - d.PhysicalButtons) / 4; h++)
                    {
                        // GIMX turns hats into buttons: base + 4*hat + log2(direction) (up=1, right=2, down=4, left=8)
                        byte v = Sdl.SDL_JoystickGetHat(d.Handle, h);
                        for (int bit = 0; bit < 4; bit++) d.Buttons[d.PhysicalButtons + 4 * h + bit] = (v & (1 << bit)) != 0;
                    }
                }
            }
            if (changed) Refresh();
            return changed;
        }

        public InputDevice Find(InputRef r)
        {
            return r == null ? null : Devices.FirstOrDefault(d => d.Matches(r));
        }

        public int? AxisValue(InputRef r)
        {
            var d = Find(r);
            if (d == null || r.Index < 0 || r.Index >= d.Axes.Length) return null;
            return d.Axes[r.Index];
        }

        /// <summary>Close everything (GIMX must have the devices to itself while it runs).</summary>
        public void Suspend()
        {
            watchOnly = null;
            if (!open) return;
            CloseAll();
            Sdl.SDL_QuitSubSystem(Sdl.INIT_JOYSTICK | Sdl.INIT_GAMECONTROLLER);
            open = false;
        }

        public void Resume()
        {
            bool wasWatching = watchOnly != null;
            watchOnly = null;
            if (open && wasWatching) { Refresh(); return; }
            if (!Available || open) return;
            Sdl.SDL_InitSubSystem(Sdl.INIT_JOYSTICK | Sdl.INIT_GAMECONTROLLER);
            open = true;
            Refresh();
        }

        /// <summary>
        /// While GIMX runs: open only the given device, to read one button (read only, no force feedback).
        /// </summary>
        public void Watch(InputRef device)
        {
            if (!Available || device == null) return;
            Suspend();
            watchOnly = device;
            Sdl.SDL_InitSubSystem(Sdl.INIT_JOYSTICK | Sdl.INIT_GAMECONTROLLER);
            open = true;
            Refresh();
        }

        public bool Watching { get { return open && watchOnly != null; } }

        /// <summary>Is this button pressed right now (null: device not open)?</summary>
        public bool? ButtonPressed(InputRef r)
        {
            var d = Find(r);
            if (d == null || r.Index < 0 || r.Index >= d.Buttons.Length) return null;
            return d.Buttons[r.Index];
        }

        public void Dispose() { Suspend(); }
    }

    /// <summary>"Press a button / move an axis": finds the first input that changes.</summary>
    public sealed class InputCapture
    {
        public enum Kind { Button, Axis }
        readonly Kind kind;
        readonly Dictionary<InputDevice, int[]> axisBase = new Dictionary<InputDevice, int[]>();
        readonly Dictionary<InputDevice, bool[]> buttonBase = new Dictionary<InputDevice, bool[]>();
        public const int AxisThreshold = 16000; // a clear movement, about a quarter of the range

        public InputCapture(InputManager input, Kind k)
        {
            kind = k;
            foreach (var d in input.Devices)
            {
                axisBase[d] = (int[])d.Axes.Clone();
                buttonBase[d] = (bool[])d.Buttons.Clone();
            }
        }

        /// <summary>Call after each poll. Returns the input once it was used.</summary>
        public InputRef Check(InputManager input)
        {
            foreach (var d in input.Devices)
            {
                if (!axisBase.ContainsKey(d)) continue;
                if (kind == Kind.Button)
                {
                    for (int b = 0; b < d.Buttons.Length && b < buttonBase[d].Length; b++)
                        if (d.Buttons[b] && !buttonBase[d][b]) return d.Ref(b);
                }
                else
                {
                    for (int a = 0; a < d.Axes.Length && a < axisBase[d].Length; a++)
                        if (Math.Abs(d.Axes[a] - axisBase[d][a]) > AxisThreshold) return d.Ref(a);
                }
            }
            return null;
        }
    }

    /// <summary>Pedal calibration: rest value at the start, then the furthest value while pressing.</summary>
    public sealed class PedalCalibrator
    {
        public readonly InputRef Pedal;
        public readonly int Rest;
        public int Full { get; private set; }

        public PedalCalibrator(InputRef pedal, int restValue) { Pedal = pedal; Rest = restValue; Full = restValue; }

        public void Update(int value)
        {
            if (Math.Abs(value - Rest) > Math.Abs(Full - Rest)) Full = value;
        }

        public bool IsUsable { get { return Math.Abs(Full - Rest) > 4000; } }

        public PedalCalibration Result()
        {
            // stop a little before the measured end so that 100 % is reliably reached
            int full = Rest + (int)Math.Round((Full - Rest) * 0.97);
            return new PedalCalibration(Rest, full);
        }
    }
}
