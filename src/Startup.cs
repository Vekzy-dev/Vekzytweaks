using System;
using System.Collections.Generic;
using System.IO;

namespace VekzyTweaks
{
    public enum StartupKind
    {
        RunKey,
        Folder,
        Task
    }

    public sealed class StartupEntry
    {
        public string Name = "";
        public string Command = "";
        public string Source = "";
        public string Identity = "";
        public StartupKind Kind;
        public bool Enabled;
        public bool Microsoft;
    }

    /// <summary>
    /// Startup inventory. Nothing here is deleted: Run values are parked in a
    /// backup key, folder items are moved to a holding directory, tasks are
    /// disabled with schtasks. Every entry toggles back from the same screen.
    /// </summary>
    public static class Startup
    {
        // Parked in HKCU so the toggle works without elevation, and so the parked
        // value survives exactly as long as the user's hive does.
        private const string BackupHive = "HKCU";
        private const string BackupKey = @"Software\VekzyTweaks\DisabledStartup";

        private static readonly string[] RunKeys = new string[]
        {
            @"HKLM|SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            @"HKLM|SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
            @"HKCU|SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            @"HKLM|SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce",
            @"HKCU|SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce"
        };

        public static string HoldingDir
        {
            get { return Path.Combine(Logger.Dir, "startup-disabled"); }
        }

