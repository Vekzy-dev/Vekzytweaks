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
            DEVMODE dm = NewMode();
            if (!EnumDisplaySettings(device, ENUM_CURRENT_SETTINGS, ref dm)) return false;
            dm.dmDisplayFrequency = hz;
            dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY;
            int r = ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
            if (r != 0) Logger.Warn("refresh rate " + device + " -> " + hz + " Hz failed, code " + r);
            return r == 0;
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
