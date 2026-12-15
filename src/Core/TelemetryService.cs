// App-wide telemetry + force-feedback service.
// Owns the GT7 receiver and the effect sender, and runs a background loop (~100 Hz) that streams
// effect parameters to gimx.exe whenever the feature is on and GIMX is running — independent of which
// page is open, so the effects work while you drive and never look at the Cockpit.
using System;
using System.Threading;

namespace GimxCockpit.Core
{
    public sealed class TelemetryService
    {
        public readonly TelemetryReceiver Rx = new TelemetryReceiver();
        readonly FfbEffectSender ffb = new FfbEffectSender();
        readonly AppSettings settings;
        readonly Func<bool> gimxRunning;

        public volatile bool DisplayWanted;   // a GT7 page (Dashboard, GT7 FFB, Wheel LEDs) is shown and wants live data
        public volatile bool FfbTest;
        // test of one effect on its own (key as in FfbTuning.Keys), for a few seconds, without driving
        volatile string testEffect;
        DateTime testStart, testUntil;
        public const double EffectTestSeconds = 3.0;
        static readonly double ImpactDecay = new EffectSettings().ImpactDecay;   // same die-away as the real effect
        public string TestEffect { get { return testEffect; } }
        public const double ImpactTestSeconds = 0.8;     // one hit, exactly as while driving, then it has died away
        public void StartEffectTest(string key)
        {
            testStart = DateTime.UtcNow;
            testUntil = testStart.AddSeconds(key == "impact" ? ImpactTestSeconds : EffectTestSeconds);
            testEffect = key;
        }
        public void StopEffectTest() { testEffect = null; }         // diagnostic fixed test vibration
        public long FfbPacketsSent;

        // ---- shift lights on a Fanatec wheel (used from the service thread only) ----
        readonly FanatecLeds leds = new FanatecLeds();
        readonly SideLights side = new SideLights();
        ushort[] lastLeds, lastSide;
        DateTime nextLedScan = DateTime.MinValue, lastLedSend = DateTime.MinValue, ledTestStart = DateTime.MinValue;
        readonly System.Diagnostics.Stopwatch ledClock = System.Diagnostics.Stopwatch.StartNew();
        volatile string ledTest;                       // effect being tested on the LEDs, null = none
        public volatile bool LedFound;                 // a Fanatec wheel with LEDs is connected
        public volatile string LedDevice = "";
        public int FuelLevel { get { return side.FuelLevel; } }
        public double FuelLapsLeft { get { return side.FuelLapsLeft; } }
        /// <summary>Shows one LED effect for a few seconds: rev, lock, spin, fuel, lastlap, finish, laptime, or order (which side LED is which).</summary>
        public void StartLedTest(string effect) { ledTestStart = DateTime.UtcNow; ledTest = effect; }
        public void StopLedTest() { ledTest = null; }
        public string LedTest { get { return ledTest; } }
        bool LedsWanted { get { return settings != null && (settings.WheelShiftLights || settings.Leds.AnySideOn || settings.Leds.Gear); } }
        string lastDisplay;
        /// <summary>What the wheel's LEDs and display show right now (BGR565; also computed without a wheel, for the screen).</summary>
        public volatile ushort[] PreviewRev = new ushort[ShiftLights.Count], PreviewSide = new ushort[SideLights.Count];
        public volatile string PreviewDisplay = "";
        /// <summary>Fuel per lap measured over the last laps (NaN before the first full lap).</summary>
        public double FuelPerLap { get { return side.FuelPerLap; } }
        /// <summary>Completed laps and the running lap time.</summary>
        public readonly LapTimer Laps = new LapTimer();
        /// <summary>The clock Laps runs on (seconds).</summary>
        public double Clock { get { return ledClock.Elapsed.TotalSeconds; } }
        public volatile bool DisplayFound;             // the wheel base's interface for the display command was found

        Thread loop;
        volatile bool stop;

        public TelemetryService(AppSettings settings, Func<bool> gimxRunning)
        {
            this.settings = settings;
            this.gimxRunning = gimxRunning;
        }

        int lastCar;
        /// <summary>The strength of GT7's own force feedback that is sent to gimx.exe right now (1 = unchanged).</summary>
        public volatile float GameGain = 1f;

        public bool FfbEnabled
        {
            get { return settings.TelemetryEnrichFfb; }
            set { settings.TelemetryEnrichFfb = value; settings.Save(); }
        }

        public void Start()
        {
            if (loop != null) return;
            loop = new Thread(Run) { IsBackground = true, Name = "telemetry-ffb" };
            loop.Start();
        }