        public static string UserStartupFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs\Startup");
            }
        }

        public static string CommonStartupFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs\Startup");
            }
        }

        // ------------------------------------------------------------- scan

        public static List<StartupEntry> Scan()
        {
            List<StartupEntry> list = new List<StartupEntry>();

            for (int i = 0; i < RunKeys.Length; i++)
            {
                string[] parts = RunKeys[i].Split('|');
                Dictionary<string, string> values = Reg.GetValues(parts[0], parts[1]);
                foreach (KeyValuePair<string, string> kv in values)
                {
                    StartupEntry e = new StartupEntry();
                    e.Name = kv.Key;
                    e.Command = kv.Value;
                    e.Source = parts[0] + " Run";
                    e.Identity = parts[0] + "|" + parts[1] + "|" + kv.Key;
                    e.Kind = StartupKind.RunKey;
                    e.Enabled = true;
                    e.Microsoft = IsMicrosoft(kv.Value);
                    list.Add(e);
                }
            }

            ScanFolder(UserStartupFolder, "Startup (user)", list);
            ScanFolder(CommonStartupFolder, "Startup (all users)", list);

            // parked run values
            Dictionary<string, string> parked = Reg.GetValues(BackupHive, BackupKey);
            foreach (KeyValuePair<string, string> kv in parked)
            {
                string[] parts = kv.Key.Split('\u0001');
                if (parts.Length != 3) continue;

                StartupEntry e = new StartupEntry();
                e.Name = parts[2];
                e.Command = kv.Value;
                e.Source = parts[0] + " Run (off)";
                e.Identity = parts[0] + "|" + parts[1] + "|" + parts[2];
                e.Kind = StartupKind.RunKey;
                e.Enabled = false;
                e.Microsoft = IsMicrosoft(kv.Value);
                list.Add(e);
            }

            // parked folder items
            ScanHolding("user", "Startup (user) (off)", UserStartupFolder, list);
            ScanHolding("common", "Startup (all users) (off)", CommonStartupFolder, list);

            ScanTasks(list);

            list.Sort(delegate(StartupEntry a, StartupEntry b)
            {
                if (a.Enabled != b.Enabled) return a.Enabled ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            Logger.Section("startup scan");
            Logger.Line(list.Count + " entries, " +
                        Count(list, true) + " on, " + Count(list, false) + " off");
            return list;
        }

        private static int Count(List<StartupEntry> list, bool enabled)
        {
            int n = 0;
            for (int i = 0; i < list.Count; i++) if (list[i].Enabled == enabled) n++;
            return n;
        }

        private static void ScanFolder(string folder, string source, List<StartupEntry> list)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                string[] files = Directory.GetFiles(folder);
                for (int i = 0; i < files.Length; i++)
                {
                    string name = Path.GetFileName(files[i]);
                    if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                    StartupEntry e = new StartupEntry();
                    e.Name = name;
                    e.Command = files[i];
                    e.Source = source;
                    e.Identity = files[i];
                    e.Kind = StartupKind.Folder;
                    e.Enabled = true;
                    e.Microsoft = false;
                    list.Add(e);
                }
            }
            catch (Exception ex) { Logger.Warn("startup folder " + folder + ": " + ex.Message); }
        }

        private static void ScanHolding(string bucket, string source, string origin, List<StartupEntry> list)
        {
            try
            {
                string dir = Path.Combine(HoldingDir, bucket);
                if (!Directory.Exists(dir)) return;

                string[] files = Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    StartupEntry e = new StartupEntry();
                    e.Name = Path.GetFileName(files[i]);
                    e.Command = Path.Combine(origin, e.Name);
                    e.Source = source;
                    e.Identity = files[i];
                    e.Kind = StartupKind.Folder;
                    e.Enabled = false;
                    e.Microsoft = false;
                    list.Add(e);
                }
            }
            catch { }
        }

        private static void ScanTasks(List<StartupEntry> list)
        {
            string script =
                "$ErrorActionPreference='SilentlyContinue'\r\n" +
                "Get-ScheduledTask | Where-Object {\r\n" +
                "  $_.State -ne 'Disabled' -and\r\n" +
                "  $_.TaskPath -notlike '\\Microsoft\\Windows\\*' -and\r\n" +
                "  ($_.Triggers | Where-Object { $_.CimClass.CimClassName -match 'Logon|Boot' })\r\n" +
                "} | ForEach-Object {\r\n" +
                "  Write-Output ($_.TaskPath + $_.TaskName + '|' + $_.TaskPath)\r\n" +
                "}\r\n";

            ShellResult r = Shell.Ps(script);
            string[] lines = r.StdOut.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                int bar = line.LastIndexOf('|');
                if (bar <= 0) continue;

                string full = line.Substring(0, bar);
                if (full.Length == 0) continue;

                StartupEntry e = new StartupEntry();
                e.Name = full;
                e.Command = "scheduled task";
                e.Source = "Task (logon)";
                e.Identity = full;
                e.Kind = StartupKind.Task;
                e.Enabled = true;
                e.Microsoft = full.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase);
                list.Add(e);
            }
        }

        private static bool IsMicrosoft(string command)
        {
            if (string.IsNullOrEmpty(command)) return false;
            string s = command.ToLowerInvariant();
            return s.IndexOf(@"\windows\system32", StringComparison.Ordinal) >= 0 ||
                   s.IndexOf(@"\program files\windows", StringComparison.Ordinal) >= 0 ||
                   s.IndexOf("microsoft", StringComparison.Ordinal) >= 0;
        }

        // ------------------------------------------------------------ toggle

        private static string ParkedName(string identity)
        {
            return identity.Replace("|", "\u0001");
        }

        private static string BucketFor(string originPath)
        {
            bool user = originPath.StartsWith(UserStartupFolder, StringComparison.OrdinalIgnoreCase);
            return user ? "user" : "common";
        }

        public static bool Disable(StartupEntry e)
        {
            try
            {
                if (e.Kind == StartupKind.RunKey)
                {
                    string[] parts = e.Identity.Split('|');
                    if (parts.Length != 3) return false;

                    string value = Reg.GetString(parts[0], parts[1], parts[2], null);
                    if (value == null) return false;

                    Reg.SetString(BackupHive, BackupKey, ParkedName(e.Identity), value);
                    Reg.DeleteValue(parts[0], parts[1], parts[2]);

                    if (Reg.ValueExists(parts[0], parts[1], parts[2])) return false;

                    Logger.Ok("startup off " + e.Name);
                    return true;
                }

                if (e.Kind == StartupKind.Folder)
                {
                    string dir = Path.Combine(HoldingDir, BucketFor(e.Identity));
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                    string dest = Path.Combine(dir, Path.GetFileName(e.Identity));
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(e.Identity, dest);

                    Logger.Ok("startup off " + e.Name);
                    return true;
                }

                if (e.Kind == StartupKind.Task)
                {
                    ShellResult r = Shell.Cmd("schtasks /change /tn \"" + e.Identity + "\" /disable");
                    Logger.Ok("task off " + e.Name + " exit " + r.ExitCode);
                    return r.Ok;
                }
            }
            catch (Exception ex) { Logger.Fail("startup off " + e.Name + ": " + ex.Message); }
            return false;
        }

        public static bool Enable(StartupEntry e)
        {
            try
            {
                if (e.Kind == StartupKind.RunKey)
                {
                    string parked = ParkedName(e.Identity);
                    string value = Reg.GetString(BackupHive, BackupKey, parked, null);
                    if (value == null) return false;

                    string[] parts = e.Identity.Split('|');
                    if (parts.Length != 3) return false;

                    Reg.SetString(parts[0], parts[1], parts[2], value);
                    Reg.DeleteValue(BackupHive, BackupKey, parked);

                    if (Reg.GetString(parts[0], parts[1], parts[2], null) == null) return false;

                    Logger.Ok("startup on " + e.Name);
                    return true;
                }

                if (e.Kind == StartupKind.Folder)
                {
                    bool user = string.Equals(
                        Path.GetFileName(Path.GetDirectoryName(e.Identity)), "user",
                        StringComparison.OrdinalIgnoreCase);
                    string dest = Path.Combine(user ? UserStartupFolder : CommonStartupFolder,
                                              Path.GetFileName(e.Identity));

                    if (!Directory.Exists(Path.GetDirectoryName(dest)))
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(e.Identity, dest);

                    Logger.Ok("startup on " + e.Name);
                    return true;
                }

                if (e.Kind == StartupKind.Task)
                {
                    ShellResult r = Shell.Cmd("schtasks /change /tn \"" + e.Identity + "\" /enable");
                    Logger.Ok("task on " + e.Name + " exit " + r.ExitCode);
                    return r.Ok;
                }
            }
            catch (Exception ex) { Logger.Fail("startup on " + e.Name + ": " + ex.Message); }
            return false;
        }

        /// <summary>Disables every enabled entry that is not a Microsoft binary.</summary>
        // Things that look like "just another startup app" but are really part of
        // a driver or your security software. Parking them can kill headphone-jack
        // detection, touchpad gestures, keyboard hotkeys or your antivirus tray.
        private static readonly string[] EssentialHints =
        {
            "realtek", "rtkaud", "rthdvcpl", "waves", "maxxaudio", "nahimic", "dolby", "dts",
            "nvidia", "nvcontainer", "nvbackend", "amd", "radeon", "atiedxx", "igfx", "iastor",
            "synaptics", "elan", "etdctrl", "alps", "precision touchpad",
            "logitech", "lghub", "razer", "synapse", "steelseries", "corsair", "icue", "armoury", "asus",
            "msi center", "dragon center", "lenovo vantage", "hp hotkey", "dell", "fnhotkey", "hotkey",
            "bluetooth", "btvstack", "securityhealth", "windows defender", "avast", "avg", "bitdefender",
            "kaspersky", "norton", "mcafee", "eset", "malwarebytes", "sophos", "trend micro", "webroot",
            "f-secure", "panda", "comodo", "glasswire", "wacom", "tablet"
        };

        /// <summary>Driver helpers and security software. Never parked by the bulk button.</summary>
        public static bool IsEssential(StartupEntry e)
        {
            string s = (e.Name + " " + e.Command).ToLowerInvariant();
            // Short hints ("amd", "avg", "dell") only count at the start of a word, otherwise
            // "ProgramData" would match "amd" and half the list would be "essential".
            string[] words = System.Text.RegularExpressions.Regex.Split(s, "[^a-z0-9]+");
            for (int i = 0; i < EssentialHints.Length; i++)
            {
                string h = EssentialHints[i];
                if (h.Length >= 5 || h.IndexOf(' ') >= 0)
                {
                    if (s.IndexOf(h, StringComparison.Ordinal) >= 0) return true;
                }
                else
                {
                    foreach (string w in words)
                        if (w.StartsWith(h, StringComparison.Ordinal)) return true;
                }
            }
            return false;
        }

        public static int DisableAllThirdParty(List<StartupEntry> entries, Action<string> progress)
        {
            int n = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                StartupEntry e = entries[i];
                if (!e.Enabled || e.Microsoft || IsEssential(e)) continue;
                if (progress != null) progress(e.Name);
                if (Disable(e)) n++;
            }
            return n;
        }

        /// <summary>Re-enables everything currently parked. Returns how many came back.</summary>
        public static int EnableAll(List<StartupEntry> entries)
        {
            int n = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Enabled) continue;
                if (Enable(entries[i])) n++;
            }
            return n;
        }
    }
}
