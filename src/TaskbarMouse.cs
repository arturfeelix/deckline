using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace Deckline
{
    // Mouse em cima de um programa da barra de tarefas. Clique do scroll: fecha (com Alt, forca o encerramento).
    // Girar o scroll: volume so daquele programa.
    // O gancho de mouse so existe com o cursor perto da barra de tarefas, entao jogos e o resto do uso nao pagam nada.
    // Com Ctrl ou Shift o clique segue para o Windows, que abre outra janela do programa.
    static class TaskbarMouse
    {
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32")] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint tid);
        [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("user32")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("user32")] static extern bool PostThreadMessage(uint tid, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32")] static extern UIntPtr SetTimer(IntPtr h, UIntPtr id, uint ms, IntPtr proc);
        [DllImport("user32")] static extern bool KillTimer(IntPtr h, UIntPtr id);
        [DllImport("user32")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32")] static extern bool EnumWindows(EnumProc e, IntPtr p);
        [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32")] static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
        [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        [DllImport("kernel32")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);

        // O proprio Windows resolve a identidade de cada janela por aqui para montar os botoes da barra (Windows 8 em diante)
        [ComImport, Guid("DE25675A-72DE-44b4-9373-05170450C140"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IApplicationResolver
        {
            [PreserveSig] int GetAppIDForShortcut(); [PreserveSig] int GetAppIDForShortcutObject();
            [PreserveSig] int GetAppIDForWindow(IntPtr h, [MarshalAs(UnmanagedType.LPWStr)] out string id, out int noPin, out int isExplicit, out int embedded);
        }

        const int Near = 200;                       // pixels de antecedencia para ligar o gancho
        static readonly UIntPtr Ours = new UIntPtr(0x57424152);
        static Thread thread; static uint tid; static HookProc proc; static IntPtr hook;
        static volatile bool close, force, volume; static bool swallowUp; static int busy;
        static int wheel, wheelX, wheelY; static readonly AutoResetEvent turned = new AutoResetEvent(false);
        // volume novo, retangulo do icone e da barra de tarefas (fora da thread da interface)
        public static Action<int, System.Windows.Rect, RECT> VolumeChanged = delegate { };
        public static Action<string> Notify = delegate { };

        public static void Apply()
        {
            close = Config.Bool("tarefas.fechar", false); volume = Config.Bool("tarefas.volume", false);
            bool on = close || volume;
            force = Config.Bool("tarefas.forcar", true);
            if (on && thread == null)
            {
                var ready = new ManualResetEvent(false);
                thread = new Thread(delegate() { Run(ready); }); thread.IsBackground = true; thread.Name = "Barra de tarefas";
                thread.Start(); ready.WaitOne(2000);
            }
            else if (!on && thread != null)
            {
                PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero); thread.Join(1000); thread = null;
            }
        }

        static void Run(ManualResetEvent ready)
        {
            tid = GetCurrentThreadId(); proc = OnMouse;
            var quit = new bool[1]; new Thread(delegate() { VolumeLoop(quit); }) { IsBackground = true, Name = "Volume por programa" }.StartSta();
            UIntPtr timer = SetTimer(IntPtr.Zero, UIntPtr.Zero, 80, IntPtr.Zero);
            ready.Set();
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) Watch(NearTaskbar() || swallowUp);
            KillTimer(IntPtr.Zero, timer); Watch(false);
            quit[0] = true; turned.Set();
        }

        static void Watch(bool on)
        {
            if (on && hook == IntPtr.Zero) hook = SetWindowsHookEx(14, proc, GetModuleHandle(null), 0);
            else if (!on && hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; swallowUp = false; }
        }

        static bool IsTaskbar(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            string c = Native.ClassOf(h);
            return c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd";
        }

        static bool NearTaskbar()
        {
            POINT p; if (!Native.GetCursorPos(out p)) return false;
            if (Close(Native.FindWindow("Shell_TrayWnd", null), p)) return true;
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) if (Close(h, p)) return true;
            return false;
        }

        static bool Close(IntPtr bar, POINT p)
        {
            RECT r; if (bar == IntPtr.Zero || !Native.GetWindowRect(bar, out r)) return false;
            if (p.X < r.L - Near || p.X >= r.R + Near || p.Y < r.T - Near || p.Y >= r.B + Near) return false;
            // Coberta por um jogo ou video em tela cheia: nada a fazer
            var q = new POINT { X = Math.Max(r.L + 2, Math.Min(r.R - 3, p.X)), Y = Math.Max(r.T + 2, Math.Min(r.B - 3, p.Y)) };
            return GetAncestor(WindowFromPoint(q), 2) == bar;
        }

        static IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            int msg = w.ToInt32();
            if (code >= 0 && msg == 0x20A && volume && !Held(0x10) && !Held(0x11) && !Held(0x12))
            {
                var p = new POINT { X = Marshal.ReadInt32(l), Y = Marshal.ReadInt32(l, 4) };
                if (IsTaskbar(GetAncestor(WindowFromPoint(p), 2)))
                {
                    wheelX = p.X; wheelY = p.Y; Interlocked.Add(ref wheel, Marshal.ReadInt32(l, 8) >> 16); turned.Set();
                }
            }
            if (code >= 0 && (close || swallowUp) && (msg == 0x207 || msg == 0x208) && Marshal.ReadIntPtr(l, 24) != new IntPtr(0x57424152))
            {
                var p = new POINT { X = Marshal.ReadInt32(l), Y = Marshal.ReadInt32(l, 4) };
                if (msg == 0x207)
                {
                    bool alt = Held(0x12);
                    swallowUp = !Held(0x10) && !Held(0x11) && !(alt && !force) && IsTaskbar(GetAncestor(WindowFromPoint(p), 2));
                    if (swallowUp) return new IntPtr(1);
                }
                else if (swallowUp)
                {
                    swallowUp = false;
                    bool kill = Held(0x12);
                    IntPtr bar = GetAncestor(WindowFromPoint(p), 2);
                    // Soltar fora da barra cancela. O trabalho sai daqui: o gancho nao pode segurar o mouse
                    if (IsTaskbar(bar) && Interlocked.Exchange(ref busy, 1) == 0)
                    {
                        var t = new Thread(delegate()
                        {
                            try { Act(bar, p, kill); } catch (Exception ex) { App.Log(ex); } finally { Interlocked.Exchange(ref busy, 0); }
                        });
                        t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
                    }
                    return new IntPtr(1);
                }
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        static bool Held(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; }

        public class Win { public IntPtr Handle; public string Title, Id; public uint Pid; public bool Away; }

        // ---------- Volume ----------

        static void VolumeLoop(bool[] quit)
        {
            // O programa sob o cursor e guardado por alguns segundos: so o primeiro giro paga a procura
            var rect = System.Windows.Rect.Empty; List<ISimpleAudioVolume> sessions = null; int found = 0;
            while (true)
            {
                turned.WaitOne(1000); if (quit[0]) return;
                int n = Interlocked.Exchange(ref wheel, 0), rest = n % 120; n /= 120;
                if (rest != 0) Interlocked.Add(ref wheel, rest);        // touchpad e scroll fino mandam fracoes
                if (n == 0) continue;
                try
                {
                    var p = new POINT { X = wheelX, Y = wheelY };
                    IntPtr bar = GetAncestor(WindowFromPoint(p), 2); if (!IsTaskbar(bar)) continue;
                    if (sessions == null || !rect.Contains(p.X, p.Y) || unchecked(Environment.TickCount - found) > (sessions.Count == 0 ? 1500 : 5000))
                    {
                        string id, name; bool shared; sessions = null;
                        if (!ButtonAt(bar, p, out id, out name, out shared, out rect)) continue;
                        sessions = AppVolume.SessionsOf(id); found = Environment.TickCount;
                    }
                    if (sessions.Count == 0) continue;                  // sem som: nao faz nada
                    int v = AppVolume.Step(sessions, n * Config.Step);
                    if (v < 0) { sessions = null; continue; }
                    RECT r; Native.GetWindowRect(bar, out r);
                    VolumeChanged(v, rect, r);
                }
                catch (Exception ex) { sessions = null; App.Log(ex); }
            }
        }

        static void StartSta(this Thread t) { t.SetApartmentState(ApartmentState.STA); t.Start(); }

        // ---------- Fechar ----------

        static void Act(IntPtr bar, POINT p, bool kill)
        {
            string name, id; bool shared; System.Windows.Rect rect;
            List<Win> wins = new List<Win>();
            if (ButtonAt(bar, p, out id, out name, out shared, out rect))
            {
                wins = WindowsOf(id);
                // Botoes separados para janelas do mesmo programa: so a janela daquele botao
                if (shared) wins = wins.Where(x => x.Title.Length > 0 && name.StartsWith(x.Title, StringComparison.Ordinal)).Take(1).ToList();
                if (shared && wins.Count == 0) return;
            }
            if (wins.Count == 0)
            {
                // Programa fechado, relogio, espaco vazio: devolve o clique para o Windows fazer o de sempre
                POINT now; Native.GetCursorPos(out now);
                if (!kill && Math.Abs(now.X - p.X) < 8 && Math.Abs(now.Y - p.Y) < 8) { mouse_event(0x20, 0, 0, 0, Ours); mouse_event(0x40, 0, 0, 0, Ours); }
                return;
            }
            bool denied = false;
            if (kill) denied = Kill(wins);
            else foreach (Win x in wins) denied |= Ask(x.Handle);
            if (denied) Notify(Lang.T("Esse programa está aberto como administrador ou é protegido. O Windows não deixa o Deckline fechá-lo.", "This app is running as administrator or is protected. Windows does not let Deckline close it."));
        }

        // O mesmo pedido do X da janela: o programa ainda pode perguntar se quer salvar
        static bool Ask(IntPtr h) { return !PostMessage(h, 0x112, new IntPtr(0xF060), IntPtr.Zero) && Marshal.GetLastWin32Error() == 5; }

        static bool Kill(List<Win> wins)
        {
            bool denied = false; var pids = new HashSet<int>();
            foreach (Win x in wins)
            {
                uint pid = x.Pid;
                if (pid == 0 || IsShell((int)pid)) { denied |= Ask(x.Handle); continue; }
                if (!pids.Add((int)pid)) continue;
                try { using (Process pr = Process.GetProcessById((int)pid)) pr.Kill(); }
                catch (ArgumentException) { }                       // ja terminou
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { denied = true; }
            }
            return denied;
        }

        // Pastas abertas sao do explorer.exe, que tambem e a area de trabalho: so fecha a janela, nunca o processo
        static bool IsShell(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                    return pid == Process.GetCurrentProcess().Id || p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)
                        || p.ProcessName.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
        }

        static bool ButtonAt(IntPtr bar, POINT p, out string id, out string name, out bool shared, out System.Windows.Rect rect)
        {
            id = name = ""; shared = false; rect = System.Windows.Rect.Empty;
            var want = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
            want.Add(AutomationElement.AutomationIdProperty); want.Add(AutomationElement.NameProperty); want.Add(AutomationElement.BoundingRectangleProperty);
            AutomationElement root = AutomationElement.FromHandle(bar);      // fora do cache: dentro dele viria sem referencia
            AutomationElementCollection all;
            using (want.Activate())
                all = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            var ids = new List<string>();
            foreach (AutomationElement e in all)
            {
                string a = e.Cached.AutomationId; if (a.StartsWith("Appid: ")) a = a.Substring(7);
                ids.Add(a);
                if (a.Length > 0 && e.Cached.BoundingRectangle.Contains(p.X, p.Y)) { id = a; name = e.Cached.Name; rect = e.Cached.BoundingRectangle; }
            }
            string hit = id;
            shared = ids.Count(x => x == hit) > 1;
            return id.Length > 0;
        }

        // Janelas que aparecem na barra de tarefas com essa identidade, nesta area de trabalho virtual
        static List<Win> WindowsOf(string id)
        {
            uint me = (uint)Process.GetCurrentProcess().Id;
            return AllWindows().Where(w => !w.Away && w.Pid != me && string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public static List<Win> AllWindows()
        {
            var found = new List<Win>();
            var r = (IApplicationResolver)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("660b90c8-73a9-4b58-8cae-355b7f55341b")));
            EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64(); bool app = (ex & 0x40000) != 0;
                if (!IsWindowVisible(h) || (!app && ((ex & 0x80) != 0 || GetWindow(h, 4) != IntPtr.Zero))) return true;
                string x; int a, b, c; if (r.GetAppIDForWindow(h, out x, out a, out b, out c) != 0) return true;
                int cloaked; bool away = DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0;
                var s = new StringBuilder(512); GetWindowText(h, s, s.Capacity);
                found.Add(new Win { Handle = h, Title = s.ToString(), Id = x, Pid = OwnerOf(h), Away = away });
                return true;
            }, IntPtr.Zero);
            Marshal.FinalReleaseComObject(r);
            return found;
        }

        // App da loja: a moldura e de um processo do Windows; o programa mesmo esta dentro dela
        static uint OwnerOf(IntPtr h)
        {
            uint pid, inner = 0; GetWindowThreadProcessId(h, out pid);
            if (Native.ClassOf(h) != "ApplicationFrameWindow") return pid;
            IntPtr core = Native.FindWindowEx(h, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
            if (core != IntPtr.Zero) GetWindowThreadProcessId(core, out inner);
            return inner != 0 ? inner : pid;
        }
    }
}
