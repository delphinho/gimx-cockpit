using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GimxCockpit.Core
{
    /// <summary>Simple key=value settings file in %APPDATA%\GimxCockpit\settings.txt.</summary>
    public sealed class AppSettings
    {
        public string GimxExe = "";
        public string ConfigDir = "";
        public string Profile = "";
        public string Port = "";
        public bool AutoRestart = true;
        public bool ShowForceFeedback = true;
        public int RestartDelaySeconds = 3;
        public string Ps5Ip = "";                 // for GT7 telemetry (optional)
        public bool TelemetryEnrichFfb = false;   // enrich force feedback with telemetry (stage 3)
        public double FfbStrength = 0.35;         // overall strength of the telemetry effects (0..1)
        // per-effect strength multipliers (0..2, 1 = neutral)
        public double FfbGainEngine = 1.0;
        public double FfbGainRev = 1.0;
        public double FfbGainSpin = 1.0;
        public double FfbGainLock = 1.0;
        public double FfbGainKerb = 1.0;
        public double FfbGainShift = 1.0;
        public double FfbGainImpact = 1.0;
        public double FfbGame = 1.0;              // strength of GT7's own force feedback, standard for every car
        // effect strengths of single racing cars (Gr.1-Gr.4), by GT7 car id; all other cars use the fields above
        public bool PerCarFfb = true;
        public bool AlsoChangeStandard = false;
        public bool CheckUpdates = true;
        public bool WheelShiftLights = true;      // GT7's shift lights on the rev LEDs of a Fanatec wheel on this PC
        public readonly LedConfig Leds = new LedConfig();   // the other LED effects (side LEDs) and all LED colours
        public readonly Dictionary<int, FfbTuning> CarTunings = new Dictionary<int, FfbTuning>();
        readonly object tuningGate = new object();
        public InputRef FfbToggleButton;           // wheel button that toggles the telemetry effects, null = none
        public InputRef ReconnectButton;   // wheel button that restarts GIMX (held ~1 s), null = none

        public string FilePath { get; private set; }

        public static string DefaultFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GimxCockpit");
        }

        public static AppSettings Load(string path = null)
        {
            var s = new AppSettings { FilePath = path ?? Path.Combine(DefaultFolder(), "settings.txt") };
            if (!File.Exists(s.FilePath)) return s;
            foreach (var raw in File.ReadAllLines(s.FilePath))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "gimx_exe": s.GimxExe = v; break;
                    case "config_dir": s.ConfigDir = v; break;
                    case "profile": s.Profile = v; break;
                    case "port": s.Port = v; break;
                    case "auto_restart": s.AutoRestart = v == "1"; break;
                    case "show_force_feedback": s.ShowForceFeedback = v == "1"; break;
                    case "reconnect_button": s.ReconnectButton = ParseRef(v); break;
                    case "ps5_ip": s.Ps5Ip = v; break;
                    case "telemetry_enrich_ffb": s.TelemetryEnrichFfb = v == "1"; break;
                    case "ffb_toggle_button": s.FfbToggleButton = ParseRef(v); break;
                    case "ffb_strength":
                        double fs; if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fs)) s.FfbStrength = Math.Max(0, Math.Min(1, fs));
                        break;
                    case "ffb_gain_engine": s.FfbGainEngine = ParseGain(v); break;
                    case "ffb_gain_rev": s.FfbGainRev = ParseGain(v); break;
                    case "ffb_gain_spin": s.FfbGainSpin = ParseGain(v); break;
                    case "ffb_gain_lock": s.FfbGainLock = ParseGain(v); break;
                    case "ffb_gain_kerb": s.FfbGainKerb = ParseGain(v); break;
                    case "ffb_gain_shift": s.FfbGainShift = ParseGain(v); break;
                    case "ffb_gain_impact": s.FfbGainImpact = ParseGain(v); break;
                    case "ffb_game":
                        double fg; if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out fg)) s.FfbGame = Math.Max(FfbTuning.GameMin, Math.Min(FfbTuning.GameMax, fg));
                        break;
                    case "per_car_ffb": s.PerCarFfb = v != "0"; break;
                    case "also_change_standard": s.AlsoChangeStandard = v == "1"; break;
                    case "check_updates": s.CheckUpdates = v != "0"; break;
                    case "wheel_shift_lights": s.WheelShiftLights = v != "0"; break;
                    case "restart_delay":
                        int d; if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out d)) s.RestartDelaySeconds = Math.Max(1, Math.Min(60, d));
                        break;
                    default:
                        if (s.Leds.Parse(k, v)) break;
                        int car;
                        if (k.StartsWith("car_", StringComparison.Ordinal)
                            && int.TryParse(k.Substring(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out car) && car > 0)
                            s.CarTunings[car] = FfbTuning.Parse(v, s.StandardTuning());
                        break;
                }
            }
            return s;
        }

        static double ParseGain(string v)
        {
            double g;
            return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out g) ? Math.Max(0, Math.Min(2, g)) : 1.0;
        }

        // "deviceId|index|device name"
        static string FormatRef(InputRef r)
        {
            return r == null ? "" : r.DeviceId.ToString(CultureInfo.InvariantCulture) + "|" + r.Index.ToString(CultureInfo.InvariantCulture) + "|" + r.DeviceName;
        }

        static InputRef ParseRef(string v)
        {
            var parts = v.Split(new[] { '|' }, 3);
            int id, index;
            if (parts.Length != 3 || parts[2].Length == 0
                || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out index)) return null;
            return new InputRef { DeviceName = parts[2], DeviceId = id, Index = index };
        }

        // ---- effect strengths: your standard settings, or a racing car's own ----

        /// <summary>The standard effect strengths (used for road cars and whenever per-car settings are off).</summary>
        public FfbTuning StandardTuning()
        {
            return new FfbTuning { Strength = FfbStrength, Engine = FfbGainEngine, Rev = FfbGainRev, Spin = FfbGainSpin,
                                   Lock = FfbGainLock, Kerb = FfbGainKerb, Shift = FfbGainShift, Impact = FfbGainImpact, Game = FfbGame };
        }

        void SetStandard(string key, double v)
        {
            var t = StandardTuning(); t.Set(key, v);
            FfbStrength = t.Strength; FfbGainEngine = t.Engine; FfbGainRev = t.Rev; FfbGainSpin = t.Spin;
            FfbGainLock = t.Lock; FfbGainKerb = t.Kerb; FfbGainShift = t.Shift; FfbGainImpact = t.Impact; FfbGame = t.Game;
        }

        /// <summary>The car whose own settings apply: the given car if it is a Gr.1-Gr.4 car and per-car settings are on, else 0.</summary>
        public int TuningCar(int carId)
        {
            return PerCarFfb && CarDb.IsRaceCar(carId) ? carId : 0;
        }

        /// <summary>True if this car has saved settings of its own that apply now.</summary>
        public bool HasOwnTuning(int carId)
        {
            int k = TuningCar(carId);
            lock (tuningGate) return k != 0 && CarTunings.ContainsKey(k);
        }

        /// <summary>The strengths that apply while driving this car (a copy).</summary>
        public FfbTuning EffectiveTuning(int carId)
        {
            int k = TuningCar(carId);
            FfbTuning t;
            lock (tuningGate) if (k != 0 && CarTunings.TryGetValue(k, out t)) return t.Clone();
            return StandardTuning();
        }

        /// <summary>Changes one strength for this car: a racing car gets (or keeps) its own settings, any other car changes
        /// the standard ones. With <see cref="AlsoChangeStandard"/> a racing car's change goes into the standard settings too.</summary>
        public void SetTuning(int carId, string key, double v)
        {
            int k = TuningCar(carId);
            if (k == 0 || AlsoChangeStandard) SetStandard(key, v);
            if (k == 0) return;
            lock (tuningGate)
            {
                FfbTuning t;
                if (!CarTunings.TryGetValue(k, out t)) { t = StandardTuning(); CarTunings[k] = t; }
                t.Set(key, v);
            }
        }

        /// <summary>Forgets a car's own settings; it uses the standard ones again.</summary>
        public void ForgetCar(int carId)
        {
            lock (tuningGate) CarTunings.Remove(carId);
        }

        /// <summary>Car ids with their own settings, sorted by name.</summary>
        public List<int> SavedCars()
        {
            lock (tuningGate) return CarTunings.Keys.OrderBy(id => CarDb.Name(id), StringComparer.OrdinalIgnoreCase).ToList();
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            var lines = new List<string>
            {
                "gimx_exe=" + GimxExe,
                "config_dir=" + ConfigDir,
                "profile=" + Profile,
                "port=" + Port,
                "auto_restart=" + (AutoRestart ? "1" : "0"),
                "show_force_feedback=" + (ShowForceFeedback ? "1" : "0"),
                "restart_delay=" + RestartDelaySeconds.ToString(CultureInfo.InvariantCulture),
                "reconnect_button=" + FormatRef(ReconnectButton),
                "ps5_ip=" + Ps5Ip,
                "telemetry_enrich_ffb=" + (TelemetryEnrichFfb ? "1" : "0"),
                "ffb_toggle_button=" + FormatRef(FfbToggleButton),
                "ffb_strength=" + FfbStrength.ToString("0.00", CultureInfo.InvariantCulture),
                "ffb_gain_engine=" + FfbGainEngine.ToString("0.00", CultureInfo.InvariantCulture),
                "ffb_gain_rev=" + FfbGainRev.ToString("0.00", CultureInfo.InvariantCulture),
                "ffb_gain_spin=" + FfbGainSpin.ToString("0.00", CultureInfo.InvariantCulture),
                "ffb_gain_lock=" + FfbGainLock.ToString("0.00", CultureInfo.InvariantCulture),
                "ffb_gain_kerb=" + FfbGainKerb.ToString("0.00", CultureInfo.InvariantCulture),
                "ffb_gain_shift=" + FfbGainShift.ToString("0.00", CultureInfo.InvariantCulture),
                "ffb_gain_impact=" + FfbGainImpact.ToString("0.00", CultureInfo.InvariantCulture),
                "ffb_game=" + FfbGame.ToString("0.00", CultureInfo.InvariantCulture),
                "per_car_ffb=" + (PerCarFfb ? "1" : "0"),
                "also_change_standard=" + (AlsoChangeStandard ? "1" : "0"),
                "check_updates=" + (CheckUpdates ? "1" : "0"),
                "wheel_shift_lights=" + (WheelShiftLights ? "1" : "0"),
            };
            lines.AddRange(Leds.Format());
            lock (tuningGate)
                foreach (var kv in CarTunings.OrderBy(kv => kv.Key))
                    lines.Add("car_" + kv.Key.ToString(CultureInfo.InvariantCulture) + "=" + kv.Value.Format());
            File.WriteAllLines(FilePath, lines);
        }
    }

    public static class GimxPaths
    {
        /// <summary>Usual install folders of GIMX on Windows.</summary>
        public static IEnumerable<string> CandidateExes()
        {
            var bases = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                @"C:\Program Files", @"C:\Program Files (x86)",
            };
            foreach (var b in bases.Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase))
                yield return Path.Combine(b, "GIMX", "gimx.exe");
        }

        /// <summary>gimx.exe shipped next to GIMX Cockpit (the improved build).</summary>
        public static string BundledExe()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "gimx.exe");
        }

        public static bool IsInstalledGimx(string path)
        {
            return CandidateExes().Any(c => string.Equals(Path.GetFullPath(c), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase));
        }

        public static string FindGimx(string configured)
        {
            // 1. a gimx.exe the user chose on purpose (not the standard installation)
            if (!string.IsNullOrEmpty(configured) && File.Exists(configured) && !IsInstalledGimx(configured)) return configured;
            // 2. the improved gimx.exe shipped with the app
            if (File.Exists(BundledExe())) return BundledExe();
            // 3. the standard GIMX installation
            if (!string.IsNullOrEmpty(configured) && File.Exists(configured)) return configured;
            return CandidateExes().FirstOrDefault(File.Exists) ?? "";
        }

        /// <summary>GIMX keeps its configurations in %APPDATA%\gimx\config.</summary>
        public static string DefaultConfigDir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "gimx", "config");
        }

        public static string FindConfigDir(string configured)
        {
            if (!string.IsNullOrEmpty(configured) && Directory.Exists(configured)) return configured;
            return DefaultConfigDir();
        }

        public static string[] ListProfiles(string configDir)
        {
            if (!Directory.Exists(configDir)) return new string[0];
            return Directory.GetFiles(configDir, "*.xml").Select(Path.GetFileName)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>Command line arguments for gimx.exe, like gimx-launcher builds them.</summary>
        public static string BuildArguments(string port, string profileFile, bool forceFeedbackDebug)
        {
            // --force-updates: send a report every period even without input changes,
            // like the GIMX launcher setup that works with the Brook adapter
            var args = "--status --nograb --force-updates --config \"" + profileFile + "\" --port " + port;
            if (forceFeedbackDebug) args += " --debug.haptic";
            return args;
        }
    }
}
