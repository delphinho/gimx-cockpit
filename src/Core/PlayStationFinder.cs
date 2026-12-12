// Finds a PlayStation on the local network via the PlayStation device-discovery protocol
// (the same broadcast Remote Play uses). Works whenever the console is switched on, even in a menu.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace GimxCockpit.Core
{
    public class FoundConsole
    {
        public string Ip;
        public string Type = "";   // "PS5", "PS4" or ""
        public string Name = "";
        public override string ToString() { return (Type == "" ? "PlayStation" : Type) + (Name == "" ? "" : " \"" + Name + "\"") + " at " + Ip; }
    }

    public static class PlayStationFinder
    {
        const int Ps5DiscoveryPort = 9302;
        const int Ps4DiscoveryPort = 987;

        static byte[] Srch(string version)
        {
            return Encoding.ASCII.GetBytes("SRCH * HTTP/1.1\ndevice-discovery-protocol-version:" + version + "\n");
        }

        /// <summary>Broadcast the discovery request and collect the consoles that answer. PS5 first.</summary>
        public static List<FoundConsole> Discover(int timeoutMs)
        {
            var targets = new List<IPEndPoint>();
            targets.Add(new IPEndPoint(IPAddress.Broadcast, Ps5DiscoveryPort));
            targets.Add(new IPEndPoint(IPAddress.Broadcast, Ps4DiscoveryPort));
            foreach (var bc in SubnetBroadcasts())
            {
                targets.Add(new IPEndPoint(bc, Ps5DiscoveryPort));
                targets.Add(new IPEndPoint(bc, Ps4DiscoveryPort));
            }
            return DiscoverVia(targets, timeoutMs);
        }

        /// <summary>Discovery against an explicit set of targets (used by Discover and by tests).</summary>
        public static List<FoundConsole> DiscoverVia(IEnumerable<IPEndPoint> targets, int timeoutMs)
        {
            var found = new List<FoundConsole>();
            UdpClient udp;
            try { udp = new UdpClient(); udp.EnableBroadcast = true; udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0)); }
            catch (Exception) { return found; }
            try
            {
                byte[] ps5 = Srch("00030010"), ps4 = Srch("00020020");
                foreach (var ep in targets)
                {
                    byte[] msg = ep.Port == Ps4DiscoveryPort ? ps4 : ps5;
                    try { udp.Send(msg, msg.Length, ep); } catch (Exception) { }
                }
                var deadline = DateTime.Now.AddMilliseconds(timeoutMs);
                var any = new IPEndPoint(IPAddress.Any, 0);
                while (DateTime.Now < deadline)
                {
                    int remain = (int)(deadline - DateTime.Now).TotalMilliseconds;
                    if (remain < 1) break;
                    udp.Client.ReceiveTimeout = remain;
                    byte[] resp; IPEndPoint from = any;
                    try { resp = udp.Receive(ref from); }
                    catch (SocketException) { break; }
                    string text = Encoding.ASCII.GetString(resp);
                    if (text.IndexOf("host-", StringComparison.OrdinalIgnoreCase) < 0 &&
                        text.IndexOf("HTTP/1.1", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string ip = from.Address.ToString();
                    FoundConsole fc = found.Find(delegate (FoundConsole c) { return c.Ip == ip; });
                    if (fc == null) { fc = new FoundConsole { Ip = ip }; found.Add(fc); }
                    fc.Type = Header(text, "host-type", fc.Type);
                    fc.Name = Header(text, "host-name", fc.Name);
                }
            }
            finally { try { udp.Close(); } catch (Exception) { } }
            found.Sort(delegate (FoundConsole a, FoundConsole b) { return Rank(a).CompareTo(Rank(b)); });
            return found;
        }

        static int Rank(FoundConsole c) { return c.Type.ToUpper() == "PS5" ? 0 : c.Type.ToUpper() == "PS4" ? 1 : 2; }

        static string Header(string text, string key, string fallback)
        {
            foreach (var line in text.Split('\n'))
            {
                int c = line.IndexOf(':');
                if (c > 0 && line.Substring(0, c).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    return line.Substring(c + 1).Trim();
            }
            return fallback;
        }

        static List<IPAddress> SubnetBroadcasts()
        {
            var list = new List<IPAddress>();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    byte[] a = ua.Address.GetAddressBytes();
                    if (a[0] == 127) continue;
                    byte[] m = ua.IPv4Mask != null ? ua.IPv4Mask.GetAddressBytes() : new byte[] { 255, 255, 255, 0 };
                    byte[] bc = new byte[4];
                    for (int i = 0; i < 4; i++) bc[i] = (byte)(a[i] | (~m[i] & 0xFF));
                    list.Add(new IPAddress(bc));
                }
            }
            return list;
        }
    }
}
