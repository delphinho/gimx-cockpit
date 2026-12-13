// GT7 UDP telemetry for GIMX Cockpit: receive, decrypt (Salsa20), parse, and derive effect intensities.
// Read-only: it only reads data GT7 broadcasts on the network; it does not touch the console login.
// The same math is intended to move into gimx.exe later, where the effects are added to the steering force.
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace GimxCockpit.Core
{
    // ---- one parsed telemetry sample (only the fields the display and effects need) ----
    public struct Telemetry
    {
        public bool Valid;
        public float Rpm;
        public float CarMs;          // m/s
        public int Gear;             // 0 = R, 15 = N, 1..8 = gear
        public float Throttle01;
        public float Brake01;
        public float[] WheelGround;  // contact-patch speed, m/s (wheelRps * tyreRadius): FL,FR,RL,RR
        public float[] Susp;         // suspension height: FL,FR,RL,RR
        public float[] TyreTemp;     // tyre surface temperature, °C: FL,FR,RL,RR
        public int CarId;            // GT7 car id (0x124); names and groups: CarDb
        public float MinAlertRpm;
        public float MaxAlertRpm;
        public float Fuel, FuelCapacity;   // litres (for electric cars GT7 sends the charge on the same scale)
        public int Lap, TotalLaps;         // lap counter (0 before the start), laps of the race (0 = no lap limit)
        public int BestLapMs, LastLapMs;   // -1 = none yet
        public int Flags;                  // GT7 status bits, see the Flag* constants
        public const int FlagOnTrack = 1, FlagPaused = 2, FlagLoading = 4;
        public bool Driving { get { return (Flags & FlagOnTrack) != 0 && (Flags & (FlagPaused | FlagLoading)) == 0; } }
        // packet B (motion) – only present when HasMotion is true
        public bool HasMotion;
        public float SteerAngle;     // in-game steering wheel rotation, radians, as GT7 sends it: positive = turned LEFT
        public float SteerVel;       // steering angular velocity, rad/s
        public float Sway;           // lateral (X) acceleration
        public float Heave;          // vertical (Y) acceleration
        public float Surge;          // longitudinal (Z) acceleration
        public byte[] Extra;         // undocumented bytes 316..343 of the "~" packet (for the surfaceType hunt)

        public float Slip(int i) { return CarMs > 1 ? WheelGround[i] / CarMs : 1f; }
        public string GearText { get { return Gear == 0 ? "R" : Gear == 15 ? "N" : Gear.ToString(); } }
    }

    public struct Effects
    {
        public float EngineAmp, EngineHz, RevLimit, Wheelspin, Lockup, Kerb, Shift, Impact;
    }

    public class EffectSettings
    {
        public float EngineGain = 0.5f;
        public float EngineFreqMult = 1.0f;
        public float EngineIdle = 0.4f;
        public float WheelspinGain = 2.0f;
        public float LockupGain = 2.0f;
        public float LockDeadband = 0.10f;   // ignore the small slip of ordinary braking; only real lock-up counts
        public float KerbGain = 0.5f;
        public float KerbDeadband = 0.12f;   // ignore the constant suspension motion of normal driving
        // at the rev limiter GT7 shakes the whole car, which looks like a bumpy road to the kerb detection:
        // from LimiterKerbStart of the shift-light range (1 = last light) the kerb channel is cut by up to LimiterKerbCut
        public float LimiterKerbStart = 0.9f;
        public float LimiterKerbCut = 0.85f;
        public float HeaveGain = 0.07f;
        // impact: a sudden jump of the horizontal acceleration (packet B) against its last ~0.15 s.
        // Normal laps stay below ~14 m/s² (hardest braking, kerb run-offs); a hit on a wall or car goes far above.
        public float ImpactStart = 18f;      // m/s² of sudden change before anything is felt
        public float ImpactFull = 45f;       // m/s² of sudden change = full impact
        public float ImpactDecay = 0.18f;    // s, how fast the jolt dies away      // vertical acceleration (bumps/kerbs) -> kerb channel; ~14 m/s² = full
        public float ShiftDecay = 0.12f;
        public float MoveThresholdMs = 2.0f;
    }

    public class EffectModel
    {
        public readonly EffectSettings S;
        int lastGear = -999;
        float shift = 0;
        float[] lastSusp = null;
        float heaveEma = 0; bool heaveInit = false;
        float swayEma = 0, surgeEma = 0, impact = 0; bool horizInit = false;
        public EffectModel(EffectSettings s) { S = s; }
        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        public Effects Update(Telemetry t, float dt)
        {
            Effects e = new Effects();
            float rpmFrac = t.MaxAlertRpm > 0 ? Clamp01(t.Rpm / t.MaxAlertRpm) : Clamp01(t.Rpm / 8000f);
            e.EngineHz = (t.Rpm / 60f) * S.EngineFreqMult;
            // Engine-running gate: 0 when the engine is off (0 rpm, e.g. menu/garage), fading in by ~400 rpm,
            // so a stopped engine produces no vibration at all.
            float engineRunning = Clamp01(t.Rpm / 400f);
            e.EngineAmp = engineRunning * Clamp01(S.EngineGain * (S.EngineIdle + (1 - S.EngineIdle) * t.Throttle01) * (0.5f + 0.5f * rpmFrac));

            if (t.MaxAlertRpm > t.MinAlertRpm && t.MinAlertRpm > 0)
                e.RevLimit = Clamp01((t.Rpm - t.MinAlertRpm) / (t.MaxAlertRpm - t.MinAlertRpm));

            if (t.CarMs > S.MoveThresholdMs && t.WheelGround != null)
            {
                float spin = 0, lock_ = 0;
                for (int i = 0; i < 4; i++)
                {
                    float slip = t.WheelGround[i] / t.CarMs;
                    if (slip > 1) spin = Math.Max(spin, slip - 1);
                    else lock_ = Math.Max(lock_, 1 - slip);
                }
                e.Wheelspin = Clamp01(spin * S.WheelspinGain * t.Throttle01);
                e.Lockup = Clamp01(Math.Max(0f, lock_ - S.LockDeadband) * S.LockupGain * t.Brake01);
            }

            if (lastSusp != null && t.Susp != null && dt > 0)
            {
                float m = 0;
                for (int i = 0; i < 4; i++) m += Math.Abs(t.Susp[i] - lastSusp[i]);
                float kerbRaw = m / dt * S.KerbGain;
                e.Kerb = Clamp01((kerbRaw - S.KerbDeadband) / (1f - S.KerbDeadband));
            }
            if (t.Susp != null) lastSusp = (float[])t.Susp.Clone();

            // vertical acceleration (packet B) -> kerb/bump channel: bumps, crests, undulations, kerb
            // strikes and landings. A slow baseline tracks the steady load so only quick spikes register.
            if (t.HasMotion)
            {
                if (!heaveInit) { heaveEma = t.Heave; heaveInit = true; }
                float a = dt > 0 ? Math.Min(1f, dt / 0.25f) : 0.1f;
                heaveEma += a * (t.Heave - heaveEma);
                float bump = Clamp01(Math.Abs(t.Heave - heaveEma) * S.HeaveGain);
                e.Kerb = Math.Max(e.Kerb, bump);
            }
            // impact: horizontal acceleration far off its short-term average, held as a decaying jolt
            if (t.HasMotion)
            {
                if (!horizInit) { swayEma = t.Sway; surgeEma = t.Surge; horizInit = true; }
                float a = dt > 0 ? Math.Min(1f, dt / 0.15f) : 0.1f;
                swayEma += a * (t.Sway - swayEma);
                surgeEma += a * (t.Surge - surgeEma);
                float dx = t.Sway - swayEma, dz = t.Surge - surgeEma;
                float dev = (float)Math.Sqrt(dx * dx + dz * dz);
                float hit = Clamp01((dev - S.ImpactStart) / (S.ImpactFull - S.ImpactStart));
                if (dt > 0) impact *= (float)Math.Exp(-dt / S.ImpactDecay);
                if (hit > impact) impact = hit;
                e.Impact = impact;
            }
            if (e.RevLimit > S.LimiterKerbStart)
                e.Kerb *= 1f - S.LimiterKerbCut * Clamp01((e.RevLimit - S.LimiterKerbStart) / (1f - S.LimiterKerbStart));

            if (lastGear != -999 && t.Gear != lastGear &&
                t.Gear >= 1 && t.Gear <= 14 && lastGear >= 1 && lastGear <= 14)
                shift = 1f;
            lastGear = t.Gear;
            if (dt > 0) shift *= (float)Math.Exp(-dt / S.ShiftDecay);
            e.Shift = shift;
            return e;
        }
    }

    // ---- Salsa20/20 + GT7 packet parsing + background receiver ----
    public sealed class TelemetryReceiver
    {
        const int HeartbeatPort = 33739;
        const int ReceivePort = 33740;
        const int PacketSize = 296;        // packet A; B is 316 (motion), "~" is 344 (filtered pedals, EV data: not used)
        const int PacketSizeB = 316;
        const int PacketSizeTilde = 344;
        const uint Magic = 0x47375330;
        const int IvOffset = 0x40;
        // the IV XOR constant differs by packet version; try the known ones until the magic matches
        static readonly uint[] IvXors = { 0xDEADBEAF, 0xDEADBEEF, 0x55FABB4F };

        Thread thread;
        volatile bool running;
        UdpClient udp;
        readonly object sync = new object();
        Telemetry latest;
        Effects latestEffects;

        public volatile bool Connected;    // a valid packet arrived recently
        public volatile string Status = "stopped";
        public volatile int PacketsPerSecond;
        public bool Running { get { return running; } }

        readonly object csvLock = new object();
        StreamWriter csv;
        public volatile bool Recording;
        public volatile int RecordedRows;
        public volatile string RecordPath;

        public void GetLatest(out Telemetry t, out Effects e)
        {
            lock (sync) { t = latest; e = latestEffects; }
        }

        /// <summary>Begin writing every received packet to a timestamped CSV in <paramref name="folder"/>.
        /// Returns the full path, or null if the file could not be created (reason in Status).</summary>
        public string StartRecording(string folder)
        {
            StopRecording();
            try
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "gt7-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                var w = new StreamWriter(path);
                w.AutoFlush = true;   // every row straight to disk, so nothing is lost on a crash or quit
                string header = "ms,carId,rpm,gear,speed_kmh,throttle,brake,slipFL,slipFR,slipRL,slipRR,suspFL,suspFR,suspRL,suspRR,tyreFL,tyreFR,tyreRL,tyreRR,eng,engHz,rev,spin,lock,kerb,shift,impact,steerRad,sway,heave,surge";
                w.WriteLine(header);
                lock (csvLock) { csv = w; RecordedRows = 0; RecordPath = path; Recording = true; }
                return path;
            }
            catch (Exception ex) { Status = "cannot record: " + ex.Message; return null; }
        }

        public void StopRecording()
        {
            lock (csvLock)
            {
                Recording = false;
                if (csv != null) { try { csv.Flush(); csv.Close(); } catch (Exception) { } csv = null; }
            }
        }

        static string F2(float v) { return v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); }
        static string F3(float v) { return v.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture); }
        static string ExtraCsv(byte[] x)
        {
            var sb = new System.Text.StringBuilder(28 * 4);
            for (int i = 0; i < 28; i++) { sb.Append(','); sb.Append(x != null && i < x.Length ? x[i] : 0); }
            return sb.ToString();
        }

        void WriteCsvRow(long ms, Telemetry t, Effects e)
        {
            lock (csvLock)
            {
                if (csv == null) return;
                try
                {
                    csv.WriteLine(
                        ms + "," + t.CarId + "," + ((int)t.Rpm) + "," + t.GearText + "," + ((int)(t.CarMs * 3.6f)) + "," +
                        F2(t.Throttle01) + "," + F2(t.Brake01) + "," +
                        F2(t.Slip(0)) + "," + F2(t.Slip(1)) + "," + F2(t.Slip(2)) + "," + F2(t.Slip(3)) + "," +
                        F3(t.Susp[0]) + "," + F3(t.Susp[1]) + "," + F3(t.Susp[2]) + "," + F3(t.Susp[3]) + "," +
                        F2(t.TyreTemp[0]) + "," + F2(t.TyreTemp[1]) + "," + F2(t.TyreTemp[2]) + "," + F2(t.TyreTemp[3]) + "," +
                        F2(e.EngineAmp) + "," + ((int)e.EngineHz) + "," + F2(e.RevLimit) + "," +
                        F2(e.Wheelspin) + "," + F2(e.Lockup) + "," + F2(e.Kerb) + "," + F2(e.Shift) + "," + F2(e.Impact) + "," +
                        F3(t.SteerAngle) + "," + F3(t.Sway) + "," + F3(t.Heave) + "," + F3(t.Surge));
                    RecordedRows++;
                }
                catch (Exception) { }
            }
        }

        public void Start(string ps5Ip)
        {
            Stop();
            running = true;
            thread = new Thread(delegate () { Run(ps5Ip); }) { IsBackground = true, Name = "gt7-telemetry" };
            thread.Start();
        }

        public void Stop()
        {
            StopRecording();
            running = false;
            Connected = false;
            try { if (udp != null) udp.Close(); } catch (Exception) { }
            var t = thread; thread = null;
            if (t != null && t.IsAlive && t != Thread.CurrentThread) { try { t.Join(500); } catch (Exception) { } }
            Status = "stopped";
        }

        void Run(string ip)
        {
            IPAddress ps5;
            if (!IPAddress.TryParse(ip, out ps5)) { Status = "bad IP address"; return; }
            try { udp = new UdpClient(ReceivePort); }
            catch (Exception ex) { Status = "cannot open port 33740 (" + ex.Message + ")"; return; }
            udp.Client.ReceiveTimeout = 2000;
            var ps5ep = new IPEndPoint(ps5, HeartbeatPort);
            var any = new IPEndPoint(IPAddress.Any, 0);
            var model = new EffectModel(new EffectSettings());
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double lastMs = 0;
            int count = 0, persec = 0; double secStart = 0;
            Status = "waiting for GT7 …";
            try { udp.Send(new byte[] { (byte)'B' }, 1, ps5ep); } catch (Exception) { }

            while (running)
            {
                byte[] pkt;
                try { pkt = udp.Receive(ref any); }
                catch (SocketException)
                {
                    Connected = false; Status = "no data – is GT7 running and the IP correct?";
                    try { udp.Send(new byte[] { (byte)'B' }, 1, ps5ep); } catch (Exception) { }
                    continue;
                }
                catch (Exception) { break; }
                if (pkt.Length < PacketSize || !Decrypt(pkt)) continue;
                if (++count % 100 == 0) { try { udp.Send(new byte[] { (byte)'B' }, 1, ps5ep); } catch (Exception) { } }

                double now = clock.Elapsed.TotalMilliseconds;
                float dt = lastMs > 0 ? (float)((now - lastMs) / 1000.0) : 1f / 60f;
                lastMs = now;

                Telemetry t = Parse(pkt);
                Effects e = model.Update(t, dt);
                lock (sync) { latest = t; latestEffects = e; }
                Connected = true; Status = "connected";
                if (Recording) WriteCsvRow((long)now, t, e);

                persec++;
                if (now - secStart >= 1000) { PacketsPerSecond = persec; persec = 0; secStart = now; }
            }
            try { if (udp != null) udp.Close(); } catch (Exception) { }
        }

        // ---- crypto + parse ----
        static readonly uint[] Sigma = { 0x61707865, 0x3320646e, 0x79622d32, 0x6b206574 };
        static uint Rotl(uint v, int c) { return (v << c) | (v >> (32 - c)); }
        static uint U32(byte[] b, int o) { return (uint)(b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24); }
        static void QR(uint[] x, int a, int b, int c, int d)
        {
            x[b] ^= Rotl(x[a] + x[d], 7); x[c] ^= Rotl(x[b] + x[a], 9);
            x[d] ^= Rotl(x[c] + x[b], 13); x[a] ^= Rotl(x[d] + x[c], 18);
        }

        static byte[] Key()
        {
            var full = System.Text.Encoding.ASCII.GetBytes("Simulator Interface Packet GT7 ver 0.0");
            var k = new byte[32]; Array.Copy(full, k, 32); return k;
        }

        static void Salsa20(byte[] data, byte[] key, byte[] nonce)
        {
            uint[] st = new uint[16];
            st[0] = Sigma[0]; st[1] = U32(key, 0); st[2] = U32(key, 4); st[3] = U32(key, 8); st[4] = U32(key, 12);
            st[5] = Sigma[1]; st[6] = U32(nonce, 0); st[7] = U32(nonce, 4); st[8] = 0; st[9] = 0;
            st[10] = Sigma[2]; st[11] = U32(key, 16); st[12] = U32(key, 20); st[13] = U32(key, 24); st[14] = U32(key, 28);
            st[15] = Sigma[3];
            byte[] block = new byte[64]; int pos = 0;
            while (pos < data.Length)
            {
                uint[] x = (uint[])st.Clone();
                for (int i = 0; i < 10; i++)
                {
                    QR(x, 0, 4, 8, 12); QR(x, 5, 9, 13, 1); QR(x, 10, 14, 2, 6); QR(x, 15, 3, 7, 11);
                    QR(x, 0, 1, 2, 3); QR(x, 5, 6, 7, 4); QR(x, 10, 11, 8, 9); QR(x, 15, 12, 13, 14);
                }
                for (int i = 0; i < 16; i++)
                {
                    uint v = x[i] + st[i];
                    block[i * 4] = (byte)v; block[i * 4 + 1] = (byte)(v >> 8);
                    block[i * 4 + 2] = (byte)(v >> 16); block[i * 4 + 3] = (byte)(v >> 24);
                }
                int n = Math.Min(64, data.Length - pos);
                for (int i = 0; i < n; i++) data[pos + i] ^= block[i];
                pos += 64;
                if (++st[8] == 0) ++st[9];
            }
        }

        static float F(byte[] b, int o) { return BitConverter.ToSingle(b, o); }

        public static bool Decrypt(byte[] pkt)
        {
            uint iv1 = U32(pkt, IvOffset);   // the seed IV is in the clear
            byte[] key = Key();
            foreach (uint xor in IvXors)
            {
                uint iv2 = iv1 ^ xor;
                byte[] nonce = new byte[8];
                nonce[0] = (byte)iv2; nonce[1] = (byte)(iv2 >> 8); nonce[2] = (byte)(iv2 >> 16); nonce[3] = (byte)(iv2 >> 24);
                nonce[4] = (byte)iv1; nonce[5] = (byte)(iv1 >> 8); nonce[6] = (byte)(iv1 >> 16); nonce[7] = (byte)(iv1 >> 24);
                Salsa20(pkt, key, nonce);                       // XOR the keystream in place
                if (BitConverter.ToUInt32(pkt, 0) == Magic) return true;
                Salsa20(pkt, key, nonce);                       // wrong key: XOR again to restore, then try the next
            }
            return false;
        }

        public static Telemetry Parse(byte[] p)
        {
            var t = new Telemetry();
            t.Valid = true;
            t.Rpm = F(p, 0x3C);
            t.CarMs = F(p, 0x4C);
            t.Gear = p[0x90] & 0x0F;
            t.Throttle01 = p[0x91] / 255f;
            t.Brake01 = p[0x92] / 255f;
            t.WheelGround = new float[4];
            t.Susp = new float[4];
            t.TyreTemp = new float[4];
            for (int i = 0; i < 4; i++)
            {
                t.TyreTemp[i] = F(p, 0x60 + i * 4);
                // GT7 reports wheel angular velocity signed (negative for forward rotation); the contact-patch
                // SPEED is its magnitude, so take the absolute value — otherwise every rolling wheel looks locked.
                t.WheelGround[i] = Math.Abs(F(p, 0xA4 + i * 4) * F(p, 0xB4 + i * 4));
                t.Susp[i] = F(p, 0xC4 + i * 4);
            }
            t.CarId = BitConverter.ToInt32(p, 0x124);
            t.MinAlertRpm = BitConverter.ToInt16(p, 0x88);
            t.MaxAlertRpm = BitConverter.ToInt16(p, 0x8A);
            t.Fuel = F(p, 0x44);
            t.FuelCapacity = F(p, 0x48);
            t.Lap = BitConverter.ToInt16(p, 0x74);
            t.TotalLaps = BitConverter.ToInt16(p, 0x76);
            t.BestLapMs = BitConverter.ToInt32(p, 0x78);
            t.LastLapMs = BitConverter.ToInt32(p, 0x7C);
            t.Flags = BitConverter.ToUInt16(p, 0x8E);
            // packet B (motion) fields, right after packet A's 296 bytes (offsets inferred, verify visually)
            if (p.Length >= PacketSizeB)
            {
                t.HasMotion = true;
                t.SteerAngle = F(p, 296);
                t.SteerVel = F(p, 300);
                t.Sway = F(p, 304);
                t.Heave = F(p, 308);
                t.Surge = F(p, 312);
            }
            // "~" packet: capture the still-undocumented tail for the surfaceType hunt
            if (p.Length >= PacketSizeTilde)
            {
                t.Extra = new byte[PacketSizeTilde - PacketSizeB];   // bytes 316..343
                Array.Copy(p, PacketSizeB, t.Extra, 0, t.Extra.Length);
            }
            return t;
        }
    }
}
