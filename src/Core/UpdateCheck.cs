// Asks GitHub once at start whether a newer GIMX Cockpit release exists. Sends nothing about the user:
// a plain request for the latest release of the public repository. Silent on any error.
using System;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace GimxCockpit.Core
{
    public static class UpdateCheck
    {
        public const string LatestReleaseApi = "https://api.github.com/repos/delphinho/gimx-cockpit/releases/latest";
        public const string ReleasesPage = "https://github.com/delphinho/gimx-cockpit/releases/latest";

        /// <summary>Checks in the background; calls <paramref name="newer"/> (on that thread) with the version
        /// text and page link only if the latest release is newer than <paramref name="current"/>.</summary>
        public static void Start(Version current, Action<string, string> newer)
        {
            var t = new Thread(() =>
            {
                try
                {
                    string json = Fetch();
                    string tag, url;
                    if (Parse(json, out tag, out url) && IsNewer(tag, current)) newer(tag.TrimStart('v', 'V'), url ?? ReleasesPage);
                }
                catch (Exception) { }   // offline, GitHub unreachable, rate limit: say nothing
            }) { IsBackground = true, Name = "update-check" };
            t.Start();
        }

        static string Fetch()
        {
            // .NET Framework 4.x does not enable TLS 1.2 by default on every Windows; GitHub requires it
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApi);
            req.UserAgent = "GimxCockpit";
            req.Accept = "application/vnd.github+json";
            req.Timeout = 6000;
            req.ReadWriteTimeout = 6000;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream()))
                return r.ReadToEnd();
        }

        /// <summary>Reads tag_name and html_url from GitHub's JSON answer.</summary>
        public static bool Parse(string json, out string tag, out string url)
        {
            tag = url = null;
            if (string.IsNullOrEmpty(json)) return false;
            var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
            if (!m.Success) return false;
            tag = m.Groups[1].Value;
            var u = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/delphinho/gimx-cockpit/releases/[^\"]+)\"");
            if (u.Success) url = u.Groups[1].Value;
            return true;
        }

        /// <summary>True if a tag like "v1.7.2" names a newer version than <paramref name="current"/>.</summary>
        public static bool IsNewer(string tag, Version current)
        {
            var m = Regex.Match(tag ?? "", "^[vV]?(\\d+)\\.(\\d+)(?:\\.(\\d+))?");
            if (!m.Success) return false;
            var v = new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value),
                                m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
            var c = new Version(current.Major, current.Minor, Math.Max(0, current.Build));
            return v > c;
        }
    }
}
