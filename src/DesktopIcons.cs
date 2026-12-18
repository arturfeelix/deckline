using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Deckline
{
    // Clique duplo em lugar vazio da area de trabalho: oculta ou mostra os icones.
    // Usa o mesmo comando do menu Exibir > Mostrar icones da area de trabalho, entao o proprio Windows guarda
    // o estado ao desligar e as posicoes dos icones nao mudam.
    // O gancho de mouse so existe enquanto a area de trabalho esta em primeiro plano: custo zero em jogos.
    static class DesktopIcons
    {
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32")] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint tid);
        [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("user32")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc p, uint pid, uint tid, uint flags);
        [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("user32")] static extern bool PostThreadMessage(uint tid, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32")] static extern bool EnumWindows(EnumProc e, IntPtr p);
        [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] static extern int GetSystemMetrics(int i);
        [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        [DllImport("kernel32")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);

        static Thread thread; static uint tid;
        static HookProc mouseProc; static WinEventProc eventProc;   // referencias vivas: o Windows chama estes metodos
        static IntPtr mouseHook;
        static int firstTick; static POINT firstAt; static bool hasFirst;

        public static void Apply()
        {
            bool on = Config.Bool("area.cliqueduplo", false);
            if (on && thread == null)
            {
                var ready = new ManualResetEvent(false);
                thread = new Thread(delegate() { Run(ready); }); thread.IsBackground = true; thread.Name = "Area de trabalho";
                thread.Start(); ready.WaitOne(2000);
            }
            else if (!on && thread != null)
            {
                PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero); thread.Join(1000); thread = null;
            }
        }

        static void Run(ManualResetEvent ready)
        {
            tid = GetCurrentThreadId(); mouseProc = OnMouse; eventProc = OnForeground;
            IntPtr ev = SetWinEventHook(3, 3, IntPtr.Zero, eventProc, 0, 0, 0);   // EVENT_SYSTEM_FOREGROUND
            Watch(IsDesktop(Native.GetForegroundWindow()));
            ready.Set();
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
            UnhookWinEvent(ev); Watch(false);
        }

        static void Watch(bool on)
        {
            if (on && mouseHook == IntPtr.Zero) mouseHook = SetWindowsHookEx(14, mouseProc, GetModuleHandle(null), 0);
            else if (!on && mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; hasFirst = false; }
        }

        static bool IsDesktop(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            string c = Native.ClassOf(GetAncestor(h, 2));
            return c == "Progman" || c == "WorkerW";
        }

        static void OnForeground(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time)
        {
            bool desk = IsDesktop(hwnd), was = mouseHook != IntPtr.Zero;
            Watch(desk);
            if (!desk || was) return;
            // O clique que trouxe a area de trabalho para a frente ja e o primeiro dos dois
            POINT p; Native.GetCursorPos(out p);
            if ((Native.GetAsyncKeyState(1) & 0x8001) != 0 && IsDesktop(WindowFromPoint(p))) Remember(p);
        }

        static void Remember(POINT p) { firstAt = p; firstTick = Environment.TickCount; hasFirst = true; }

        static IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && w.ToInt32() == 0x201)
            {
                var p = new POINT { X = Marshal.ReadInt32(l), Y = Marshal.ReadInt32(l, 4) };
                if (!IsDesktop(WindowFromPoint(p))) hasFirst = false;
                else if (hasFirst && unchecked(Environment.TickCount - firstTick) <= Native.GetDoubleClickTime()
                         && Math.Abs(p.X - firstAt.X) <= GetSystemMetrics(36) && Math.Abs(p.Y - firstAt.Y) <= GetSystemMetrics(37))
                {
                    hasFirst = false;
                    ThreadPool.QueueUserWorkItem(delegate { ToggleIfEmpty(); });   // nunca segurar o mouse aqui dentro
                }
                else Remember(p);
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        static IntPtr View()
        {
            IntPtr v = Native.FindWindowEx(Native.FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
            if (v == IntPtr.Zero)
                EnumWindows(delegate(IntPtr h, IntPtr p)
                {
                    if (Native.ClassOf(h) == "WorkerW") v = Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                    return v == IntPtr.Zero;
                }, IntPtr.Zero);
            return v;
        }

        static void ToggleIfEmpty()
        {
            try
            {
                Thread.Sleep(80);                       // deixa o Windows processar a selecao do clique
                IntPtr view = View(), list = Native.FindWindowEx(view, IntPtr.Zero, "SysListView32", null), r;
                if (view == IntPtr.Zero) { App.Log("area de trabalho: janela nao encontrada"); return; }
                if (list != IntPtr.Zero && IsWindowVisible(list))
                {
                    // Clicar num icone o seleciona; clicar no vazio limpa a selecao. LVM_GETSELECTEDCOUNT
                    if (SendMessageTimeout(list, 0x1032, IntPtr.Zero, IntPtr.Zero, 2, 500, out r) == IntPtr.Zero || r != IntPtr.Zero) return;
                }
                SendMessageTimeout(view, 0x111, new IntPtr(0x7402), IntPtr.Zero, 2, 1000, out r);   // Mostrar icones da area de trabalho
            }
            catch (Exception ex) { App.Log(ex); }
        }
    }
}
