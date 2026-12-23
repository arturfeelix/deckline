using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Deckline
{
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int L, T, R, B;
        public int W { get { return R - L; } }
        public int H { get { return B - T; } }
        public bool Contains(POINT p) { return p.X >= L && p.X < R && p.Y >= T && p.Y < B; }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG { public IntPtr hwnd; public uint message; public IntPtr w, l; public uint time; public POINT pt; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    public static class Native
    {
        public const int GWL_STYLE = -16, GWL_EXSTYLE = -20, GWLP_HWNDPARENT = -8;
        public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        public delegate bool MonitorEnumProc(IntPtr mon, IntPtr dc, ref RECT r, IntPtr p);

        [DllImport("user32")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc cb, IntPtr p);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFOEX mi);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool EnumDisplayDevices(string dev, uint i, ref DISPLAY_DEVICE dd, uint flags);
        [DllImport("user32")] public static extern IntPtr MonitorFromPoint(POINT p, uint flags);
        [DllImport("user32")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
        [DllImport("user32")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        // A janela esta respondendo agora? (mensagem vazia, com limite de tempo)
        public static bool Answers(IntPtr h, uint ms) { IntPtr r; return SendMessageTimeout(h, 0, IntPtr.Zero, IntPtr.Zero, 2, ms, out r) != IntPtr.Zero; }
        [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32")] public static extern uint GetDoubleClickTime();
        [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern uint ExtractIconEx(string f, int i, IntPtr[] large, IntPtr[] small, uint n);

        [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);

        public static MONITORINFOEX InfoOf(IntPtr mon)
        {
            var mi = new MONITORINFOEX(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
            GetMonitorInfo(mon, ref mi);
            return mi;
        }

        public static RECT WorkArea(POINT p) { return InfoOf(MonitorFromPoint(p, 2)).rcWork; }
        public static RECT MonitorArea(POINT p) { return InfoOf(MonitorFromPoint(p, 2)).rcMonitor; }

        public static string ClassOf(IntPtr h)
        {
            var sb = new StringBuilder(128); GetClassName(h, sb, 128); return sb.ToString();
        }

        // Existe um programa em tela cheia no monitor onde a barra esta?
        public static bool FullscreenOver(IntPtr self)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == self) return false;
            IntPtr mon = MonitorFromWindow(self, 2);
            if (MonitorFromWindow(fg, 2) != mon) return false;
            RECT r; if (!GetWindowRect(fg, out r)) return false;
            RECT m = InfoOf(mon).rcMonitor;
            if (r.L > m.L || r.T > m.T || r.R < m.R || r.B < m.B) return false;
            switch (ClassOf(fg))
            {
                case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Windows.UI.Core.CoreWindow":
                case "XamlExplorerHostIslandWindow": case "MultitaskingViewFrame": case "ForegroundStaging":
                    return false;
            }
            // Janela comum maximizada (com titulo) nao conta como tela cheia
            return (GetWindowLongPtr(fg, GWL_STYLE).ToInt64() & 0x00C00000) != 0x00C00000;
        }
        [DllImport("kernel32")] public static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
    }
}
