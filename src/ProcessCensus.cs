using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace VekzyTweaks
{
    /// <summary>One process name and every instance of it, summed.</summary>
    public sealed class ProcGroup
    {
        public string Name = "";
        public string Path = "";
        public int Count;
        public int FirstPid;
        public long WorkingSetBytes;
        public long PrivateBytes;
        public bool Microsoft;

        public double WorkingSetMb { get { return Math.Round(WorkingSetBytes / 1024.0 / 1024.0, 1); } }
        public double PrivateMb { get { return Math.Round(PrivateBytes / 1024.0 / 1024.0, 1); } }
    }

    public sealed class CensusSnapshot
    {
        public List<ProcGroup> Groups = new List<ProcGroup>();
        public int ProcessCount;
        public int ServiceSession;      // session 0 - services and drivers
        public int UserSession;         // interactive session
        public long WorkingSetBytes;
        public long PrivateBytes;
        public int Threads;
        public int Handles;
        public int Denied;              // processes we could not fully read

        public double WorkingSetGb
        {
            get { return Math.Round(WorkingSetBytes / 1024.0 / 1024.0 / 1024.0, 2); }
        }

        public double PrivateGb
        {
            get { return Math.Round(PrivateBytes / 1024.0 / 1024.0 / 1024.0, 2); }
        }

        /// <summary>Groups sorted by resident memory, largest first.</summary>
        public List<ProcGroup> Top(int n)
        {
            List<ProcGroup> copy = new List<ProcGroup>(Groups);
            copy.Sort(delegate(ProcGroup a, ProcGroup b)
            {
                return b.WorkingSetBytes.CompareTo(a.WorkingSetBytes);
            });
            if (n > 0 && copy.Count > n) copy.RemoveRange(n, copy.Count - n);
            return copy;
        }

        /// <summary>Groups sorted by instance count, largest first.</summary>
        public List<ProcGroup> MostInstances(int n)
        {
            List<ProcGroup> copy = new List<ProcGroup>(Groups);
            copy.Sort(delegate(ProcGroup a, ProcGroup b)
            {
                if (a.Count != b.Count) return b.Count.CompareTo(a.Count);
                return b.WorkingSetBytes.CompareTo(a.WorkingSetBytes);
            });
            if (n > 0 && copy.Count > n) copy.RemoveRange(n, copy.Count - n);
            return copy;
        }

        public ProcGroup Find(string name)
        {
            for (int i = 0; i < Groups.Count; i++)
                if (string.Equals(Groups[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return Groups[i];
            return null;
        }
    }

    /// <summary>
    /// Where the processes and the RAM actually are. Read-only: nothing here
    /// changes the machine except End(), which the caller has to confirm.
    /// </summary>
    public static class Census
    {
        public static CensusSnapshot Take()
        {
            CensusSnapshot s = new CensusSnapshot();
            Dictionary<string, ProcGroup> map =
                new Dictionary<string, ProcGroup>(StringComparer.OrdinalIgnoreCase);

            Process[] all;
            try { all = Process.GetProcesses(); }
            catch (Exception ex)
            {
                Logger.Fail("census: " + ex.Message);
                return s;
            }

            for (int i = 0; i < all.Length; i++)
            {
                Process p = all[i];
                try
                {
                    string name;
                    try { name = p.ProcessName; }
                    catch { continue; }

                    s.ProcessCount++;

                    ProcGroup g;
                    if (!map.TryGetValue(name, out g))
                    {
                        g = new ProcGroup();
                        g.Name = name;
                        try { g.FirstPid = p.Id; } catch { }
                        map[name] = g;
                        s.Groups.Add(g);
                    }
                    g.Count++;

                    try { g.WorkingSetBytes += p.WorkingSet64; }
                    catch { s.Denied++; }

                    try { g.PrivateBytes += p.PrivateMemorySize64; }
                    catch { }

                    try { s.Threads += p.Threads.Count; }
                    catch { }

                    try { s.Handles += p.HandleCount; }
                    catch { }

                    try
                    {
                        if (p.SessionId == 0) s.ServiceSession++;
                        else s.UserSession++;
                    }
                    catch { s.UserSession++; }

                    if (g.Path.Length == 0)
                    {
                        try
                        {
                            string file = p.MainModule.FileName;
                            g.Path = file;
                            g.Microsoft = IsMicrosoftPath(file);
                        }
                        catch { }
                    }
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }

            for (int i = 0; i < s.Groups.Count; i++)
            {
                s.WorkingSetBytes += s.Groups[i].WorkingSetBytes;
                s.PrivateBytes += s.Groups[i].PrivateBytes;
            }

            Logger.Section("process census");
            Logger.Line(s.ProcessCount + " processes, " + s.Groups.Count + " distinct names, " +
                        s.WorkingSetGb + " GB resident, " + s.Threads + " threads, " + s.Handles + " handles");

            return s;
        }

        private static bool IsMicrosoftPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string s = path.ToLowerInvariant();
            // Store apps live under Program Files\WindowsApps, which would otherwise
            // match the check below and get everything from Minecraft to Spotify
            // labelled as part of Windows.
            if (s.IndexOf(@"\windowsapps\", StringComparison.Ordinal) >= 0) return false;
            return s.IndexOf(@"\windows\", StringComparison.Ordinal) >= 0 ||
                   s.IndexOf(@"\program files\windows", StringComparison.Ordinal) >= 0;
        }

        /// <summary>Ends every instance of one process name. Returns how many died.</summary>
        public static int End(string name, out string error)
        {
            error = "";
            int killed = 0;
            Process[] hits;
            try { hits = Process.GetProcessesByName(name); }
            catch (Exception ex) { error = ex.Message; return 0; }

            for (int i = 0; i < hits.Length; i++)
            {
                try
                {
                    hits[i].Kill();
                    killed++;
                }
                catch (Exception ex) { error = ex.Message; }
                finally { try { hits[i].Dispose(); } catch { } }
            }

            Logger.Ok("census end " + name + ": " + killed + " process(es)");
            return killed;
        }
    }
}
