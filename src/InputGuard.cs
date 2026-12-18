using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Deckline
{
    // Enquanto a tela mostra outra entrada, segura mouse e teclado do PC.
    // O primeiro clique ou tecla (depois de uma pequena espera) pede a volta e nao chega a nenhum programa.
    // Excecao: os atalhos "ir direto para" levam a tela para outra entrada sem passar pelo PC.
    public class InputGuard
    {
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint tid);
        [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("user32")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("user32")] static extern bool PostThreadMessage(uint tid, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32")] static extern short GetAsyncKeyState(int vk);
        [DllImport("kernel32")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32")] static extern uint SetThreadExecutionState(uint f);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);

        static readonly IntPtr Swallow = new IntPtr(1);
        readonly int armDelay;
        readonly AutoResetEvent trigger = new AutoResetEvent(false);
        readonly ManualResetEvent ready = new ManualResetEvent(false);
        readonly HashSet<int> heldBefore = new HashSet<int>();
        readonly Dictionary<int, int> jumps;       // (modificadores << 16 | tecla) -> entrada
        readonly HashSet<int> downNow = new HashSet<int>();
        volatile int request;                       // entrada pedida por atalho; 0 = voltar ao PC
        volatile bool returning, modifierAlone;
        HookProc kb, ms;
        uint tid; int startTick; Thread thread;

        public InputGuard(int armDelayMs, Dictionary<int, int> jumpKeys) { armDelay = armDelayMs; jumps = jumpKeys ?? new Dictionary<int, int>(); }

        // Pedido de volta ja feito? Interrompe um pulo entre entradas no meio do caminho.
        public bool Returning { get { return returning; } }
        public void Rearm() { startTick = Environment.TickCount; }

        static int ModifierOf(int vk)
        {
            switch (vk)
            {
                case 0x11: case 0xA2: case 0xA3: return 2;
                case 0x12: case 0xA4: case 0xA5: return 1;
                case 0x10: case 0xA0: case 0xA1: return 4;
                case 0x5B: case 0x5C: return 8;
            }
            return 0;
        }
        int Modifiers()
        {
            int m = 0;
            foreach (int k in downNow) m |= ModifierOf(k);
            foreach (int k in heldBefore) m |= ModifierOf(k);
            return m;
        }
        void AskReturn() { returning = true; request = 0; trigger.Set(); }

        public void Start()
        {
            thread = new Thread(Run); thread.IsBackground = true; thread.Priority = ThreadPriority.AboveNormal;
            thread.Start(); ready.WaitOne(2000);
        }

        void Run()
        {
            tid = GetCurrentThreadId();
            startTick = Environment.TickCount;
            // 0x10 a 0x12 sao os codigos genericos de Shift/Ctrl/Alt; o gancho so avisa os especificos (esquerdo/direito)
            for (int vk = 1; vk < 255; vk++) if ((vk < 0x10 || vk > 0x12) && (GetAsyncKeyState(vk) & 0x8000) != 0) heldBefore.Add(vk);
            kb = Keyboard; ms = Mouse;
            IntPtr mod = GetModuleHandle(null);
            IntPtr h1 = SetWindowsHookEx(13, kb, mod, 0), h2 = SetWindowsHookEx(14, ms, mod, 0);
            if (h1 == IntPtr.Zero || h2 == IntPtr.Zero) App.Log("protecao: falha ao instalar os ganchos");
            SetThreadExecutionState(0x80000003); // nao deixa o PC dormir com a tela em outra entrada
            ready.Set();
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
            SetThreadExecutionState(0x80000000);
            UnhookWindowsHookEx(h1); UnhookWindowsHookEx(h2);
        }

        bool Armed { get { return unchecked(Environment.TickCount - startTick) >= armDelay; } }

        IntPtr Keyboard(int code, IntPtr w, IntPtr l)
        {
            if (code < 0) return CallNextHookEx(IntPtr.Zero, code, w, l);
            int vk = Marshal.ReadInt32(l), msg = w.ToInt32();
            bool down = msg == 0x100 || msg == 0x104;
            if (heldBefore.Contains(vk))
            {
                // Tecla do proprio atalho: deixa soltar, senao o Windows acha que Ctrl/Alt ficou preso
                if (down) return Swallow;
                heldBefore.Remove(vk);
                return CallNextHookEx(IntPtr.Zero, code, w, l);
            }
            bool repeat = down ? !downNow.Add(vk) : !downNow.Remove(vk);
            if (repeat || returning) return Swallow;
            if (ModifierOf(vk) != 0 && jumps.Count > 0)
            {
                // Ctrl, Alt... podem ser o comeco de um atalho: so contam como "voltar" se forem soltos sozinhos
                if (down) modifierAlone = true;
                else if (modifierAlone && Armed) AskReturn();
                return Swallow;
            }
            if (!down) return Swallow;
            modifierAlone = false;
            if (!Armed) return Swallow;
            int input;
            if (jumps.TryGetValue(Modifiers() << 16 | vk, out input)) { request = input; trigger.Set(); }
            else AskReturn();
            return Swallow;
        }

        IntPtr Mouse(int code, IntPtr w, IntPtr l)
        {
            if (code < 0) return CallNextHookEx(IntPtr.Zero, code, w, l);
            int msg = w.ToInt32();
            int up = msg == 0x202 ? 1 : msg == 0x205 ? 2 : msg == 0x208 ? 4 : 0;
            if (up != 0 && heldBefore.Remove(up)) return CallNextHookEx(IntPtr.Zero, code, w, l);
            if ((msg == 0x201 || msg == 0x204 || msg == 0x207 || msg == 0x20B) && Armed) AskReturn();
            return Swallow;
        }

        // Espera o usuario. Devolve a entrada pedida por atalho, ou 0 para voltar ao PC.
        public int Wait(int maxMs) { return trigger.WaitOne(maxMs > 0 ? maxMs : Timeout.Infinite) && !returning ? request : 0; }

        public void Stop()
        {
            PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero);
            thread.Join(1000);
        }
    }
}
