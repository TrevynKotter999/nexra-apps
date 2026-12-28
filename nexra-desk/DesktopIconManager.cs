using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace NexraDesk
{
    public static class DesktopIconManager
    {
        private const int LVM_FIRST = 0x1000;
        private const int LVM_GETITEMCOUNT = LVM_FIRST + 4;
        private const int LVM_GETITEMPOSITION = LVM_FIRST + 16;
        private const int LVM_SETITEMPOSITION32 = LVM_FIRST + 49;
        private const int LVM_GETITEMTEXTW = LVM_FIRST + 115;

        private const uint PROCESS_VM_OPERATION = 0x0008;
        private const uint PROCESS_VM_READ = 0x0010;
        private const uint PROCESS_VM_WRITE = 0x0020;

        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint PAGE_READWRITE = 0x04;

        private const int MAX_TEXT_CHARS = 260;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LVITEM64
        {
            public uint mask;
            public int iItem;
            public int iSubItem;
            public uint state;
            public uint stateMask;
            public IntPtr pszText;
            public int cchTextMax;
            public int iImage;
            public IntPtr lParam;
            public int iIndent;
            public int iGroupId;
            public uint cColumns;
            public IntPtr puColumns;
            public IntPtr piColFmt;
            public int iGroup;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll")]
        private static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll")]
        private static extern bool VirtualFreeEx(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint dwFreeType);

        [DllImport("kernel32.dll")]
        private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, uint nSize, out IntPtr lpNumberOfBytesWritten);

        [DllImport("kernel32.dll")]
        private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, uint nSize, out IntPtr lpNumberOfBytesRead);

        private static IntPtr GetDesktopListViewHandle()
        {
            IntPtr progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
            {
                IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView != IntPtr.Zero)
                {
                    IntPtr lv = FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView");
                    if (lv != IntPtr.Zero) return lv;
                }
            }

            IntPtr found = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                IntPtr defView = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView != IntPtr.Zero)
                {
                    IntPtr lv = FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView");
                    if (lv != IntPtr.Zero)
                    {
                        found = lv;
                        return false;
                    }
                }
                return true;
            }, IntPtr.Zero);

            return found;
        }

        private static byte[] StructToBytes<T>(T str) where T : struct
        {
            int size = Marshal.SizeOf(typeof(T));
            byte[] arr = new byte[size];
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(str, ptr, false);
                Marshal.Copy(ptr, arr, 0, size);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
            return arr;
        }

        private static T BytesToStruct<T>(byte[] arr) where T : struct
        {
            int size = Marshal.SizeOf(typeof(T));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.Copy(arr, 0, ptr, size);
                return (T)Marshal.PtrToStructure(ptr, typeof(T));
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        public static List<DesktopIconInfo> CaptureCurrent()
        {
            var icons = new List<DesktopIconInfo>();
            IntPtr listView = GetDesktopListViewHandle();
            if (listView == IntPtr.Zero) return icons;

            int count = SendMessage(listView, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero).ToInt32();
            if (count <= 0) return icons;

            uint pid;
            GetWindowThreadProcessId(listView, out pid);
            IntPtr hProcess = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
            if (hProcess == IntPtr.Zero) return icons;

            int lvItemSize = Marshal.SizeOf(typeof(LVITEM64));
            int pointSize = Marshal.SizeOf(typeof(POINT));
            int textBytes = MAX_TEXT_CHARS * 2;

            IntPtr remoteLvItem = IntPtr.Zero;
            IntPtr remoteText = IntPtr.Zero;
            IntPtr remotePoint = IntPtr.Zero;

            try
            {
                remoteLvItem = VirtualAllocEx(hProcess, IntPtr.Zero, (uint)lvItemSize, MEM_COMMIT, PAGE_READWRITE);
                remoteText = VirtualAllocEx(hProcess, IntPtr.Zero, (uint)textBytes, MEM_COMMIT, PAGE_READWRITE);
                remotePoint = VirtualAllocEx(hProcess, IntPtr.Zero, (uint)pointSize, MEM_COMMIT, PAGE_READWRITE);

                if (remoteLvItem == IntPtr.Zero || remoteText == IntPtr.Zero || remotePoint == IntPtr.Zero)
                    return icons;

                for (int i = 0; i < count; i++)
                {
                    var item = new LVITEM64
                    {
                        iItem = i,
                        iSubItem = 0,
                        pszText = remoteText,
                        cchTextMax = MAX_TEXT_CHARS
                    };

                    byte[] itemBytes = StructToBytes(item);
                    IntPtr written;
                    WriteProcessMemory(hProcess, remoteLvItem, itemBytes, (uint)lvItemSize, out written);

                    int len = SendMessage(listView, LVM_GETITEMTEXTW, new IntPtr(i), remoteLvItem).ToInt32();
                    byte[] textBuf = new byte[textBytes];
                    IntPtr read;
                    ReadProcessMemory(hProcess, remoteText, textBuf, (uint)textBytes, out read);
                    string name = len > 0
                        ? Encoding.Unicode.GetString(textBuf, 0, Math.Min(len * 2, textBytes)).TrimEnd('\0')
                        : "";

                    SendMessage(listView, LVM_GETITEMPOSITION, new IntPtr(i), remotePoint);
                    byte[] ptBuf = new byte[pointSize];
                    ReadProcessMemory(hProcess, remotePoint, ptBuf, (uint)pointSize, out read);
                    POINT pt = BytesToStruct<POINT>(ptBuf);

                    if (!string.IsNullOrEmpty(name))
                    {
                        icons.Add(new DesktopIconInfo
                        {
                            Name = name,
                            X = pt.X,
                            Y = pt.Y
                        });
                    }
                }
            }
            finally
            {
                if (remoteLvItem != IntPtr.Zero) VirtualFreeEx(hProcess, remoteLvItem, 0, MEM_RELEASE);
                if (remoteText != IntPtr.Zero) VirtualFreeEx(hProcess, remoteText, 0, MEM_RELEASE);
                if (remotePoint != IntPtr.Zero) VirtualFreeEx(hProcess, remotePoint, 0, MEM_RELEASE);
                CloseHandle(hProcess);
            }

            return icons;
        }

        public static int RestoreLayout(List<DesktopIconInfo> savedIcons)
        {
            if (savedIcons == null || savedIcons.Count == 0) return 0;

            IntPtr listView = GetDesktopListViewHandle();
            if (listView == IntPtr.Zero) return 0;

            int count = SendMessage(listView, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero).ToInt32();
            if (count <= 0) return 0;

            var savedMap = new Dictionary<string, DesktopIconInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var ic in savedIcons)
            {
                if (!string.IsNullOrEmpty(ic.Name) && !savedMap.ContainsKey(ic.Name))
                    savedMap[ic.Name] = ic;
            }

            uint pid;
            GetWindowThreadProcessId(listView, out pid);
            IntPtr hProcess = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
            if (hProcess == IntPtr.Zero) return 0;

            int lvItemSize = Marshal.SizeOf(typeof(LVITEM64));
            int pointSize = Marshal.SizeOf(typeof(POINT));
            int textBytes = MAX_TEXT_CHARS * 2;

            IntPtr remoteLvItem = IntPtr.Zero;
            IntPtr remoteText = IntPtr.Zero;
            IntPtr remotePoint = IntPtr.Zero;
            int restored = 0;

            try
            {
                remoteLvItem = VirtualAllocEx(hProcess, IntPtr.Zero, (uint)lvItemSize, MEM_COMMIT, PAGE_READWRITE);
                remoteText = VirtualAllocEx(hProcess, IntPtr.Zero, (uint)textBytes, MEM_COMMIT, PAGE_READWRITE);
                remotePoint = VirtualAllocEx(hProcess, IntPtr.Zero, (uint)pointSize, MEM_COMMIT, PAGE_READWRITE);

                if (remoteLvItem == IntPtr.Zero || remoteText == IntPtr.Zero || remotePoint == IntPtr.Zero)
                    return 0;

                for (int i = 0; i < count; i++)
                {
                    var item = new LVITEM64
                    {
                        iItem = i,
                        iSubItem = 0,
                        pszText = remoteText,
                        cchTextMax = MAX_TEXT_CHARS
                    };

                    byte[] itemBytes = StructToBytes(item);
                    IntPtr written;
                    WriteProcessMemory(hProcess, remoteLvItem, itemBytes, (uint)lvItemSize, out written);

                    int len = SendMessage(listView, LVM_GETITEMTEXTW, new IntPtr(i), remoteLvItem).ToInt32();
                    byte[] textBuf = new byte[textBytes];
                    IntPtr read;
                    ReadProcessMemory(hProcess, remoteText, textBuf, (uint)textBytes, out read);
                    string name = len > 0
                        ? Encoding.Unicode.GetString(textBuf, 0, Math.Min(len * 2, textBytes)).TrimEnd('\0')
                        : "";

                    DesktopIconInfo target;
                    if (!string.IsNullOrEmpty(name) && savedMap.TryGetValue(name, out target))
                    {
                        var pt = new POINT { X = target.X, Y = target.Y };
                        byte[] ptBytes = StructToBytes(pt);
                        WriteProcessMemory(hProcess, remotePoint, ptBytes, (uint)pointSize, out written);
                        SendMessage(listView, LVM_SETITEMPOSITION32, new IntPtr(i), remotePoint);
                        restored++;
                    }
                }
            }
            finally
            {
                if (remoteLvItem != IntPtr.Zero) VirtualFreeEx(hProcess, remoteLvItem, 0, MEM_RELEASE);
                if (remoteText != IntPtr.Zero) VirtualFreeEx(hProcess, remoteText, 0, MEM_RELEASE);
                if (remotePoint != IntPtr.Zero) VirtualFreeEx(hProcess, remotePoint, 0, MEM_RELEASE);
                CloseHandle(hProcess);
            }

            return restored;
        }
    }
}
