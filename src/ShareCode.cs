using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace VekzyTweaks
{
    /// <summary>
    /// Turns a list of tweaks into a short code you can paste in Discord, and back.
    /// Each tweak becomes a 3-byte fingerprint of its id, so even all ~300 tweaks
    /// fit in one Discord message (2000 characters). Fingerprints are matched
    /// against the tweaks this version has, so codes work across versions: ones
    /// this version doesn't know are simply skipped. A code only ever ticks
    /// tweaks; it never runs anything by itself.
    /// </summary>
    public static class ShareCode
    {
        private const string Prefix = "VKZ2:";

        public static string Encode(IEnumerable<string> ids)
        {
            List<byte> bytes = new List<byte>();
            foreach (string id in ids)
            {
                uint h = Fingerprint(id);
                bytes.Add((byte)(h >> 16));
                bytes.Add((byte)(h >> 8));
                bytes.Add((byte)h);
            }
            return Prefix + Convert.ToBase64String(bytes.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>
        /// Finds a code anywhere in the pasted text (a whole Discord message is fine).
        /// Returns the matching ids from <paramref name="known"/>, or null if there's
        /// no valid code in the text. <paramref name="unknown"/> counts tweaks the
        /// code has that this version doesn't.
        /// </summary>
        public static List<string> Decode(string text, IEnumerable<string> known, out int unknown)
        {
            unknown = 0;
            Match m = Regex.Match(text ?? "", Regex.Escape(Prefix) + "([A-Za-z0-9_-]+)");
            if (!m.Success) return null;

            byte[] bytes;
            try
            {
                string b64 = m.Groups[1].Value.Replace('-', '+').Replace('_', '/');
                b64 += new string('=', (4 - b64.Length % 4) % 4);
                bytes = Convert.FromBase64String(b64);
            }
            catch { return null; }
            if (bytes.Length == 0 || bytes.Length % 3 != 0) return null;

            Dictionary<uint, string> byPrint = new Dictionary<uint, string>();
            foreach (string id in known) byPrint[Fingerprint(id)] = id;

            List<string> ids = new List<string>();
            for (int i = 0; i < bytes.Length; i += 3)
            {
                uint h = ((uint)bytes[i] << 16) | ((uint)bytes[i + 1] << 8) | bytes[i + 2];
                string id;
                if (byPrint.TryGetValue(h, out id)) { if (!ids.Contains(id)) ids.Add(id); }
                else unknown++;
            }
            return ids;
        }

        /// <summary>FNV-1a of the id, cut to 24 bits. The self-test checks no two tweaks share one.</summary>
        public static uint Fingerprint(string id)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(id))
            {
                h ^= b;
                h *= 16777619;
            }
            return h & 0xFFFFFF;
        }
    }
}