        public void Stop()
        {
            stop = true;
            try { ffb.SendOff(); ffb.Close(); } catch (Exception) { }
            try { Rx.Stop(); } catch (Exception) { }
            Thread.Sleep(30);   // let the loop finish its tick before the LEDs are switched off
            try { if (leds.Found) { leds.Send(new ushort[ShiftLights.Count]); leds.SendSide(new ushort[SideLights.Count]); if (lastDisplay != null) leds.SendDisplay(""); } leds.Close(); } catch (Exception) { }
        }

        // the wheel's LEDs: GT7's shift lights on the rev LEDs, the other effects on the side LEDs.
        // Nothing is sent when every LED effect is off, so other software (the Fanatec App) can use the LEDs.
        void UpdateLeds(Telemetry t, Effects e)
        {
            var now = DateTime.UtcNow;
            if (!LedsWanted)
            {
                if (leds.Found)
                {
                    if (lastLeds != null) leds.Send(new ushort[ShiftLights.Count]);
                    if (lastSide != null) leds.SendSide(new ushort[SideLights.Count]);
                    if (lastDisplay != null) leds.SendDisplay("");
                    leds.Close();
                }
                lastLeds = lastSide = null; lastDisplay = null; LedFound = false; DisplayFound = false; ledTest = null;
                PreviewRev = new ushort[ShiftLights.Count]; PreviewSide = new ushort[SideLights.Count]; PreviewDisplay = "";
                return;
            }
            var cfg = settings.Leds;
            double secs = ledClock.Elapsed.TotalSeconds;
            bool live = Rx.Connected && t.Valid;
            ushort[] sc = side.Update(live, t, e, secs, cfg);     // always, so laps and fuel are tracked during a test too
            ushort[] c;
            string test = ledTest;
            ushort[] tr, ts;
            double testT = (now - ledTestStart).TotalSeconds;
            // the gear on the display: blank in menus; null = leave the display alone
            string disp = cfg.Gear ? (live && t.Rpm > 1f ? t.GearText : "") : null;
            if (test == "gear" && testT < Display7.DemoSeconds) { c = new ushort[ShiftLights.Count]; sc = new ushort[SideLights.Count]; disp = Display7.Demo(testT); }
            else if (test != null && test != "gear" && SideLights.Demo(test, testT, cfg, out tr, out ts)) { c = tr; sc = ts; }
            else
            {
                if (test != null) ledTest = null;
                c = settings.WheelShiftLights && live && t.Rpm > 1f
                    ? ShiftLights.Compute(t.Rpm, t.MinAlertRpm, secs, cfg)
                    : new ushort[ShiftLights.Count];
            }
            // what the wheel shows (also without a wheel, for the preview on screen)
            PreviewRev = c; PreviewSide = sc; PreviewDisplay = disp ?? "";

            if (!leds.Found)
            {
                LedFound = false;
                if (now < nextLedScan) return;
                nextLedScan = now.AddSeconds(5);          // look for the wheel again every 5 s (plugged in later, reconnected)
                if (!leds.Open()) return;
                lastLeds = lastSide = null; lastDisplay = null;
                LedDevice = leds.DeviceInfo ?? "";
                DisplayFound = leds.DisplayFound;
            }
            LedFound = true;
            // send on every change, and once a second anyway (in case something else wrote to the LEDs)
            bool refresh = (now - lastLedSend).TotalSeconds >= 1;
            bool ok = true;
            if (refresh || !ShiftLights.Same(c, lastLeds)) { ok = leds.Send(c); if (ok) lastLeds = c; }
            if (ok && (refresh || !ShiftLights.Same(sc, lastSide))) { ok = leds.SendSide(sc); if (ok) lastSide = sc; }
            if (ok && leds.DisplayFound)
            {
                // switched off: blank it once, then leave it alone
                string want = disp ?? (lastDisplay != null ? "" : null);
                if (want != null && (refresh || want != lastDisplay))
                {
                    if (leds.SendDisplay(want)) lastDisplay = disp == null ? null : want;
                    else { lastDisplay = null; DisplayFound = false; }
                }
            }
            if (!ok) { lastLeds = lastSide = null; LedFound = false; nextLedScan = now.AddSeconds(2); }
            else if (refresh) lastLedSend = now;
        }

        static float G(double gain) { return (float)(gain < 0 ? 0 : gain > 2 ? 2 : gain); }

        void Run()
        {
            while (!stop)
            {
                try { Tick(); } catch (Exception) { }
                Thread.Sleep(10);   // ~100 Hz
            }
        }

