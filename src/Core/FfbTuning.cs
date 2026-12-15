// Strength settings of the telemetry effects (overall strength plus one gain per effect), and the
// list of Gran Turismo 7 cars that tells a racing car (Gr.1-Gr.4) from a road car.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace GimxCockpit.Core
{
    /// <summary>Overall strength (0..1), one gain per effect (0..2) and the strength of GT7's own force feedback.</summary>
    public sealed class FfbTuning
    {
        /// <summary>Keys in the order they are saved. "strength" is the overall strength, the others are effect gains.</summary>
        public static readonly string[] Keys = { "strength", "engine", "rev", "spin", "lock", "kerb", "shift", "impact", "game" };

        public double Strength = 0.35, Engine = 1, Rev = 1, Spin = 1, Lock = 1, Kerb = 1, Shift = 1, Impact = 1;
        /// <summary>Strength of GT7's own force feedback (1 = as the game sends it), applied live by gimx.exe.</summary>
        public double Game = 1;
        public const double GameMin = 0.25, GameMax = 1.5;

        public FfbTuning Clone() { return (FfbTuning)MemberwiseClone(); }

        public double Get(string key)
        {
            switch (key)
            {
                case "strength": return Strength;
                case "engine": return Engine;
                case "rev": return Rev;
                case "spin": return Spin;
                case "lock": return Lock;
                case "kerb": return Kerb;
                case "shift": return Shift;
                case "impact": return Impact;
                case "game": return Game;
            }
            throw new ArgumentException("unknown key " + key);
        }

        public void Set(string key, double v)
        {
            v = key == "strength" ? Math.Max(0, Math.Min(1, v)) : key == "game" ? Math.Max(GameMin, Math.Min(GameMax, v)) : Math.Max(0, Math.Min(2, v));
            switch (key)
            {
                case "strength": Strength = v; break;
                case "engine": Engine = v; break;
                case "rev": Rev = v; break;
                case "spin": Spin = v; break;
                case "lock": Lock = v; break;
                case "kerb": Kerb = v; break;
                case "shift": Shift = v; break;
                case "impact": Impact = v; break;
                case "game": Game = v; break;
                default: throw new ArgumentException("unknown key " + key);
            }
        }

        /// <summary>"0.35,1.00,…" in the order of <see cref="Keys"/>.</summary>
        public string Format()
        {
            var parts = new string[Keys.Length];
            for (int i = 0; i < Keys.Length; i++) parts[i] = Get(Keys[i]).ToString("0.00", CultureInfo.InvariantCulture);
            return string.Join(",", parts);
        }

        /// <summary>Reads <see cref="Format"/>'s text; missing or broken values keep the given defaults.</summary>
        public static FfbTuning Parse(string text, FfbTuning defaults)
        {
            var t = defaults.Clone();
            var parts = (text ?? "").Split(',');
            for (int i = 0; i < Keys.Length && i < parts.Length; i++)
            {
                double v;
                if (double.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) t.Set(Keys[i], v);
            }
            return t;
        }

        public bool SameAs(FfbTuning o)
        {
            foreach (var k in Keys) if (Math.Abs(Get(k) - o.Get(k)) > 0.004) return false;
            return true;
        }
    }

    /// <summary>
    /// GT7 cars by the id GT7 sends in its telemetry: name and racing group. Built into the app from the
    /// gt7info database (assets/gt7-cars.tsv). Cars newer than the list are unknown and count as road cars.
    /// </summary>
    public static class CarDb
    {
        sealed class Car { public string Group, Name; }
        static Dictionary<int, Car> cars;
        static readonly object gate = new object();

        static Dictionary<int, Car> All()
        {
            lock (gate)
            {
                if (cars != null) return cars;
                var d = new Dictionary<int, Car>();
                try
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("GimxCockpit.gt7-cars.tsv"))
                        if (s != null) Load(new StreamReader(s), d);
                }
                catch (Exception) { }
                cars = d;
                return cars;
            }
        }

        /// <summary>Reads the tab-separated list (id, group, name); for tests and for the embedded file.</summary>
        public static void Load(TextReader r, IDictionary<int, string[]> into)
        {
            var d = new Dictionary<int, Car>();
            Load(r, d);
            foreach (var kv in d) into[kv.Key] = new[] { kv.Value.Group, kv.Value.Name };
        }

        static void Load(TextReader r, Dictionary<int, Car> d)
        {
            string line;
            while ((line = r.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var p = line.Split('\t');
                int id;
                if (p.Length < 3 || !int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) continue;
                d[id] = new Car { Group = p[1].Trim(), Name = p[2].Trim() };
            }
        }

        public static int Count { get { return All().Count; } }

        /// <summary>The car's name, or "Car #id" for a car the list doesn't know.</summary>
        public static string Name(int id)
        {
            Car c;
            return All().TryGetValue(id, out c) && c.Name.Length > 0 ? c.Name : "Car #" + id;
        }

        /// <summary>"Gr.1" … "Gr.4" for a racing car of those groups, otherwise null.</summary>
        public static string RaceGroup(int id)
        {
            Car c;
            if (id <= 0 || !All().TryGetValue(id, out c)) return null;
            return c.Group == "1" || c.Group == "2" || c.Group == "3" || c.Group == "4" ? "Gr." + c.Group : null;
        }

        public static bool IsRaceCar(int id) { return RaceGroup(id) != null; }

        /// <summary>All Gr.1-Gr.4 cars, sorted by group and name.</summary>
        public static List<int> RaceCars()
        {
            return All().Keys.Where(IsRaceCar).OrderBy(id => RaceGroup(id)).ThenBy(id => Name(id), StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
