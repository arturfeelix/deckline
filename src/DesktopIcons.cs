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
        [DllImport("user32")] static extern UIntPtr SetTimer(IntPtr h, UIntPtr id, uint ms, IntPtr proc);
        [DllImport("user32")] static extern bool KillTimer(IntPtr h, UIntPtr id);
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
                thread.Priority = ThreadPriority.AboveNormal;      // o Windows desliga ganchos que demoram a responder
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
            UIntPtr timer = SetTimer(IntPtr.Zero, UIntPtr.Zero, 1000, IntPtr.Zero);
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
                if (m.message == 0x113)
                {
                    if (quick != UIntPtr.Zero && (ulong)m.w.ToInt64() == quick.ToUInt64()) { KillTimer(IntPtr.Zero, quick); quick = UIntPtr.Zero; }
                    Check(Native.GetForegroundWindow());
                }
            KillTimer(IntPtr.Zero, timer); if (quick != UIntPtr.Zero) { KillTimer(IntPtr.Zero, quick); quick = UIntPtr.Zero; } UnhookWinEvent(ev); Watch(false);
        }

        static void Watch(bool on)
        {
            if (on && mouseHook == IntPtr.Zero) mouseHook = SetWindowsHookEx(14, mouseProc, GetModuleHandle(null), 0);
            else if (!on && mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; hasFirst = false; }
        }

        static int seen, seenBefore; static POINT cursorBefore; static bool armed;
        static UIntPtr quick; static int lost; static string lastFront = "";

        // Uma vez por segundo. Com o PC ocupado (logo depois do login) o aviso de que a area de trabalho veio para a frente
        // pode se perder, e o Windows desliga sem avisar um gancho que demorou a responder. Sem isto, o clique duplo so
        // voltava depois de clicar em outra janela.
        static void Check(IntPtr front)
        {
            bool desk = IsDesktop(front); POINT p; Native.GetCursorPos(out p);
            if (desk != (mouseHook != IntPtr.Zero))
            {
                Watch(desk); armed = false;
                if (desk) FirstClick();
                if (desk && lost++ < 5) App.Log("area de trabalho: aviso perdido, clique duplo ligado agora (ultimo aviso: " + lastFront + ")");
            }
            else if (desk && armed && seen == seenBefore && (p.X != cursorBefore.X || p.Y != cursorBefore.Y))
            {
                // O mouse andou e o gancho nao viu: esta morto
                UnhookWindowsHookEx(mouseHook); mouseHook = SetWindowsHookEx(14, mouseProc, GetModuleHandle(null), 0);
                App.Log("area de trabalho: o Windows tinha desligado o clique duplo, ligado de novo");
            }
            armed = mouseHook != IntPtr.Zero; seenBefore = seen; cursorBefore = p;
        }

        static bool IsDesktop(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            string c = Native.ClassOf(GetAncestor(h, 2));
            return c == "Progman" || c == "WorkerW";
        }

        static void OnForeground(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time)
        {
            // O aviso as vezes fala de uma janela de passagem, e a area de trabalho ja voltou para a frente sem outro aviso:
            // vale quem esta na frente agora, e uma conferida logo em seguida pega o resto
            bool desk = IsDesktop(hwnd) || IsDesktop(Native.GetForegroundWindow()), was = mouseHook != IntPtr.Zero;
            Watch(desk); lastFront = Native.ClassOf(hwnd);
            if (!desk && quick == UIntPtr.Zero) quick = SetTimer(IntPtr.Zero, UIntPtr.Zero, 120, IntPtr.Zero);
            if (desk && !was) FirstClick();
        }

        // O clique que trouxe a area de trabalho para a frente ja e o primeiro dos dois
        static void FirstClick()
        {
            POINT p; Native.GetCursorPos(out p);
            if ((Native.GetAsyncKeyState(1) & 0x8001) != 0 && IsDesktop(WindowFromPoint(p))) Remember(p);
        }

        static void Remember(POINT p) { firstAt = p; firstTick = Environment.TickCount; hasFirst = true; }

        static IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            seen++;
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
                    if (SendMessageTimeout(list, 0x1032, IntPtr.Zero, IntPtr.Zero, 2, 3000, out r) == IntPtr.Zero) { App.Log("area de trabalho: o Explorador nao respondeu ao clique duplo"); return; }
                    if (r != IntPtr.Zero) return;
                }
                SendMessageTimeout(view, 0x111, new IntPtr(0x7402), IntPtr.Zero, 2, 3000, out r);   // Mostrar icones da area de trabalho
            }
            catch (Exception ex) { App.Log(ex); }
        }
    }
}
