// Sends telemetry-derived effect parameters to the patched gimx.exe over a local UDP socket.
// gimx.exe turns these slow-moving intensities into an oscillation that it adds on top of the
// steering force, and the strength of GT7's own force (per car). Layout must match s_fx_packet in
// core/tele_fx.c (little-endian). gimx.exe before 2.1 only accepts the old 36-byte packet.
using System;
using System.Net;
using System.Net.Sockets;

namespace GimxCockpit.Core
{
    public sealed class FfbEffectSender
    {
        const int Port = 29810;
        const uint Magic = 0x58463147;   // "G1FX" – matches TELE_FX_MAGIC in tele_fx.c

        readonly object sync = new object();
        UdpClient udp;
        readonly byte[] buf = new byte[40];   // uint magic + 9 floats

        /// <summary>Strength of GT7's own force feedback, sent with every packet (1 = unchanged).</summary>
        public float GameGain = 1f;

        void Ensure()
        {
            if (udp == null)
            {
                udp = new UdpClient();
                udp.Connect(IPAddress.Loopback, Port);   // local only
            }
        }

        /// <summary>Send one effect packet. master = 0 switches the effects off (fades out in gimx.exe).</summary>
        public void Send(float master, float engineAmp, float engineHz,
                         float rev, float wheelspin, float lockup, float kerb, float shift)
        {
            lock (sync)
            {
                try
                {
                    Ensure();
                    int o = 0;
                    PutU(buf, ref o, Magic);
                    PutF(buf, ref o, master);
                    PutF(buf, ref o, engineAmp);
                    PutF(buf, ref o, engineHz);
                    PutF(buf, ref o, rev);
                    PutF(buf, ref o, wheelspin);
                    PutF(buf, ref o, lockup);
                    PutF(buf, ref o, kerb);
                    PutF(buf, ref o, shift);
                    PutF(buf, ref o, GameGain);
                    udp.Send(buf, buf.Length);
                }
                catch (Exception) { /* gimx.exe may not be running yet – harmless */ }
            }
        }

        /// <summary>Tell gimx.exe to switch the effects off.</summary>
        public void SendOff() { Send(0, 0, 0, 0, 0, 0, 0, 0); }

        public void Close()
        {
            lock (sync)
            {
                try { if (udp != null) udp.Close(); } catch (Exception) { }
                udp = null;
            }
        }

        static void PutU(byte[] b, ref int o, uint v)
        {
            b[o++] = (byte)(v & 0xFF); b[o++] = (byte)((v >> 8) & 0xFF);
            b[o++] = (byte)((v >> 16) & 0xFF); b[o++] = (byte)((v >> 24) & 0xFF);
        }

        static void PutF(byte[] b, ref int o, float v)
        {
            byte[] f = BitConverter.GetBytes(v);     // x86 is little-endian, matches gimx.exe
            b[o++] = f[0]; b[o++] = f[1]; b[o++] = f[2]; b[o++] = f[3];
        }
    }
}