        void Tick()
        {
            string ip = settings != null ? settings.Ps5Ip : null;
            bool hasIp = !string.IsNullOrEmpty(ip);
            bool ffbOn = settings != null && settings.TelemetryEnrichFfb;
            bool running = gimxRunning != null && gimxRunning();
            // the wheel-button toggle is handled in MainForm (physical input watcher), like the reconnect button

            // the receiver runs while a page needs it, while FFB is on, or while recording
            // (also while GIMX runs: the car decides how strong GT7's own force feedback is)
            bool needRx = hasIp && (DisplayWanted || ffbOn || FfbTest || running || (LedsWanted && LedFound));
            if (needRx && !Rx.Running) Rx.Start(ip);
            else if (!needRx && Rx.Running && !Rx.Recording) Rx.Stop();

            // force feedback output
            Telemetry lt; Effects le;
            Rx.GetLatest(out lt, out le);
            Laps.Update(Rx.Connected && lt.Valid, lt, ledClock.Elapsed.TotalSeconds);
            UpdateLeds(lt, le);
            // the strengths of the car being driven: a Gr.1-Gr.4 car's own, otherwise the standard ones
            FfbTuning tu = settings != null ? settings.EffectiveTuning(lt.Valid ? lt.CarId : 0) : new FfbTuning();
            // GT7's own force feedback: the strength of the car driven last. It stays while the game pauses,
            // loads or shows a menu, so the force doesn't change on its way back to the track.
            if (Rx.Connected && lt.Valid && lt.CarId > 0) lastCar = lt.CarId;
            double game = settings != null ? settings.EffectiveTuning(lastCar).Game : 1.0;
            ffb.GameGain = (float)Math.Max(FfbTuning.GameMin, Math.Min(FfbTuning.GameMax, game));
            GameGain = ffb.GameGain;
            float strength = (float)tu.Strength;
            if (strength < 0f) strength = 0f; if (strength > 1f) strength = 1f;

            string te = testEffect;
            if (te != null && DateTime.UtcNow > testUntil) { testEffect = te = null; ffb.SendOff(); }
            if (te != null)
            {
                // one effect on its own, as it feels while driving: the car's (or the standard) strength and this effect's gain
                double s = (DateTime.UtcNow - testStart).TotalSeconds;
                float g = G(tu.Get(te));
                float engAmp = 0, engHz = 50, rev = 0, spin = 0, lck = 0, krb = 0, sft = 0;
                switch (te)
                {
                    case "engine": engAmp = 0.6f * g; break;
                    case "rev": rev = 0.8f * g; break;
                    case "spin": spin = 0.6f * g; break;
                    case "lock": lck = 0.6f * g; break;
                    case "kerb": krb = (s % 0.45) < 0.12 ? 0.8f * g : 0f; break;                         // a row of kerb hits
                    case "shift": sft = (float)Math.Exp(-(s % 0.8) / 0.12) * g; break;                     // a shift every 0.8 s
                    case "impact": krb = (float)Math.Exp(-s / ImpactDecay) * g; break;                     // one hit, 1:1 as while driving (kerb channel)
                }
                ffb.Send(strength, engAmp, engHz, rev, spin, lck, krb, sft);
                FfbPacketsSent++;
                return;
            }
            if (FfbTest)
            {
                ffb.Send(strength, 0.30f, 25f, 0, 0, 0, 0, 0);   // bounded diagnostic rumble, at the chosen strength
                FfbPacketsSent++;
                return;
            }
            if (ffbOn && running && hasIp)
            {
                Telemetry t; Effects e;
                Rx.GetLatest(out t, out e);
                // auto-gate: effects only while a car is actually running (not in menus / paused)
                if (Rx.Connected && t.Valid && t.Rpm > 1f)
                {
                    // master = overall strength; each effect also scaled by its own gain; engine pitch
                    // halved for a smoother, less buzzy rumble
                    ffb.Send(strength,
                        e.EngineAmp * G(tu.Engine), e.EngineHz * 0.5f,
                        e.RevLimit * G(tu.Rev), e.Wheelspin * G(tu.Spin),
                        e.Lockup * G(tu.Lock),
                        // the impact jolt shares the kerb channel of gimx.exe (a short, hard knock): the stronger one plays
                        Math.Max(e.Kerb * G(tu.Kerb), e.Impact * G(tu.Impact)),
                        e.Shift * G(tu.Shift));
                    FfbPacketsSent++;
                }
                else
                {
                    ffb.SendOff();
                }
            }
            else if (running)
            {
                // effects off: keep telling gimx.exe the strength of GT7's own force (no packets = back to 100 %)
                ffb.SendOff();
            }
        }
    }
}
