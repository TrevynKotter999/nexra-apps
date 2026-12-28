using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace NexraDesk
{
    public static class WindowLayoutManager
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPlacement(IntPtr hWnd, [In] ref WINDOWPLACEMENT lpwndpl);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private static bool IsAppWindow(IntPtr hWnd, out string title, out string procName)
        {
            title = "";
            procName = "";

            if (!IsWindowVisible(hWnd)) return false;

            int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOOLWINDOW) != 0) return false;

            int len = GetWindowTextLength(hWnd);
            if (len <= 0) return false;

            var sb = new StringBuilder(len + 1);
            GetWindowText(hWnd, sb, sb.Capacity);
            title = sb.ToString();

            var cls = new StringBuilder(128);
            GetClassName(hWnd, cls, cls.Capacity);
            string className = cls.ToString();
            if (className == "Progman" || className == "WorkerW" || className == "Shell_TrayWnd" ||
                className == "Windows.UI.Core.CoreWindow" || className == "ApplicationFrameWindow")
            {
                if (className != "ApplicationFrameWindow")
                    return false;
            }

            uint pid;
            GetWindowThreadProcessId(hWnd, out pid);
            if (pid == (uint)Process.GetCurrentProcess().Id)
                return false;

            try
            {
                using (var p = Process.GetProcessById((int)pid))
                {
                    procName = p.ProcessName;
                }
            }
            catch
            {
                return false;
            }

            if (string.Equals(procName, "TextInputHost", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(procName, "SearchHost", StringComparison.OrdinalIgnoreCase))
                return false;

            return true;
        }

        public static List<WindowLayoutInfo> CaptureCurrent()
        {
            var list = new List<WindowLayoutInfo>();

            EnumWindows((hWnd, lParam) =>
            {
                string title, procName;
                if (!IsAppWindow(hWnd, out title, out procName))
                    return true;

                var wp = new WINDOWPLACEMENT();
                wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                if (GetWindowPlacement(hWnd, ref wp))
                {
                    list.Add(new WindowLayoutInfo
                    {
                        ProcessName = procName,
                        Title = title,
                        Left = wp.rcNormalPosition.Left,
                        Top = wp.rcNormalPosition.Top,
                        Right = wp.rcNormalPosition.Right,
                        Bottom = wp.rcNormalPosition.Bottom,
                        ShowCmd = wp.showCmd
                    });
                }

                return true;
            }, IntPtr.Zero);

            return list;
        }

        public static int RestoreLayout(List<WindowLayoutInfo> savedWindows)
        {
            if (savedWindows == null || savedWindows.Count == 0) return 0;

            var liveWindows = new List<Tuple<IntPtr, string, string>>();
            EnumWindows((hWnd, lParam) =>
            {
                string title, procName;
                if (IsAppWindow(hWnd, out title, out procName))
                    liveWindows.Add(Tuple.Create(hWnd, procName, title));
                return true;
            }, IntPtr.Zero);

            var usedHwnds = new HashSet<IntPtr>();
            int restored = 0;

            foreach (var saved in savedWindows)
            {
                IntPtr match = IntPtr.Zero;

                // Exact process + title match first
                foreach (var live in liveWindows)
                {
                    if (usedHwnds.Contains(live.Item1)) continue;
                    if (string.Equals(live.Item2, saved.ProcessName, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(live.Item3, saved.Title, StringComparison.OrdinalIgnoreCase))
                    {
                        match = live.Item1;
                        break;
                    }
                }

                // Fallback: process name match
                if (match == IntPtr.Zero)
                {
                    foreach (var live in liveWindows)
                    {
                        if (usedHwnds.Contains(live.Item1)) continue;
                        if (string.Equals(live.Item2, saved.ProcessName, StringComparison.OrdinalIgnoreCase))
                        {
                            match = live.Item1;
                            break;
                        }
                    }
                }

                if (match != IntPtr.Zero)
                {
                    usedHwnds.Add(match);
                    var wp = new WINDOWPLACEMENT();
                    wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                    if (GetWindowPlacement(match, ref wp))
                    {
                        wp.rcNormalPosition = new RECT
                        {
                            Left = saved.Left,
                            Top = saved.Top,
                            Right = saved.Right,
                            Bottom = saved.Bottom
                        };
                        wp.showCmd = saved.ShowCmd;
                        if (SetWindowPlacement(match, ref wp))
                            restored++;
                    }
                }
            }

            return restored;
        }
    }
}
