using System;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace VekzyTweaks
{
    /// <summary>
    /// Asks GitHub once at startup whether a newer release exists. Sends nothing
    /// about the PC: it's a plain anonymous read of the public "latest release"
    /// page. Any failure (offline, rate limit, firewall) is silent.
    /// </summary>
    public static class UpdateCheck
    {
        public const string ReleasesPage = "https://github.com/Vekzy-dev/Vekzytweaks/releases/latest";
        private const string Api = "https://api.github.com/repos/Vekzy-dev/Vekzytweaks/releases/latest";

        /// <summary>The newer version's tag (like "v3.3.0"), or null when up to date or unknown.</summary>
        public static string NewerThan(string current)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(Api);
                req.UserAgent = "VekzyTweaks";      // GitHub refuses requests without one
                req.Accept = "application/vnd.github+json";
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                string json;
                using (WebResponse resp = req.GetResponse())
                using (StreamReader r = new StreamReader(resp.GetResponseStream()))
                    json = r.ReadToEnd();

                Match m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                if (!m.Success) return null;
                string tag = m.Groups[1].Value;
                return Parse(tag) > Parse(current) ? tag : null;
            }
            catch (Exception ex)
            {
                Logger.Line("update check skipped: " + ex.Message);
                return null;
            }
        }

        /// <summary>"v3.2.0" or "3.2" -> comparable Version; junk -> 0.0.</summary>
        internal static Version Parse(string s)
        {
            Match m = Regex.Match(s ?? "", @"(\d+)(?:\.(\d+))?(?:\.(\d+))?");
            if (!m.Success) return new Version(0, 0);
            int a = int.Parse(m.Groups[1].Value);
            int b = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
            int c = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
            return new Version(a, b, c);
        }
    }
}
