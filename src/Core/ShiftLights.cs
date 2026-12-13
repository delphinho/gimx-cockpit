// LEDs of a Fanatec steering wheel connected to the PC (also one converted to USB with an SRM kit), driven by GT7 telemetry:
// - the 9 rev LEDs on top: GT7's shift lights of the car;
// - the 6 side (flag) LEDs, 3 left and 3 right: lock-up / wheelspin, fuel, last lap, finish and lap time;
// - the gear on the wheel's display (3-character display command; OLED wheels show it too).
// Display command (also from hid-fanatecff): the base's first output report, F8 09 01 02 + 3 seven-segment bytes;
// on a Formula V2 with an SRM 7.x kit the OLED shows it when sent to col01 with report id 1 (WriteFile).
// LED commands of RGB Fanatec wheels (ClubSport Steering Wheel Formula V2 and others): output report 0xFF, 64 bytes,
// FF 01 00 + 9 colours (rev LEDs) or FF 01 01 + 6 colours (flag LEDs), each colour BGR565, high byte first.
// Format from the open-source Linux driver hid-fanatecff; the rev LEDs are tested on a Formula V2 with an SRM 7.x kit.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GimxCockpit.Core
{
    /// <summary>Which LED effects are on, their colours (0xRRGGBB) and the lap-time threshold. Stored in the settings file.</summary>
    public sealed class LedConfig
    {
        // effects of the side LEDs (the rev LEDs are AppSettings.WheelShiftLights)
        public static readonly string[] Effects = { "lock", "spin", "fuel", "lastlap", "finish", "laptime" };
        // colours: key, default
        public static readonly string[] ColourKeys = { "rev1", "rev2", "rev3", "revlimit", "lock", "spin", "fuel_warn", "fuel_low",
                                                       "lastlap", "finish", "lap_best", "lap_close", "lap_slow" };
        static readonly int[] DefaultColours = { 0xFFFF00, 0xFF0000, 0x0000FF, 0x0000FF, 0xFF0000, 0x0000FF, 0xFFFF00, 0xFF0000,
                                                 0xFFFFFF, 0xFFFFFF, 0x00FF00, 0xFFFF00, 0xFF0000 };
        public const double DefaultLapCloseSeconds = 0.5;

        readonly Dictionary<string, bool> on = new Dictionary<string, bool>();
        readonly Dictionary<string, int> colours = new Dictionary<string, int>();
        public double LapCloseSeconds = DefaultLapCloseSeconds;   // up to this much slower than the best lap = "close" (yellow)
        public bool Gear = true;                                  // the gear on the wheel's display
        public const double DefaultShiftStartPercent = 70;
        public double ShiftStartPercent = DefaultShiftStartPercent;  // the rev LEDs start at this % of GT7's shift rpm

        public LedConfig()
        {
            foreach (var e in Effects) on[e] = true;
            ResetColours();
        }

        public bool On(string effect) { bool b; return on.TryGetValue(effect, out b) && b; }
        public void SetOn(string effect, bool value) { on[effect] = value; }
        public bool AnySideOn { get { foreach (var e in Effects) if (On(e)) return true; return false; } }

        public int Colour(string key) { int c; return colours.TryGetValue(key, out c) ? c : 0; }
        public void SetColour(string key, int rgb) { colours[key] = rgb & 0xFFFFFF; }
        public static int DefaultColour(string key) { int i = Array.IndexOf(ColourKeys, key); return i < 0 ? 0 : DefaultColours[i]; }
        public void ResetColours() { for (int i = 0; i < ColourKeys.Length; i++) colours[ColourKeys[i]] = DefaultColours[i]; }
        /// <summary>The colour as the wheel takes it (BGR565).</summary>
        public ushort Wheel(string key) { return ShiftLights.FromRgb(Colour(key)); }

        public List<string> Format()
        {
            var l = new List<string>();
            foreach (var e in Effects) l.Add("led_" + e + "=" + (On(e) ? "1" : "0"));
            foreach (var k in ColourKeys) l.Add("led_colour_" + k + "=" + Colour(k).ToString("X6"));
            l.Add("led_lap_close=" + LapCloseSeconds.ToString("0.0#", CultureInfo.InvariantCulture));
            l.Add("led_gear=" + (Gear ? "1" : "0"));
            l.Add("led_shift_start=" + ShiftStartPercent.ToString("0", CultureInfo.InvariantCulture));
            return l;
        }

        /// <summary>Reads one settings line; false if the key is not an LED setting.</summary>
        public bool Parse(string key, string v)
        {
            if (key == "led_gear") { Gear = v != "0"; return true; }
            if (key == "led_shift_start")
            {
                double d;
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) ShiftStartPercent = Math.Max(50, Math.Min(98, d));
                return true;
            }
            if (key == "led_lap_close")
            {
                double d;
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) LapCloseSeconds = Math.Max(0.0, Math.Min(5.0, d));
                return true;
            }
            if (key.StartsWith("led_colour_", StringComparison.Ordinal))
            {
                string k = key.Substring(11); int c;
                if (Array.IndexOf(ColourKeys, k) >= 0 && int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out c)) SetColour(k, c);
                return true;
            }
            if (key.StartsWith("led_", StringComparison.Ordinal) && Array.IndexOf(Effects, key.Substring(4)) >= 0)
            {
                on[key.Substring(4)] = v != "0";
                return true;
            }
            return false;
        }
    }

    /// <summary>What the 9 rev LEDs show for a given rpm. Pure logic, no hardware.</summary>
    public static class ShiftLights
    {
        public const int Count = 9;
        public static readonly ushort Off = 0;
        public static readonly ushort Green = Rgb(0, 255, 0), Yellow = Rgb(255, 255, 0), Red = Rgb(255, 0, 0), Blue = Rgb(0, 0, 255), White = Rgb(255, 255, 255);

        /// <summary>BGR565, as Fanatec wheels expect it.</summary>
        public static ushort Rgb(int r, int g, int b) { return (ushort)(((b >> 3) << 11) | ((g >> 2) << 5) | (r >> 3)); }
        public static ushort FromRgb(int rgb) { return Rgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF); }

        static readonly LedConfig Defaults = new LedConfig();

        public const double BlinkHz = 8;

        public static ushort[] Compute(float rpm, float shiftRpm, double timeSeconds)
        {
            return Compute(rpm, shiftRpm, timeSeconds, Defaults);
        }

        /// <summary>
        /// The LEDs for this moment. GT7 sends the rpm where its own shift light flashes (MinAlertRpm, close to the limiter;
        /// its second value MaxAlertRpm lies above what the engine reaches). The LEDs fill up from ShiftStartPercent of
        /// that rpm (3 + 3 + 3 in the colours rev1, rev2, rev3) and from the shift rpm on all of them blink in revlimit.
        /// Returns all off when there is no shift rpm or the car is not running.
        /// </summary>
        public static ushort[] Compute(float rpm, float shiftRpm, double timeSeconds, LedConfig cfg)
        {
            var c = new ushort[Count];
            if (rpm <= 1f || shiftRpm <= 0f) return c;
            if (rpm >= shiftRpm)
            {
                bool lit = ((long)Math.Floor(timeSeconds * BlinkHz * 2)) % 2 == 0;
                ushort col = cfg.Wheel("revlimit");
                for (int i = 0; i < Count; i++) c[i] = lit ? col : Off;
                return c;
            }
            float start = shiftRpm * (float)(cfg.ShiftStartPercent / 100.0);
            if (rpm <= start) return c;
            int n = (int)Math.Ceiling(Count * (rpm - start) / (shiftRpm - start));
            n = Math.Max(0, Math.Min(Count, n));
            ushort c1 = cfg.Wheel("rev1"), c2 = cfg.Wheel("rev2"), c3 = cfg.Wheel("rev3");
            for (int i = 0; i < n; i++) c[i] = i < 3 ? c1 : i < 6 ? c2 : c3;
            return c;
        }

        /// <summary>A short demo for the test: the LEDs fill up twice, then blink.</summary>
        public static ushort[] Demo(double t, LedConfig cfg)
        {
            float start = (float)(10000 * cfg.ShiftStartPercent / 100.0);
            if (t < 2.0) return Compute((float)(start + (10000 - start) * (t % 1.0)), 10000, t, cfg);
            return Compute(10000, 10000, t, cfg);
        }
        public static ushort[] Demo(double t) { return Demo(t, Defaults); }

        public static bool Same(ushort[] a, ushort[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }

    /// <summary>
    /// The 6 side LEDs: index 0-2 left (top to bottom), 3-5 right (top to bottom).
    /// Keeps the state it needs across packets (laps, fuel use). Pure logic, no hardware; call Update for every tick.
    /// Priority: finish, then lock-up / wheelspin (both sides, the stronger one), then lap time and last lap, then fuel.
    /// </summary>
    public sealed class SideLights
    {
        public const int Count = 6;
        public const double LapTimeSeconds = 2.0, LastLapSeconds = 3.0, FinishSeconds = 5.0, CheckerHz = 4.0;
        public const float SlipMinMs = 10f / 3.6f;   // below ~10 km/h no lock-up/wheelspin lights (pulling away)
        public const double FuelWarnLaps = 3.0, FuelLowLaps = 2.0;
        public const float FuelWarnFraction = 0.10f, FuelLowFraction = 0.05f;   // before the first full lap

        bool init;
        int prevLap, prevLast, prevBest;
        float lapStartFuel;
        readonly List<float> perLap = new List<float>();   // fuel used in the last full laps
        double lastTime = double.NaN, lapEnteredAt = -1e9;
        double lapTimeAt = -1e9, lastLapAt = -1e9, finishAt = -1e9;
        int lapResult;            // 1 best, 2 close, 3 slower
        bool finished;
        float lockHold, spinHold;

        public int FuelLevel { get; private set; }     // 0 fine, 1 warn, 2 low (for display and tests)
        public double FuelLapsLeft { get; private set; } // estimated laps of fuel, NaN if unknown
        public double FuelPerLap { get { lock (perLap) { if (perLap.Count == 0) return double.NaN; float a = 0; foreach (var u in perLap) a += u; return a / perLap.Count; } } }

        public void Reset()
        {
            init = false; lock (perLap) perLap.Clear(); finished = false;
            lapTimeAt = lastLapAt = finishAt = lapEnteredAt = -1e9; lockHold = spinHold = 0; lastTime = double.NaN;
            FuelLevel = 0; FuelLapsLeft = double.NaN;
        }

        public ushort[] Update(bool connected, Telemetry t, Effects e, double now, LedConfig cfg)
        {
            var c = new ushort[Count];
            double dt = double.IsNaN(lastTime) ? 0 : Math.Max(0, now - lastTime);
            lastTime = now;
            if (!connected || !t.Valid) return c;
            Track(t, now, cfg);

            // lock-up / wheelspin, held a moment so short slips stay visible
            float decay = (float)(dt * 3.0);
            bool moving = t.CarMs > SlipMinMs && t.Driving;
            lockHold = Math.Max(moving ? e.Lockup : 0f, lockHold - decay);
            spinHold = Math.Max(moving ? e.Wheelspin : 0f, spinHold - decay);

            for (int side = 0; side < 2; side++)
            {
                int b = side * 3;
                // fuel: steady on the bottom LED
                if (cfg.On("fuel") && FuelLevel > 0 && t.Driving)
                    c[b + 2] = cfg.Wheel(FuelLevel >= 2 ? "fuel_low" : "fuel_warn");
                // lap time first, then the last-lap light
                if (cfg.On("lastlap") && now >= lastLapAt && now - lastLapAt < LastLapSeconds)
                    Fill(c, b, 3, cfg.Wheel("lastlap"));
                if (cfg.On("laptime") && now - lapTimeAt < LapTimeSeconds && lapResult > 0)
                    Fill(c, b, 3, cfg.Wheel(lapResult == 1 ? "lap_best" : lapResult == 2 ? "lap_close" : "lap_slow"));
                // lock-up or wheelspin on both sides: 1-3 LEDs from the bottom up; if both happen, the stronger one shows
                float lv = cfg.On("lock") ? lockHold : 0f, sv = cfg.On("spin") ? spinHold : 0f;
                int n = SlipLeds(Math.Max(lv, sv));
                if (n > 0)
                {
                    ushort col = cfg.Wheel(lv >= sv ? "lock" : "spin");
                    for (int i = 0; i < 3; i++) c[b + i] = 2 - i < n ? col : ShiftLights.Off;
                }
                // finish: checkered pattern
                if (cfg.On("finish") && now - finishAt < FinishSeconds)
                    Checker(c, b, side, now, cfg.Wheel("finish"));
            }
            return c;
        }

        public static int SlipLeds(float v) { return v <= 0.05f ? 0 : Math.Min(3, (int)Math.Ceiling(v * 3)); }

        static void Fill(ushort[] c, int b, int n, ushort col) { for (int i = 0; i < n; i++) c[b + i] = col; }

        static void Checker(ushort[] c, int b, int side, double now, ushort col)
        {
            int phase = (int)(Math.Floor(now * CheckerHz) % 2);
            for (int i = 0; i < 3; i++) c[b + i] = (i + side + phase) % 2 == 0 ? col : ShiftLights.Off;
        }

        // laps, lap times and fuel use
        void Track(Telemetry t, double now, LedConfig cfg)
        {
            if (!init || t.Lap < prevLap)
            {
                // first packet, or a restart (the lap counter went back): start over without lighting anything
                bool restart = init;
                Reset();
                init = true;
                prevLap = t.Lap; prevLast = t.LastLapMs; prevBest = t.BestLapMs; lapStartFuel = t.Fuel; lastTime = now;
                if (restart) lapEnteredAt = now;
                UpdateFuel(t);
                return;
            }
            if (t.Lap > prevLap)
            {
                // a new lap started: the fuel of the lap just completed
                if (prevLap >= 1)
                {
                    float used = lapStartFuel - t.Fuel;
                    if (used > 0.01f && (t.FuelCapacity <= 0 || used < t.FuelCapacity * 0.5f))
                        lock (perLap)
                        {
                            perLap.Add(used);
                            if (perLap.Count > 3) perLap.RemoveAt(0);
                        }
                }
                lapStartFuel = t.Fuel;
                lapEnteredAt = now;
                if (t.TotalLaps > 0 && t.Lap == t.TotalLaps)
                    lastLapAt = now + (cfg.On("laptime") && prevLap >= 1 && prevBest > 0 ? LapTimeSeconds : 0);   // after the lap-time light
                if (t.TotalLaps > 0 && t.Lap > t.TotalLaps && !finished) { finished = true; finishAt = now; }
                prevLap = t.Lap;
            }
            else if (t.Fuel > lapStartFuel + 0.5f) lapStartFuel = t.Fuel;   // refuelled in the pits: this lap doesn't count

            if (t.LastLapMs != prevLast && t.LastLapMs > 0)
            {
                if (prevBest > 0)
                {
                    int delta = t.LastLapMs - prevBest;
                    lapResult = delta <= 0 ? 1 : delta <= cfg.LapCloseSeconds * 1000 ? 2 : 3;
                    lapTimeAt = now;
                }
                // GT7 may keep the lap counter at the last lap when the race ends: a lap time completed on the last lap is the finish
                if (t.TotalLaps > 0 && t.Lap == t.TotalLaps && now - lapEnteredAt > 10 && !finished) { finished = true; finishAt = now; }
            }
            prevLast = t.LastLapMs;
            prevBest = t.BestLapMs;
            UpdateFuel(t);
        }

        void UpdateFuel(Telemetry t)
        {
            FuelLevel = 0; FuelLapsLeft = double.NaN;
            if (t.FuelCapacity <= 0 || t.Fuel < 0) return;
            if (perLap.Count > 0)
            {
                float avg = 0; foreach (var u in perLap) avg += u; avg /= perLap.Count;
                if (avg <= 0) return;
                double left = t.Fuel / avg;
                FuelLapsLeft = left;
                // enough to finish the race: no warning
                if (t.TotalLaps > 0 && t.Lap >= 1 && left >= t.TotalLaps - t.Lap + 1) return;
                FuelLevel = left < FuelLowLaps ? 2 : left < FuelWarnLaps ? 1 : 0;
            }
            else
            {
                float f = t.Fuel / t.FuelCapacity;
                FuelLevel = f < FuelLowFraction ? 2 : f < FuelWarnFraction ? 1 : 0;
            }
        }

        /// <summary>
        /// What a test of one LED effect shows at time t (s): rev LEDs and side LEDs. "order" lights the side LEDs one after
        /// another (to see which is which). Returns false when the test is over.
        /// </summary>
        public static bool Demo(string effect, double t, LedConfig cfg, out ushort[] rev, out ushort[] side)
        {
            rev = new ushort[ShiftLights.Count]; side = new ushort[Count];
            if (t < 0 || t >= DemoSeconds(effect)) return false;
            switch (effect)
            {
                case "rev": rev = ShiftLights.Demo(t, cfg); break;
                case "lock":
                case "spin":
                {
                    // a slip that builds up and dies away, twice
                    double p = (t % 1.5) / 1.5;
                    float v = (float)(p < 0.5 ? p * 2 : (1 - p) * 2);
                    int n = SlipLeds(v);
                    ushort col = cfg.Wheel(effect);
                    for (int b = 0; b < 6; b += 3)
                        for (int i = 0; i < 3; i++) side[b + i] = 2 - i < n ? col : ShiftLights.Off;
                    break;
                }
                case "fuel": side[2] = side[5] = cfg.Wheel(t < 1.5 ? "fuel_warn" : "fuel_low"); break;
                case "lastlap": Fill(side, 0, 6, cfg.Wheel("lastlap")); break;
                case "finish": Checker(side, 0, 0, t, cfg.Wheel("finish")); Checker(side, 3, 1, t, cfg.Wheel("finish")); break;
                case "laptime": Fill(side, 0, 6, cfg.Wheel(t < 1.0 ? "lap_best" : t < 2.0 ? "lap_close" : "lap_slow")); break;
                case "order": side[Math.Min(5, (int)(t / 0.6))] = ShiftLights.White; break;
                default: return false;
            }
            return true;
        }

        public static double DemoSeconds(string effect) { return effect == "order" ? 3.6 : 3.0; }
    }

    /// <summary>The 3-character display of Fanatec wheels: text to seven-segment bytes (as hid-fanatecff does it).</summary>
    public static class Display7
    {
        // bits: 0 top, 1 top right, 2 bottom right, 3 bottom, 4 bottom left, 5 top left, 6 middle, 7 dot
        static readonly byte[] Digits = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 103 };
        static readonly byte[] Letters = { 119, 124, 88, 94, 121, 113, 61, 118, 48, 14, 0, 56, 0, 84, 92, 115, 103, 80, 109, 120, 62, 0, 0, 0, 110, 91 };   // a..z, 0 = can't be shown
        public const byte Dot = 128;

        public static byte Segments(char ch)
        {
            if (ch >= '0' && ch <= '9') return Digits[ch - '0'];
            char l = char.ToLowerInvariant(ch);
            if (l >= 'a' && l <= 'z') return Letters[l - 'a'];
            switch (ch) { case '-': return 64; case '_': return 8; case '[': return 57; case ']': return 15; case '.': return Dot; }
            return 0;
        }

        /// <summary>Up to 3 characters (a '.' or ',' after one adds its dot), right-aligned like the driver centres short text.</summary>
        public static byte[] Encode(string text)
        {
            var seg = new List<byte>();
            text = text ?? "";
            for (int i = 0; i < text.Length && seg.Count < 3; i++)
            {
                byte b = Segments(text[i]);
                if (i + 1 < text.Length && (text[i + 1] == '.' || text[i + 1] == ',')) { b |= Dot; i++; }
                seg.Add(b);
            }
            var r = new byte[3];
            // one character in the middle, two in the middle and right, three as they are
            if (seg.Count == 1) r[1] = seg[0];
            else if (seg.Count == 2) { r[1] = seg[0]; r[2] = seg[1]; }
            else for (int i = 0; i < seg.Count; i++) r[i] = seg[i];
            return r;
        }

        /// <summary>What the display shows during its test: "123", then the gears R N 1..6.</summary>
        public static string Demo(double t)
        {
            if (t < 1.0) return "123";
            string[] g = { "R", "N", "1", "2", "3", "4", "5", "6" };
            return g[Math.Min(g.Length - 1, (int)((t - 1.0) / 0.25))];
        }
        public const double DemoSeconds = 3.0;
    }

    /// <summary>
    /// The LEDs of a Fanatec wheel on this PC (vendor 0EB7, the HID interface with 64-byte output reports).
    /// Windows only; elsewhere it never finds a device. Not thread-safe: use from one thread.
    /// </summary>
    public sealed class FanatecLeds : IDisposable
    {
        public const ushort FanatecVid = 0x0EB7;
        SafeFileHandle handle, disp;
        int outLen, dispLen;
        byte dispId = 1;
        bool dispMain;
        public bool Found { get { return handle != null && !handle.IsInvalid; } }
        /// <summary>An interface with the short output report the display command goes to was found (whether the wheel shows it is another matter).</summary>
        public bool DisplayFound { get { return disp != null && !disp.IsInvalid; } }
        public string DeviceInfo { get; private set; }

        public bool Open()
        {
            Close();
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            try
            {
                foreach (var p in FanatecHidPaths())
                {
                    var h = CreateFile(p, GENERIC_READ | GENERIC_WRITE, SHARE_RW, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    if (h.IsInvalid) continue;
                    int len = OutputLength(h);
                    if (len >= 64 && handle == null)
                    {
                        handle = h; outLen = len;
                        int pid = p.IndexOf("pid_", StringComparison.OrdinalIgnoreCase);
                        DeviceInfo = "Fanatec device" + (pid >= 0 && pid + 8 <= p.Length ? " PID " + p.Substring(pid + 4, 4).ToUpperInvariant() : "");
                        continue;
                    }
                    // the base's own reports (display): there can be several short ones; on the SRM kit only col01 shows it
                    bool main = p.IndexOf("&col01", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (len >= 8 && len < 64 && (disp == null || (main && !dispMain)))
                    {
                        if (disp != null) disp.Dispose();
                        disp = h; dispLen = len; dispId = 1; dispMain = main;
                        continue;
                    }
                    h.Dispose();
                }
                if (handle != null) return true;
                CloseDisplay();
            }
            catch (Exception) { }
            return false;
        }

        /// <summary>Sends the 9 rev LED colours. False (and closed) if the wheel is gone.</summary>
        public bool Send(ushort[] colours) { return Write(0x00, colours, ShiftLights.Count); }

        /// <summary>Sends the 6 side (flag) LED colours (SideLights order). False (and closed) if the wheel is gone.</summary>
        public bool SendSide(ushort[] colours) { return Write(0x01, SideToWheel(colours), SideLights.Count); }

        /// <summary>
        /// SideLights order (left top..bottom, right top..bottom) to the wheel's order. On the Formula V2 the wheel counts
        /// right bottom..top, then left bottom..top, i.e. exactly the reverse.
        /// </summary>
        public static ushort[] SideToWheel(ushort[] c)
        {
            var w = new ushort[SideLights.Count];
            for (int i = 0; i < SideLights.Count && i < c.Length; i++) w[SideLights.Count - 1 - i] = c[i];
            return w;
        }

        bool Write(byte which, ushort[] colours, int count)
        {
            if (!Found) return false;
            var b = new byte[outLen];
            b[0] = 0xFF; b[1] = 0x01; b[2] = which;
            for (int i = 0; i < count && i < colours.Length; i++)
            {
                b[3 + 2 * i] = (byte)(colours[i] >> 8);
                b[4 + 2 * i] = (byte)(colours[i] & 0xFF);
            }
            int n;
            try
            {
                if (WriteFile(handle, b, b.Length, out n, IntPtr.Zero)) return true;
                if (HidD_SetOutputReport(handle, b, b.Length)) return true;
            }
            catch (Exception) { }
            Close();
            return false;
        }

        /// <summary>Shows up to 3 characters on the wheel's display (blank = ""). False if there is no display interface.</summary>
        public bool SendDisplay(string text)
        {
            if (!DisplayFound) return false;
            byte[] seg = Display7.Encode(text);
            // the report id comes first; it is 1 on the wheel bases, try 0 (no report id) if 1 is refused
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var b = new byte[dispLen];
                int o = 0;
                b[o++] = dispId;
                b[o++] = 0xF8; b[o++] = 0x09; b[o++] = 0x01; b[o++] = 0x02;
                for (int i = 0; i < 3 && o < b.Length; i++) b[o++] = seg[i];
                int n;
                try
                {
                    if (WriteFile(disp, b, b.Length, out n, IntPtr.Zero)) return true;
                    if (HidD_SetOutputReport(disp, b, b.Length)) return true;
                }
                catch (Exception) { }
                dispId = (byte)(dispId == 1 ? 0 : 1);
            }
            CloseDisplay();
            return false;
        }

        void CloseDisplay()
        {
            var d = disp; disp = null; dispMain = false;
            if (d != null) try { d.Dispose(); } catch (Exception) { }
        }

        public void Close()
        {
            var h = handle; handle = null;
            if (h != null) try { h.Dispose(); } catch (Exception) { }
            CloseDisplay();
        }

        public void Dispose() { Close(); }

        // ---- Windows HID ----
        static List<string> FanatecHidPaths()
        {
            var list = new List<string>();
            Guid hid; HidD_GetHidGuid(out hid);
            IntPtr set = SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;
            try
            {
                for (int i = 0; i < 512; i++)
                {
                    var d = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref d)) break;
                    int need;
                    SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out need, IntPtr.Zero);
                    if (need <= 0 || need > 4096) continue;
                    IntPtr buf = Marshal.AllocHGlobal(need);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref d, buf, need, out need, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
                        // only Fanatec devices are opened at all: the vendor id is part of the path
                        if (path != null && path.IndexOf("vid_0eb7", StringComparison.OrdinalIgnoreCase) >= 0) list.Add(path);
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        static int OutputLength(SafeFileHandle h)
        {
            IntPtr pp;
            if (!HidD_GetPreparsedData(h, out pp)) return 0;
            try { var caps = new HIDP_CAPS(); HidP_GetCaps(pp, ref caps); return caps.OutputReportByteLength; }
            finally { HidD_FreePreparsedData(pp); }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices,
                          NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices,
                          NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
        }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, ref HIDP_CAPS c);
        [DllImport("hid.dll")] static extern bool HidD_SetOutputReport(SafeFileHandle h, byte[] b, int len);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, int size, out int req, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, byte[] b, int n, out int written, IntPtr ov);
        const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000, SHARE_RW = 3, OPEN_EXISTING = 3;
        const int DIGCF_PRESENT = 2, DIGCF_DEVICEINTERFACE = 0x10;
    }
}
