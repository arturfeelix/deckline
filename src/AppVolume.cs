using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Deckline
{
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(); [PreserveSig] int GetSimpleAudioVolume();
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int n);
        [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int s);
        [PreserveSig] int GetDisplayName(); [PreserveSig] int SetDisplayName(); [PreserveSig] int GetIconPath(); [PreserveSig] int SetIconPath();
        [PreserveSig] int GetGroupingParam(); [PreserveSig] int SetGroupingParam(); [PreserveSig] int Register(); [PreserveSig] int Unregister();
        [PreserveSig] int GetSessionIdentifier(); [PreserveSig] int GetSessionInstanceIdentifier();
        [PreserveSig] int GetProcessId(out uint pid);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float v, ref Guid ctx);
        [PreserveSig] int GetMasterVolume(out float v);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }

    // Volume de um programa so, o mesmo do Mixer de volume do Windows
    static class AppVolume
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, pid; public IntPtr heap; public uint module, threads, parent; public int pri; public uint flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string exe;
        }
        [DllImport("kernel32", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint f, uint pid);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr s, ref PROCESSENTRY32 e);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr s, ref PROCESSENTRY32 e);
        [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32")] static extern bool GetProcessTimes(IntPtr h, out long start, out long exit, out long kernel, out long user);

        class Proc { public uint Parent; public string Exe; }

        static Dictionary<uint, Proc> Processes()
        {
            var d = new Dictionary<uint, Proc>();
            IntPtr s = CreateToolhelp32Snapshot(2, 0); if (s == new IntPtr(-1)) return d;
            var e = new PROCESSENTRY32(); e.dwSize = (uint)Marshal.SizeOf(e);
            for (bool ok = Process32FirstW(s, ref e); ok; ok = Process32NextW(s, ref e)) d[e.pid] = new Proc { Parent = e.parent, Exe = e.exe.ToLowerInvariant() };
            CloseHandle(s); return d;
        }

        static long Started(uint pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return 0;
            long a, b, c, d; bool ok = GetProcessTimes(h, out a, out b, out c, out d); CloseHandle(h); return ok ? a : 0;
        }

        // O som costuma sair de um processo auxiliar. Sobe pelos pais ate achar quem tem janela na barra: assim um jogo
        // aberto pela Steam ou Epic, que tem a propria janela, nao se mistura com a loja que o abriu.
        static bool Belongs(uint pid, string id, List<TaskbarMouse.Win> wins, Dictionary<uint, Proc> procs)
        {
            uint cur = pid; Proc me;
            for (int depth = 0; depth < 8; depth++)
            {
                Proc p; if (!procs.TryGetValue(cur, out p)) break;
                if (cur != pid && p.Exe == "explorer.exe") break;
                List<TaskbarMouse.Win> own = wins.Where(w => w.Pid == cur).ToList();
                if (own.Count > 0) return own.Any(w => Same(w.Id, id));
                // O Windows reaproveita numeros de processo: pai mais novo que o filho nao e pai
                long child = Started(cur), parent = Started(p.Parent);
                if (p.Parent == 0 || parent == 0 || (child != 0 && parent > child)) break;
                cur = p.Parent;
            }
            if (!procs.TryGetValue(pid, out me) || me.Exe == "svchost.exe") return false;
            return wins.Any(w => Same(w.Id, id) && procs.ContainsKey(w.Pid) && procs[w.Pid].Exe == me.Exe);
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        public static List<ISimpleAudioVolume> SessionsOf(string id)
        {
            var found = new List<ISimpleAudioVolume>();
            List<TaskbarMouse.Win> wins = TaskbarMouse.AllWindows();
            if (!wins.Any(w => Same(w.Id, id))) return found;
            Dictionary<uint, Proc> procs = null; var known = new Dictionary<uint, bool>();
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDeviceCollection devs; int nd; if (en.EnumAudioEndpoints(0, 1, out devs) != 0 || devs.GetCount(out nd) != 0) return found;
            for (int i = 0; i < nd; i++)
            {
                IMMDevice dev; object o; Guid iid = typeof(IAudioSessionManager2).GUID;
                if (devs.Item(i, out dev) != 0 || dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) continue;
                IAudioSessionEnumerator se; int ns; if (((IAudioSessionManager2)o).GetSessionEnumerator(out se) != 0 || se.GetCount(out ns) != 0) continue;
                for (int j = 0; j < ns; j++)
                {
                    object so; if (se.GetSession(j, out so) != 0) continue;
                    var c = so as IAudioSessionControl2; int state; uint pid;
                    if (c == null || c.GetState(out state) != 0 || state == 2 || c.GetProcessId(out pid) < 0 || pid == 0) continue;
                    bool mine;
                    if (!known.TryGetValue(pid, out mine))
                    {
                        if (procs == null) procs = Processes();
                        known[pid] = mine = Belongs(pid, id, wins, procs);
                    }
                    if (mine) found.Add((ISimpleAudioVolume)so);
                }
            }
            return found;
        }

        // Devolve o volume novo, ou -1 se nenhuma sessao respondeu
        public static int Step(List<ISimpleAudioVolume> sessions, int delta)
        {
            float max = -1, v; Guid ctx = Guid.Empty;
            foreach (ISimpleAudioVolume s in sessions) if (s.GetMasterVolume(out v) == 0 && v > max) max = v;
            if (max < 0) return -1;
            int now = Math.Max(0, Math.Min(100, (int)Math.Round(max * 100) + delta));
            foreach (ISimpleAudioVolume s in sessions)
            {
                s.SetMasterVolume(now / 100f, ref ctx);
                if (delta > 0) s.SetMute(false, ref ctx);
            }
            return now;
        }
    }

    // Aviso pequeno com o volume do programa, acima do icone dele na barra de tarefas
    public class VolumeTip : Window
    {
        [DllImport("user32")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);

        readonly TextBlock icon, pct; readonly Border fill; readonly DispatcherTimer hide, follow;
        public Action Gone = delegate { };          // o aviso sumiu: hora de devolver a memoria que ele usou
        bool plain;                                 // scroll num espaco da barra: nao ha previa de janela para desviar
        Rect button; RECT bar;
        // Altura que a previa do Windows ocupa (-1 = ainda nao vista) e as leituras que confirmam que ela parou de se mexer
        int edge = -1, tallest = -1, reading, steady; bool seen;
        readonly Dictionary<double, int> heights = new Dictionary<double, int>();       // por icone: algumas previas tem botoes e sao mais altas
        const double Track = 110;

        public VolumeTip()
        {
            Title = "Deckline volume"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
            Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false; IsHitTestVisible = false;
            SizeToContent = SizeToContent.WidthAndHeight; FontFamily = Ui.Font; UseLayoutRounding = true; Left = Top = -10000;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            icon = Ui.Icon("", 15, "Fg"); icon.Width = 20;
            fill = new Border { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left }; Ui.Paint(fill, Border.BackgroundProperty, "Accent");
            var track = new Border { Width = Track, Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Child = fill };
            Ui.Paint(track, Border.BackgroundProperty, "Track");
            pct = Ui.Text("", 12.5, "Fg"); pct.Width = 36; pct.TextAlignment = TextAlignment.Right;
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(icon); row.Children.Add(track); row.Children.Add(pct);
            var frame = new Border { Child = row, Padding = new Thickness(12, 9, 12, 9), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
            Ui.Paint(frame, Border.BackgroundProperty, "Bg"); Ui.Paint(frame, Border.BorderBrushProperty, "Line");
            Content = frame;
            hide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            hide.Tick += delegate { hide.Stop(); follow.Stop(); Hide();
                // O mouse ficou no icone o tempo todo e nada abriu: previas desligadas neste PC, o aviso pode ficar embaixo
                POINT p; if (!plain && !seen && Native.GetCursorPos(out p) && button.Contains(p.X, p.Y)) { tallest = 0; heights.Clear(); }
                Gone();
            };
            // A previa costuma abrir depois do primeiro giro: acompanha enquanto o aviso estiver na tela
            follow = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            follow.Tick += delegate { PlaceTip(); };
            SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(this).Handle;
                // 0x20: o mouse atravessa, para nao atrapalhar quem continua rolando
                Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, new IntPtr(Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64() | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x20));
            };
        }

        // Volume geral ou brilho: o aviso fica logo acima (ou ao lado) da barra, na altura do mouse
        public void Level(int v, string glyph, POINT at, RECT taskbar)
        {
            v = Math.Max(0, Math.Min(100, v));
            Ui.Put(this.icon, glyph); Ui.Put(pct, v + "%"); fill.Width = Track * v / 100;
            plain = true; vertical = taskbar.W < taskbar.H; bar = taskbar; button = new Rect(at.X, at.Y, 1, 1);
            if (!IsVisible) Show();
            UpdateLayout(); PlaceTip();
            hide.Stop(); hide.Start(); follow.Stop();
        }

        public void Say(int v, Rect icon, RECT taskbar)
        {
            if (plain) { plain = false; steady = 0; }
            Ui.Put(this.icon, Ui.VolumeGlyph(v, false)); Ui.Put(pct, v + "%"); fill.Width = Track * v / 100;
            if (!IsVisible) seen = false;
            bool tall = taskbar.W < taskbar.H; double key = tall ? icon.Top : icon.Left;
            if (!IsVisible || key != Key || tall != vertical) { steady = 0; if (tall != vertical) { heights.Clear(); tallest = -1; } if (!heights.TryGetValue(key, out edge)) edge = tallest; }
            button = icon; bar = taskbar; vertical = tall;
            if (!IsVisible) Show();
            UpdateLayout(); PlaceTip();
            hide.Stop(); hide.Start(); follow.Start();
        }

        // Barra de tarefas em pe (esquerda ou direita): a previa abre do lado, na altura do icone; a medida e a largura dela
        bool vertical;
        double Key { get { return vertical ? button.Top : button.Left; } }

        void PlaceTip()
        {
            double sc = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)Math.Ceiling(ActualWidth * sc), h = (int)Math.Ceiling(ActualHeight * sc), mid = (int)(button.Left + button.Width / 2);
            if (vertical)
            {
                int midY = (int)(button.Top + button.Height / 2);
                RECT mv = Native.InfoOf(Native.MonitorFromPoint(new POINT { X = (bar.L + bar.R) / 2, Y = midY }, 2)).rcMonitor;
                bool right = bar.L - w - 8 < mv.L;      // barra na esquerda: tudo abre para a direita
                int rv = plain ? 0 : SideReach(midY, right, mv);
                steady = rv == reading ? steady + 1 : 0; reading = rv;
                if (rv > 0) { seen = true; if (steady >= 2) { edge = heights[Key] = rv; tallest = Math.Max(tallest, rv); } }
                int gv = plain ? 8 : (edge >= 0 ? edge : (int)(300 * sc)) + 8;
                int xv = right ? Math.Min(mv.R - w - 8, bar.R + gv) : Math.Max(mv.L + 8, bar.L - gv - w);
                int yv = Math.Max(mv.T + 8, Math.Min(mv.B - h - 8, midY - h / 2));
                Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, xv, yv, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                return;
            }
            RECT m = Native.InfoOf(Native.MonitorFromPoint(new POINT { X = mid, Y = (bar.T + bar.B) / 2 }, 2)).rcMonitor;
            bool top = bar.T - h - 8 < m.T;             // barra de tarefas no topo: tudo abre para baixo
            int r = plain ? 0 : PreviewReach(mid, top, m);
            steady = r == reading ? steady + 1 : 0; reading = r;
            if (r > 0) { seen = true; if (steady >= 2) { edge = heights[Key] = r; tallest = Math.Max(tallest, r); } }
            // Ja abre na altura em que a previa costuma ficar, para nao sumir atras dela nem pular
            int gap = plain ? 8 : (edge >= 0 ? edge : (int)(205 * sc)) + 8, y = top ? Math.Min(m.B - h, bar.B + gap) : Math.Max(m.T, bar.T - gap - h);
            int x = Math.Max(m.L + 8, Math.Min(m.R - w - 8, mid - w / 2));
            Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        // A previa da janela fica numa camada do Windows acima de qualquer programa, entao cobrir nao da: mede quantos
        // pixels ela ocupa a partir da barra. A janela dela tem o tamanho da tela; so testando pontos se ve a parte usada.
        int SideReach(int y, bool right, RECT m)
        {
            int last = 0, limit = right ? m.R - bar.R : bar.L - m.L;
            for (int d = 2; d < limit && d - last < 40; d += 4)
            {
                string c = Native.ClassOf(GetAncestor(WindowFromPoint(new POINT { X = right ? bar.R + d : bar.L - d, Y = y }), 2));
                if (c == "XamlExplorerHostIslandWindow" || c == "TaskListThumbnailWnd") last = d;
            }
            return limit - last < 40 ? -1 : last;
        }

        int PreviewReach(int x, bool down, RECT m)
        {
            int last = 0, limit = down ? m.B - bar.B : bar.T - m.T;
            for (int d = 2; d < limit && d - last < 40; d += 4)
            {
                string c = Native.ClassOf(GetAncestor(WindowFromPoint(new POINT { X = x, Y = down ? bar.B + d : bar.T - d }), 2));
                if (c == "XamlExplorerHostIslandWindow" || c == "TaskListThumbnailWnd") last = d;     // Windows 11 e 10
            }
            return limit - last < 40 ? -1 : last;       // abrindo, a camada ocupa a tela toda por um instante
        }
    }
}
