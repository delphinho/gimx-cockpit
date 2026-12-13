// Lap times from GT7 telemetry: GT7 sends only the last and the best lap time, so the running time of the
// current lap is measured here (from the moment the lap counter goes up, without time in pause).
using System;
using System.Collections.Generic;

namespace GimxCockpit.Core
{
    public sealed class LapTimer
    {
        public sealed class Lap { public int Number; public int Ms; }

        readonly object gate = new object();
        readonly List<Lap> laps = new List<Lap>();
        bool init, prevPaused;
        int prevLap, prevLast;
        double lapStart = double.NaN, lastNow = double.NaN;
        public int CurrentLap { get; private set; }
        public int TotalLaps { get; private set; }

        /// <summary>Call for every packet (or tick) with the latest telemetry; now = seconds on any steady clock.</summary>
        public void Update(bool connected, Telemetry t, double now)
        {
            double dt = double.IsNaN(lastNow) ? 0 : now - lastNow;
            lastNow = now;
            if (!connected) return;
            lock (gate)
            {
                if (!init || t.Lap < prevLap)
                {
                    // first data, or the race was restarted (counter went back): start over
                    if (init) laps.Clear();
                    init = true; prevLap = t.Lap; prevLast = t.LastLapMs; lapStart = double.NaN;
                    CurrentLap = t.Lap; TotalLaps = t.TotalLaps;
                    return;
                }
                // time in pause or loading doesn't count
                if (prevPaused && !double.IsNaN(lapStart)) lapStart += dt;
                prevPaused = (t.Flags & (Telemetry.FlagPaused | Telemetry.FlagLoading)) != 0;
                if (t.Lap > prevLap) { lapStart = t.Lap >= 1 ? now : double.NaN; prevLap = t.Lap; }
                if (t.LastLapMs != prevLast && t.LastLapMs > 0)
                {
                    int n = laps.Count > 0 ? laps[laps.Count - 1].Number + 1 : Math.Max(1, t.Lap - 1);
                    laps.Add(new Lap { Number = n, Ms = t.LastLapMs });
                    if (laps.Count > 200) laps.RemoveAt(0);
                }
                prevLast = t.LastLapMs;
                CurrentLap = t.Lap; TotalLaps = t.TotalLaps;
                lastSeen = now;
            }
        }
        double lastSeen = double.NaN;

        /// <summary>The completed laps, newest first.</summary>
        public List<Lap> Completed()
        {
            lock (gate) { var l = new List<Lap>(laps); l.Reverse(); return l; }
        }

        /// <summary>The best completed lap in ms, 0 if none.</summary>
        public int BestMs()
        {
            lock (gate) { int b = 0; foreach (var l in laps) if (b == 0 || l.Ms < b) b = l.Ms; return b; }
        }

        /// <summary>Running time of the current lap in seconds at the given time, NaN before the first lap started.</summary>
        public double Running(double now)
        {
            lock (gate) return double.IsNaN(lapStart) ? double.NaN : Math.Max(0, (double.IsNaN(lastSeen) ? now : Math.Min(now, lastSeen + 1)) - lapStart);
        }

        public static string Format(int ms)
        {
            if (ms <= 0) return "–";
            int m = ms / 60000; double s = (ms % 60000) / 1000.0;
            return m + ":" + s.ToString("00.000", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
