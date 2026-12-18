using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VekzyTweaks
{
    /// <summary>
    /// Frees the standby list, the system file cache, and idle working sets.
    /// This is what actually drops the number Task Manager shows as "In use".
    /// The standby list is cache, not pressure - purging it costs a cold read
    /// later, so this is offered as a button, never as a background loop.
    /// </summary>
    public static class Memory
    {
        private const int SystemMemoryListInformation = 80;
        private const int MemoryPurgeStandbyList = 4;
        private const int MemoryEmptyWorkingSets = 2;
        private const int MemoryFlushModifiedList = 3;
        private const int SePrivilegeEnabled = 0x2;

        [StructLayout(LayoutKind.Sequential)]
        private struct Luid
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LuidAndAttributes
        {
            public Luid Luid;
            public uint Attributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TokenPrivileges
        {
            public uint PrivilegeCount;
            public LuidAndAttributes Privilege;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string system, string name, out Luid luid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll,
            ref TokenPrivileges newState, uint bufferLength, IntPtr previous, IntPtr returnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtSetSystemInformation(int infoClass, ref int info, int length);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool EmptyWorkingSet(IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetPhysicallyInstalledSystemMemory(out ulong kilobytes);

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatusEx
        {
            public uint Length;
            public uint MemoryLoad;
            public ulong TotalPhys;
            public ulong AvailPhys;
            public ulong TotalPageFile;
            public ulong AvailPageFile;
            public ulong TotalVirtual;
            public ulong AvailVirtual;
            public ulong AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

        // ------------------------------------------------------------------ info

        public sealed class Snapshot
        {
            public ulong InstalledKb;
            public ulong TotalPhysBytes;
            public ulong AvailPhysBytes;
            public uint LoadPercent;

            public double InstalledGb { get { return Math.Round(InstalledKb / 1024.0 / 1024.0, 2); } }
            public double TotalGb { get { return Math.Round(TotalPhysBytes / 1024.0 / 1024.0 / 1024.0, 2); } }
            public double AvailGb { get { return Math.Round(AvailPhysBytes / 1024.0 / 1024.0 / 1024.0, 2); } }
            public double UsedGb { get { return Math.Round((TotalPhysBytes - AvailPhysBytes) / 1024.0 / 1024.0 / 1024.0, 2); } }
        }

        public static Snapshot Read()
        {
            Snapshot s = new Snapshot();
            ulong kb;
            if (GetPhysicallyInstalledSystemMemory(out kb)) s.InstalledKb = kb;

            MemoryStatusEx m = new MemoryStatusEx();
            m.Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx));
            if (GlobalMemoryStatusEx(ref m))
            {
                s.TotalPhysBytes = m.TotalPhys;
                s.AvailPhysBytes = m.AvailPhys;
                s.LoadPercent = m.MemoryLoad;
            }
            if (s.InstalledKb == 0) s.InstalledKb = s.TotalPhysBytes / 1024;
            return s;
        }

        // --------------------------------------------------------------- actions

        private static bool EnablePrivilege(string name)
        {
            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), 0x0020 | 0x0008, out token)) return false;
            try
            {
                Luid luid;
                if (!LookupPrivilegeValue(null, name, out luid)) return false;
                TokenPrivileges tp = new TokenPrivileges();
                tp.PrivilegeCount = 1;
                tp.Privilege.Luid = luid;
                tp.Privilege.Attributes = SePrivilegeEnabled;
                return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            }
            finally { CloseHandle(token); }
        }

        /// <summary>Drops the standby (cached) list. Instant, safe, reclaims cached pages.</summary>
        public static bool PurgeStandbyList()
        {
            EnablePrivilege("SeProfileSingleProcessPrivilege");
            EnablePrivilege("SeIncreaseQuotaPrivilege");
            int command = MemoryPurgeStandbyList;
            int rc = NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int));
            if (rc == 0) Logger.Ok("standby list purged");
            else Logger.Warn("standby purge rc=" + rc);
            return rc == 0;
        }

        public static bool FlushModifiedList()
        {
            EnablePrivilege("SeProfileSingleProcessPrivilege");
            int command = MemoryFlushModifiedList;
            return NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int)) == 0;
        }

        public static bool EmptyWorkingSets()
        {
            EnablePrivilege("SeProfileSingleProcessPrivilege");
            int command = MemoryEmptyWorkingSets;
            return NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int)) == 0;
        }

        /// <summary>
        /// Trims the working set of every process we are allowed to touch.
        /// Skips protected and critical processes - they fail the open and are ignored.
        /// </summary>
        public static int TrimProcesses(Action<string> progress)
        {
            int trimmed = 0;
            Process[] all;
            try { all = Process.GetProcesses(); }
            catch { return 0; }

            for (int i = 0; i < all.Length; i++)
            {
                Process p = all[i];
                try
                {
                    IntPtr h = OpenProcess(0x0100 | 0x0400, false, p.Id); // QUERY_LIMITED | SET_QUOTA
                    if (h == IntPtr.Zero) continue;
                    try
                    {
                        if (SetProcessWorkingSetSize(h, (IntPtr)(-1), (IntPtr)(-1))) trimmed++;
                    }
                    finally { CloseHandle(h); }
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            if (progress != null) progress("trimmed " + trimmed + " process working sets");
            Logger.Ok("working sets trimmed: " + trimmed);
            return trimmed;
        }

        public static string FormatMb(ulong bytes)
        {
            return Math.Round(bytes / 1024.0 / 1024.0, 0).ToString("0") + " MB";
        }
    }
}
