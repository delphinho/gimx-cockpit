// App-wide telemetry + force-feedback service.
// Owns the GT7 receiver and the effect sender, and runs a background loop (~100 Hz) that streams
// effect parameters to gimx.exe whenever the feature is on and GIMX is running — independent of which
// tab is open, so the effects work while you drive and never look at the Cockpit.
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

        public volatile bool DisplayWanted;   // the Telemetry tab is visible and wants live data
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

        Thread loop;
        volatile bool stop;

        public TelemetryService(AppSettings settings, Func<bool> gimxRunning)
        {
            this.settings = settings;
            this.gimxRunning = gimxRunning;
        }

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

            // the receiver runs while the tab needs it, while FFB is on, or while recording
            bool needRx = hasIp && (DisplayWanted || ffbOn || FfbTest);
            if (needRx && !Rx.Running) Rx.Start(ip);
            else if (!needRx && Rx.Running && !Rx.Recording) Rx.Stop();

            // force feedback output
            Telemetry lt; Effects le;
            Rx.GetLatest(out lt, out le);
            // the strengths of the car being driven: a Gr.1-Gr.4 car's own, otherwise the standard ones
            FfbTuning tu = settings != null ? settings.EffectiveTuning(lt.Valid ? lt.CarId : 0) : new FfbTuning();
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
            // when the feature is off we simply stop sending; gimx.exe fades out on its own
        }
    }
}
