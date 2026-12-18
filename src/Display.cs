using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace VekzyTweaks
{
    /// <summary>
    /// Monitor refresh rates. Windows often leaves a 144/165/240 Hz screen at 60 Hz
    /// after a driver install or a new cable, and most people never notice.
    /// This finds the highest rate each monitor supports at its current
    /// resolution and switches to it.
    /// </summary>
    public static class Display
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields;
            public int dmPositionX, dmPositionY;
            public int dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string device, int index, ref DISPLAY_DEVICE dd, int flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsEx(string device, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr param);

        private const int ENUM_CURRENT_SETTINGS = -1;
        private const int ATTACHED_TO_DESKTOP = 0x1;
        private const int DM_INTERLACED = 0x2;
        private const int DM_PELSWIDTH = 0x80000, DM_PELSHEIGHT = 0x100000, DM_DISPLAYFREQUENCY = 0x400000;
        private const int CDS_UPDATEREGISTRY = 0x1;

        public sealed class Screen
        {
            public string Device = "";
            public string Name = "";
            public int Width, Height, Current, Max;
        }

        private static DEVMODE NewMode()
        {
            DEVMODE dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            return dm;
        }

        /// <summary>Every monitor on the desktop with its current and best refresh rate.</summary>
        public static List<Screen> Screens()
        {
            List<Screen> list = new List<Screen>();
            for (int i = 0; i < 16; i++)
            {
                DISPLAY_DEVICE dd = new DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (!EnumDisplayDevices(null, i, ref dd, 0)) break;
                if ((dd.StateFlags & ATTACHED_TO_DESKTOP) == 0) continue;

                DEVMODE cur = NewMode();
                if (!EnumDisplaySettings(dd.DeviceName, ENUM_CURRENT_SETTINGS, ref cur)) continue;

                Screen s = new Screen();
                s.Device = dd.DeviceName;
                s.Name = dd.DeviceString;
                s.Width = cur.dmPelsWidth;
                s.Height = cur.dmPelsHeight;
                s.Current = cur.dmDisplayFrequency;
                s.Max = cur.dmDisplayFrequency;

                // only modes at the same resolution and colour depth, never interlaced
                DEVMODE m = NewMode();
                for (int k = 0; EnumDisplaySettings(dd.DeviceName, k, ref m); k++)
                {
                    if (m.dmPelsWidth == cur.dmPelsWidth && m.dmPelsHeight == cur.dmPelsHeight &&
                        m.dmBitsPerPel == cur.dmBitsPerPel && (m.dmDisplayFlags & DM_INTERLACED) == 0 &&
                        m.dmDisplayFrequency > s.Max)
                        s.Max = m.dmDisplayFrequency;
                    m = NewMode();
                }
                list.Add(s);
            }
            return list;
        }

        /// <summary>Sets one monitor's refresh rate, keeping its resolution. True on success.</summary>
        public static bool SetRate(string device, int hz)
        {
            return Change(device, hz, CDS_UPDATEREGISTRY);
        }

        private static bool Change(string device, int hz, int flags)
        {
            DEVMODE dm = NewMode();
            if (!EnumDisplaySettings(device, ENUM_CURRENT_SETTINGS, ref dm)) return false;
            dm.dmDisplayFrequency = hz;
            dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY;
            int r = ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, flags, IntPtr.Zero);
            if (r != 0) Logger.Warn("refresh rate " + device + " -> " + hz + " Hz failed, code " + r + " (flags " + flags + ")");
            return r == 0;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxTimeoutW")]
        private static extern int MessageBoxTimeout(IntPtr hwnd, string text, string caption, uint type, short lang, int ms);

        private const int CDS_TEST = 0x2;
        private const uint MB_YESNO = 0x4, MB_ICONQUESTION = 0x20, MB_DEFBUTTON2 = 0x100,
                           MB_TOPMOST = 0x40000, MB_SETFOREGROUND = 0x10000;
        private const int IDYES = 6;

        /// <summary>
        /// Like the Windows Settings "Keep these display settings?" prompt. Monitors
        /// sometimes list rates they can't actually show (bad EDID, cheap HDMI cable),
        /// and switching to one leaves a black "out of range" screen. So: ask the
        /// driver first, switch without saving, and only save if the user clicks Yes
        /// within 15 seconds. Black screen means nobody clicks, so it switches back.
        /// </summary>
        public static bool SetRateConfirmed(string device, string name, int from, int to)
        {
            if (!Change(device, to, CDS_TEST)) return false;
            if (!Change(device, to, 0)) return false;          // temporary, not saved

            int answer = MessageBoxTimeout(IntPtr.Zero,
                name + " is now running at " + to + " Hz.\n\n" +
                "Can you see this message clearly? Click Yes to keep it.\n" +
                "If you do nothing it goes back to " + from + " Hz in 15 seconds.",
                "VekzyTweaks - keep this refresh rate?",
                MB_YESNO | MB_ICONQUESTION | MB_DEFBUTTON2 | MB_TOPMOST | MB_SETFOREGROUND, 0, 15000);

            if (answer == IDYES && Change(device, to, CDS_UPDATEREGISTRY)) return true;

            Change(device, from, CDS_UPDATEREGISTRY);
            Logger.Warn("refresh rate " + to + " Hz on " + name + " not confirmed, put back to " + from + " Hz");
            return false;
        }

        /// <summary>Remembered as "device=hz;device=hz" so revert can put each screen back.</summary>
        public static string Describe(List<Screen> screens)
        {
            List<string> parts = new List<string>();
            foreach (Screen s in screens) parts.Add(s.Device + "=" + s.Current.ToString(CultureInfo.InvariantCulture));
            return string.Join(";", parts.ToArray());
        }
    }
}
