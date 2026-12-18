using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace VekzyTweaks
{
    /// <summary>
    /// RAM cleaner. Works the same way as Windows Memory Cleaner: it asks the
    /// kernel to drop each memory area in turn, then shows how much came back.
    ///
    ///   working sets        pages apps hold but aren't using
    ///   system file cache   the kernel's own file cache
    ///   modified page list  dirty pages waiting to be written out
    ///   standby list        cached pages (low priority first, then all)
    ///   combined pages      duplicate pages Windows merged
    ///   registry cache      unflushed registry hive data
    ///   modified file cache dirty file data on each volume
    ///
    /// Needs admin. Every step is independent, so one failing (old Windows,
    /// missing privilege) doesn't stop the others.
    /// </summary>
    public static class Cleaner
    {
        public sealed class Area
        {
            public string Name;
            public bool Ok;
            public string Note = "";
        }

        public sealed class Result
        {
            public ulong AvailBefore;
            public ulong AvailAfter;
            public uint LoadBefore;
            public uint LoadAfter;
            public List<Area> Areas = new List<Area>();

            public long FreedBytes
            {
                get { return (long)AvailAfter - (long)AvailBefore; }
            }
        }

        private const int SystemMemoryListInformation = 80;
        private const int SystemCombinePhysicalMemoryInformation = 130;
        private const int SystemRegistryReconciliationInformation = 155;

        private const int MemoryEmptyWorkingSets = 2;
        private const int MemoryFlushModifiedList = 3;
        private const int MemoryPurgeStandbyList = 4;
        private const int MemoryPurgeLowPriorityStandbyList = 5;

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryCombineInformationEx
        {
            public IntPtr Handle;
            public UIntPtr PagesCombined;
            public uint Flags;
        }

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(int infoClass, ref int info, int length);

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(int infoClass, ref MemoryCombineInformationEx info, int length);

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(int infoClass, IntPtr info, int length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetSystemFileCacheSize(IntPtr min, IntPtr max, int flags);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr security,
            uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushFileBuffers(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string system, string name, out long luid);

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct TokenPrivilege
        {
            public uint Count;
            public long Luid;
            public uint Attributes;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll,
            ref TokenPrivilege state, uint len, IntPtr prev, IntPtr retLen);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        private static void Privilege(string name)
        {
            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), 0x0020 | 0x0008, out token)) return;
            try
            {
                TokenPrivilege tp = new TokenPrivilege();
                if (!LookupPrivilegeValue(null, name, out tp.Luid)) return;
                tp.Count = 1;
                tp.Attributes = 0x2;
                AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            }
            finally { CloseHandle(token); }
        }

        private static string Code(int status)
        {
            return "0x" + status.ToString("X8");
        }

        private static Area MemoryList(string name, int command)
        {
            Area a = new Area();
            a.Name = name;
            int cmd = command;
            int rc = NtSetSystemInformation(SystemMemoryListInformation, ref cmd, sizeof(int));
            a.Ok = rc == 0;
            if (!a.Ok) a.Note = Code(rc);
            return a;
        }

        private static Area FileCache()
        {
            Area a = new Area();
            a.Name = "System file cache";
            a.Ok = SetSystemFileCacheSize((IntPtr)(-1), (IntPtr)(-1), 0);
            if (!a.Ok) a.Note = "error " + Marshal.GetLastWin32Error();
            return a;
        }

        private static Area CombinedPages()
        {
            Area a = new Area();
            a.Name = "Combined page list";
            MemoryCombineInformationEx info = new MemoryCombineInformationEx();
            int rc = NtSetSystemInformation(SystemCombinePhysicalMemoryInformation, ref info,
                Marshal.SizeOf(typeof(MemoryCombineInformationEx)));
            a.Ok = rc == 0;
            if (a.Ok) a.Note = info.PagesCombined.ToUInt64() + " pages";
            else a.Note = Code(rc);   // page combining is off on this PC, or Windows is too old
            return a;
        }

        private static Area RegistryCache()
        {
            Area a = new Area();
            a.Name = "Registry cache";
            int rc = NtSetSystemInformation(SystemRegistryReconciliationInformation, IntPtr.Zero, 0);
            a.Ok = rc == 0;
            if (!a.Ok) a.Note = Code(rc);
            return a;
        }

        private static Area ModifiedFileCache()
        {
            Area a = new Area();
            a.Name = "Modified file cache";
            int flushed = 0;
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady || (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable)) continue;
                    string vol = @"\\.\" + d.Name.TrimEnd('\\');
                    IntPtr h = CreateFile(vol, 0x40000000 /* GENERIC_WRITE */, 0x3 /* share read+write */,
                        IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
                    if (h == IntPtr.Zero || h == (IntPtr)(-1)) continue;
                    try { if (FlushFileBuffers(h)) flushed++; }
                    finally { CloseHandle(h); }
                }
                catch { }
            }
            a.Ok = flushed > 0;
            a.Note = flushed + " volume" + (flushed == 1 ? "" : "s");
            return a;
        }

        /// <summary>Runs every area in order and reports what came back.</summary>
        public static Result Run(Action<Area> each)
        {
            Privilege("SeProfileSingleProcessPrivilege");
            Privilege("SeIncreaseQuotaPrivilege");

            Result r = new Result();
            Memory.Snapshot before = Memory.Read();
            r.AvailBefore = before.AvailPhysBytes;
            r.LoadBefore = before.LoadPercent;

            // Order matters: emptying working sets pushes pages onto the
            // modified and standby lists, so those get cleared after it.
            Func<Area>[] steps =
            {
                delegate { return MemoryList("Working sets", MemoryEmptyWorkingSets); },
                FileCache,
                ModifiedFileCache,
                delegate { return MemoryList("Modified page list", MemoryFlushModifiedList); },
                delegate { return MemoryList("Standby list (low priority)", MemoryPurgeLowPriorityStandbyList); },
                delegate { return MemoryList("Standby list", MemoryPurgeStandbyList); },
                CombinedPages,
                RegistryCache
            };

            foreach (Func<Area> step in steps)
            {
                Area a;
                try { a = step(); }
                catch (Exception ex) { a = new Area(); a.Name = "?"; a.Note = ex.Message; }
                r.Areas.Add(a);
                Logger.Line("ram clean: " + a.Name + " " + (a.Ok ? "ok" : "failed") + " " + a.Note);
                if (each != null) each(a);
            }

            Memory.Snapshot after = Memory.Read();
            r.AvailAfter = after.AvailPhysBytes;
            r.LoadAfter = after.LoadPercent;
            Logger.Ok("ram clean freed " + Memory.FormatMb((ulong)Math.Max(0, r.FreedBytes)));
            return r;
        }

        /// <summary>
        /// The light version for the background task: standby lists and working
        /// sets only, so it never throws away the file cache every few minutes.
        /// </summary>
        public static void Quick()
        {
            Privilege("SeProfileSingleProcessPrivilege");
            Privilege("SeIncreaseQuotaPrivilege");
            MemoryList("Working sets", MemoryEmptyWorkingSets);
            MemoryList("Standby list (low priority)", MemoryPurgeLowPriorityStandbyList);
            MemoryList("Standby list", MemoryPurgeStandbyList);
        }
    }
}
