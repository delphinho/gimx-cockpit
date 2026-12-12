using System;
using System.Collections.Generic;
using System.IO;
using GimxCockpit.Core;

namespace GimxCockpit.UI
{
    /// <summary>Everything the pages share.</summary>
    sealed class AppState
    {
        public AppSettings Settings;
        public InputManager Input = new InputManager();
        public GimxRunner Runner = new GimxRunner();

        public TelemetryService Telemetry;

        /// <summary>Create and start the app-wide telemetry/FFB service once Settings is set.</summary>
        public void StartServices()
        {
            if (Telemetry == null)
            {
                Telemetry = new TelemetryService(Settings, delegate { return GimxRunning; });
                Telemetry.Start();
            }
        }

        /// <summary>Current raw value of an emulated control (button/axis) as GIMX reports it; 0 if unknown.</summary>
        public int EmulatedButton(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            var axes = EmulatedAxes;   // replaced wholesale by the log reader; a stale read is harmless
            int v;
            return axes != null && axes.TryGetValue(name, out v) ? v : 0;
        }

        public GimxProfile Profile;
        public bool ProfileDirty;
        public event Action ProfileChanged;   // another profile was loaded / created
        public event Action ProfileEdited;    // something in the profile changed

        // live data from gimx
        public Dictionary<string, int> EmulatedAxes = new Dictionary<string, int>();
        public int? ConstantForce;
        public DateTime LastForceFeedback;
        public int? RequestedRange;
        public bool RangeScaled;          // the improved gimx scales the steering
        public DateTime? LastConnectionLoss;
        public string LastConnectionLossText;

        public readonly List<GimxLine> Log = new List<GimxLine>();
        public event Action<GimxLine> LogAdded;

        public bool GimxRunning { get { return Runner.State != RunnerState.Stopped; } }

        public string ConfigDir { get { return GimxPaths.FindConfigDir(Settings.ConfigDir); } }
        public string GimxExe { get { return GimxPaths.FindGimx(Settings.GimxExe); } }

        public EmulatedWheel Wheel
        {
            get { return (Profile == null ? null : EmulatedWheel.Find(Profile.ControllerType)) ?? EmulatedWheel.All[0]; }
        }

        public void AddLog(GimxLine line)
        {
            Log.Add(line);
            if (Log.Count > 20000) Log.RemoveRange(0, 5000);
            if (LogAdded != null) LogAdded(line);
        }

        public void AddLog(string text, LineKind kind)
        {
            AddLog(new GimxLine { Time = DateTime.Now, Text = text, Kind = kind });
        }

        public void LoadProfile(string fileName)
        {
            string path = Path.Combine(ConfigDir, fileName);
            Profile = GimxProfile.Load(path);
            ProfileDirty = false;
            Settings.Profile = fileName;
            Settings.Save();
            if (ProfileChanged != null) ProfileChanged();
        }

        public void NewProfile(string fileName)
        {
            Directory.CreateDirectory(ConfigDir);
            Profile = GimxProfile.CreateNew(Path.Combine(ConfigDir, fileName));
            ProfileDirty = true;
            Settings.Profile = fileName;
            Settings.Save();
            if (ProfileChanged != null) ProfileChanged();
        }

        public void SaveProfile()
        {
            if (Profile == null) return;
            Directory.CreateDirectory(ConfigDir);
            Profile.Save();
            ProfileDirty = false;
            Settings.Profile = Path.GetFileName(Profile.FilePath);
            Settings.Save();
            if (ProfileEdited != null) ProfileEdited();
        }

        public void MarkEdited()
        {
            ProfileDirty = true;
            if (ProfileEdited != null) ProfileEdited();
        }

        int BaseRange { get { return Profile != null ? Profile.ForceFeedback.WheelRange : 0; } }

        /// <summary>Range of the emulated wheel in the game (requested by the game, 900° by default).</summary>
        public double GameRange { get { return RequestedRange ?? 900; } }

        /// <summary>
        /// While gimx runs: angle of your wheel base. gimx reports the wheel value before the scaling,
        /// so with a known base range it is the real angle.
        /// </summary>
        public double? RunningPhysicalAngle()
        {
            int v;
            if (!EmulatedAxes.TryGetValue("wheel", out v)) v = 0;
            if (BaseRange <= 0) return null;
            return (double)v / Wheel.WheelMax * BaseRange / 2;
        }

        /// <summary>The game wants more degrees than the wheel base turns: gimx stretches the steering.</summary>
        public bool GameStretched { get { return RangeScaled && BaseRange > 0 && GameRange > BaseRange; } }

        /// <summary>While gimx runs: angle the game receives.</summary>
        public double GameWheelAngle()
        {
            int v;
            if (!EmulatedAxes.TryGetValue("wheel", out v)) v = 0;
            double half = GameRange / 2;
            if (RangeScaled && BaseRange > 0 && GameStretched)
            {
                // the game wants more than the wheel base: full lock of the base is full lock in the game
                return Math.Max(-half, Math.Min(half, (double)v / Wheel.WheelMax * half));
            }
            if (RangeScaled && BaseRange > 0)
            {
                // 1:1, but never beyond the game's lock
                double a = (double)v / Wheel.WheelMax * BaseRange / 2;
                return Math.Max(-half, Math.Min(half, a));
            }
            // no scaling: the full wheel base range is squeezed into the game's range
            return Math.Max(-half, Math.Min(half, (double)v / Wheel.WheelMax * half));
        }

        /// <summary>Wheel angle of the physical wheel (needs the wheel base range).</summary>
        public double? PhysicalWheelAngle()
        {
            if (Profile == null || Profile.Wheel.Input == null) return null;
            var raw = Input.AxisValue(Profile.Wheel.Input);
            if (!raw.HasValue) return null;
            double range = Profile.ForceFeedback.WheelRange > 0 ? Profile.ForceFeedback.WheelRange : 900;
            return raw.Value / 32767.0 * range / 2 * (Profile.Wheel.Invert ? -1 : 1);
        }

        /// <summary>Pedal 0..1 from the physical pedal with its calibration.</summary>
        public double? PhysicalPedal(AxisMapping m)
        {
            if (m == null || m.Input == null) return null;
            var raw = Input.AxisValue(m.Input);
            if (!raw.HasValue) return null;
            if (m.Calibration == null) return (raw.Value + 32768) / 65535.0; // uncalibrated: raw position
            int lv, hv, lc, hc;
            m.Calibration.ToCorrection(out lv, out hv, out lc, out hc);
            return Math.Max(0, Math.Min(1, PedalCalibration.Apply(raw.Value, lv, hv, lc, hc) / 32767.0));
        }

        public double EmulatedPedal(string name)
        {
            int v;
            if (!EmulatedAxes.TryGetValue(name, out v)) return 0;
            return Math.Max(0, Math.Min(1, (double)v / Wheel.PedalMaxUnsigned));
        }

        public static string Describe(InputRef r, bool axis)
        {
            if (r == null) return "not assigned";
            return r.DeviceName + (r.DeviceId > 0 ? " (" + (r.DeviceId + 1) + ")" : "") + (axis ? ", axis " : ", button ") + (r.Index + 1);
        }
    }
}
