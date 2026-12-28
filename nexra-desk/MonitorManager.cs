using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace NexraDesk
{
    public static class MonitorManager
    {
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x00000001;
        private const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x00000004;

        private const int DM_POSITION = 0x00000020;
        private const int DM_DISPLAYORIENTATION = 0x00000080;
        private const int DM_PELSWIDTH = 0x00080000;
        private const int DM_PELSHEIGHT = 0x00100000;
        private const int DM_DISPLAYFREQUENCY = 0x00400000;

        private const int CDS_UPDATEREGISTRY = 0x00000001;
        private const int CDS_SET_PRIMARY = 0x00000010;
        private const int CDS_NORESET = 0x10000000;
        private const int DISP_CHANGE_SUCCESSFUL = 0;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettingsEx(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsEx(string lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int ChangeDisplaySettingsEx(string lpszDeviceName, IntPtr lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

        public static List<MonitorConfig> CaptureCurrent()
        {
            var result = new List<MonitorConfig>();
            var adapter = new DISPLAY_DEVICE();
            adapter.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));

            for (uint i = 0; EnumDisplayDevices(null, i, ref adapter, 0); i++)
            {
                if ((adapter.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0)
                {
                    var dm = new DEVMODE();
                    dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));

                    if (EnumDisplaySettingsEx(adapter.DeviceName, ENUM_CURRENT_SETTINGS, ref dm, 0))
                    {
                        var monitor = new DISPLAY_DEVICE();
                        monitor.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                        string monitorId = "";
                        string friendly = adapter.DeviceString ?? "Display";

                        if (EnumDisplayDevices(adapter.DeviceName, 0, ref monitor, 0))
                        {
                            monitorId = monitor.DeviceID ?? "";
                            if (!string.IsNullOrWhiteSpace(monitor.DeviceString))
                                friendly = monitor.DeviceString;
                        }

                        bool isPrimary = (adapter.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0 ||
                                         (dm.dmPositionX == 0 && dm.dmPositionY == 0);

                        result.Add(new MonitorConfig
                        {
                            DeviceName = adapter.DeviceName,
                            MonitorId = monitorId,
                            FriendlyName = friendly,
                            X = dm.dmPositionX,
                            Y = dm.dmPositionY,
                            Width = dm.dmPelsWidth,
                            Height = dm.dmPelsHeight,
                            Frequency = dm.dmDisplayFrequency,
                            Orientation = dm.dmDisplayOrientation,
                            IsPrimary = isPrimary
                        });
                    }
                }

                adapter = new DISPLAY_DEVICE();
                adapter.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            }

            return result;
        }

        public static string ApplyLayout(List<MonitorConfig> savedMonitors, out int appliedCount)
        {
            appliedCount = 0;
            if (savedMonitors == null || savedMonitors.Count == 0)
                return "No monitors in preset.";

            var current = CaptureCurrent();
            if (current.Count == 0)
                return "No active displays detected.";

            var usedCurrent = new HashSet<string>();
            var pairs = new List<Tuple<MonitorConfig, MonitorConfig>>();

            // Pass 1: Match by hardware MonitorId
            foreach (var saved in savedMonitors)
            {
                if (string.IsNullOrWhiteSpace(saved.MonitorId)) continue;
                foreach (var cur in current)
                {
                    if (usedCurrent.Contains(cur.DeviceName)) continue;
                    if (string.Equals(cur.MonitorId, saved.MonitorId, StringComparison.OrdinalIgnoreCase))
                    {
                        pairs.Add(Tuple.Create(saved, cur));
                        usedCurrent.Add(cur.DeviceName);
                        break;
                    }
                }
            }

            // Pass 2: Match remaining by DeviceName (e.g. \\.\DISPLAY1)
            foreach (var saved in savedMonitors)
            {
                if (pairs.Exists(p => p.Item1 == saved)) continue;
                foreach (var cur in current)
                {
                    if (usedCurrent.Contains(cur.DeviceName)) continue;
                    if (string.Equals(cur.DeviceName, saved.DeviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        pairs.Add(Tuple.Create(saved, cur));
                        usedCurrent.Add(cur.DeviceName);
                        break;
                    }
                }
            }

            // Pass 3: Fallback by order
            foreach (var saved in savedMonitors)
            {
                if (pairs.Exists(p => p.Item1 == saved)) continue;
                foreach (var cur in current)
                {
                    if (usedCurrent.Contains(cur.DeviceName)) continue;
                    pairs.Add(Tuple.Create(saved, cur));
                    usedCurrent.Add(cur.DeviceName);
                    break;
                }
            }

            if (pairs.Count == 0)
                return "Could not match any connected monitors.";

            bool anyPrimary = pairs.Exists(p => p.Item1.IsPrimary);
            int offsetX = 0;
            int offsetY = 0;
            if (!anyPrimary)
            {
                offsetX = -pairs[0].Item1.X;
                offsetY = -pairs[0].Item1.Y;
            }

            int errors = 0;
            for (int i = 0; i < pairs.Count; i++)
            {
                var saved = pairs[i].Item1;
                var cur = pairs[i].Item2;

                var dm = new DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (!EnumDisplaySettingsEx(cur.DeviceName, ENUM_CURRENT_SETTINGS, ref dm, 0))
                {
                    errors++;
                    continue;
                }

                bool setPrimary = saved.IsPrimary || (!anyPrimary && i == 0);
                dm.dmFields = DM_POSITION | DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYORIENTATION;
                dm.dmPositionX = setPrimary ? 0 : (saved.X + offsetX);
                dm.dmPositionY = setPrimary ? 0 : (saved.Y + offsetY);
                dm.dmPelsWidth = saved.Width;
                dm.dmPelsHeight = saved.Height;
                dm.dmDisplayOrientation = saved.Orientation;

                if (saved.Frequency > 0)
                {
                    dm.dmFields |= DM_DISPLAYFREQUENCY;
                    dm.dmDisplayFrequency = saved.Frequency;
                }

                uint flags = CDS_UPDATEREGISTRY | CDS_NORESET;
                if (setPrimary) flags |= CDS_SET_PRIMARY;

                int res = ChangeDisplaySettingsEx(cur.DeviceName, ref dm, IntPtr.Zero, flags, IntPtr.Zero);
                if (res == DISP_CHANGE_SUCCESSFUL)
                    appliedCount++;
                else
                    errors++;
            }

            int commitRes = ChangeDisplaySettingsEx(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
            if (commitRes != DISP_CHANGE_SUCCESSFUL && errors == 0)
                return "Monitor settings staged, commit returned code " + commitRes + ".";

            if (pairs.Count < savedMonitors.Count)
                return string.Format("Aligned {0} of {1} monitors (others disconnected).", appliedCount, savedMonitors.Count);

            return string.Format("Aligned {0} monitor(s).", appliedCount);
        }
    }
}
