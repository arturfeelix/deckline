using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Deckline
{
    public class MonitorInfo
    {
        public string Id, Name;
        public RECT Rect;
        public bool HasBrightness, UsesWmi;
        public int Brightness = -1, Max = 100, Input;
        public List<int> Inputs = new List<int>();
        internal IntPtr H;
        internal volatile bool Dirty;
        internal bool InputRead;                   // a entrada atual respondeu na ultima leitura
    }

    // Brilho e troca de entrada por DDC/CI. O barramento e lento, entao tudo roda numa thread propria.
    public class DisplayManager
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PHYSICAL_MONITOR { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string d; }

        [DllImport("dxva2")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
        [DllImport("dxva2")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PHYSICAL_MONITOR[] a);
        [DllImport("dxva2")] static extern bool DestroyPhysicalMonitor(IntPtr h);
        [DllImport("dxva2")] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, IntPtr type, out uint cur, out uint max);
        [DllImport("dxva2")] static extern bool SetVCPFeature(IntPtr h, byte code, uint v);
        [DllImport("dxva2")] static extern bool GetCapabilitiesStringLength(IntPtr h, out uint n);
        [DllImport("dxva2", CharSet = CharSet.Ansi)] static extern bool CapabilitiesRequestAndCapabilitiesReply(IntPtr h, StringBuilder s, uint n);

        const byte VCP_BRIGHTNESS = 0x10, VCP_INPUT = 0x60;

        readonly BlockingCollection<Action> queue = new BlockingCollection<Action>();
        readonly Dictionary<string, List<int>> capsCache = new Dictionary<string, List<int>>();
        // Ultimo estado bom de cada monitor. Logo depois de trocar de entrada ele fica sem responder por
        // um instante, e isso nao pode ser confundido com "nao tem brilho" ou "nao tem outras entradas".
        readonly Dictionary<string, MonitorInfo> known = new Dictionary<string, MonitorInfo>();
        Timer retry; int retriesLeft;
        internal static int SimulatedFailures;     // so para o diagnostico
        int flushQueued;
        public volatile List<MonitorInfo> Monitors = new List<MonitorInfo>();
        public volatile bool Away;                 // a tela esta em outra entrada, com a protecao ativa
        // Sem a protecao, o PC continua em uso com a tela em outra entrada. Guarda qual era a do PC, para a volta.
        readonly Dictionary<string, int> home = new Dictionary<string, int>(); int leftAt;
        public int HomeOf(MonitorInfo m) { int v; lock (home) return m != null && home.TryGetValue(m.Id, out v) ? v : 0; }
        public bool AnyAway { get { lock (home) return home.Count > 0; } }
        public void ReturnHome()
        {
            KeyValuePair<string, int>[] all; lock (home) all = home.ToArray();
            foreach (KeyValuePair<string, int> h in all) { KeyValuePair<string, int> x = h; queue.Add(delegate { GoHome(x.Key, x.Value); }); }
        }
        void GoHome(string id, int input)
        {
            lock (home) if (!home.ContainsKey(id)) return;        // atalho apertado varias vezes durante a volta
            if (MoveTo(id, input, 20, null))
            {
                lock (home) home.Remove(id);
                MonitorInfo k; if (known.TryGetValue(id, out k)) k.Input = input;
            }
            FullRefresh();
        }
        // Voltou pelos botoes do proprio monitor? Os primeiros segundos nao contam: ele ainda informa a entrada antiga
        void ForgetHome()
        {
            if (unchecked(Environment.TickCount - leftAt) < 10000) return;
            lock (home) foreach (MonitorInfo m in Monitors) { int v; if (m.InputRead && home.TryGetValue(m.Id, out v) && v == m.Input) home.Remove(m.Id); }
        }

        public event Action Changed;               // chamado na thread do DDC
        public event Action<string> Failed;

        public DisplayManager()
        {
            var t = new Thread(delegate()
            {
                foreach (Action a in queue.GetConsumingEnumerable())
                    try { a(); } catch (Exception ex) { App.Log(ex); }
            });
            t.IsBackground = true; t.Name = "DDC"; t.Start();
        }

        public void Refresh() { queue.Add(delegate { FullRefresh(); }); }
        public void RefreshValues() { queue.Add(delegate { foreach (MonitorInfo m in Monitors) ReadValues(m); ForgetHome(); Raise(); }); }
        void FullRefresh() { Enumerate(true); retriesLeft = 6; RetryIfNeeded(); Raise(); }

        void RetryIfNeeded()
        {
            if (retriesLeft <= 0 || Monitors.All(m => m.InputRead || m.UsesWmi)) return;
            retriesLeft--;
            if (retry == null) retry = new Timer(delegate { queue.Add(Reread); });
            retry.Change(1500, Timeout.Infinite);
        }

        void Reread()
        {
            foreach (MonitorInfo m in Monitors) if (!m.InputRead) Fill(m);
            RetryIfNeeded(); Raise();
        }

        void Fill(MonitorInfo m)
        {
            ReadValues(m);
            if (m.Input != 0) { m.Inputs = ReadInputs(m); known[m.Id] = m; }
        }

        void Raise() { Action h = Changed; if (h != null) h(); }

        static bool Read(IntPtr h, byte code, out int cur, out int max)
        {
            cur = max = 0;
            if (SimulatedFailures > 0) { SimulatedFailures--; return false; }
            for (int i = 0; i < 3; i++)
            {
                uint c, m;
                if (GetVCPFeatureAndVCPFeatureReply(h, code, IntPtr.Zero, out c, out m)) { cur = (int)c; max = (int)m; return true; }
                Thread.Sleep(60);
            }
            return false;
        }

        static bool Write(IntPtr h, byte code, int v)
        {
            for (int i = 0; i < 3; i++) { if (SetVCPFeature(h, code, (uint)v)) return true; Thread.Sleep(80); }
            return false;
        }

        void Enumerate(bool full)
        {
            foreach (MonitorInfo m in Monitors) if (m.H != IntPtr.Zero) DestroyPhysicalMonitor(m.H);
            var list = new List<MonitorInfo>();
            Native.MonitorEnumProc cb = delegate(IntPtr mon, IntPtr dc, ref RECT r, IntPtr p)
            {
                MONITORINFOEX mi = Native.InfoOf(mon);
                uint n; if (!GetNumberOfPhysicalMonitorsFromHMONITOR(mon, out n) || n == 0) return true;
                var pm = new PHYSICAL_MONITOR[n];
                if (!GetPhysicalMonitorsFromHMONITOR(mon, n, pm)) return true;
                for (int i = 0; i < n; i++)
                {
                    var dd = new DISPLAY_DEVICE(); dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                    bool ok = Native.EnumDisplayDevices(mi.szDevice, (uint)i, ref dd, 1);
                    var m = new MonitorInfo { H = pm[i].h, Rect = mi.rcMonitor, Id = ok ? dd.DeviceID : mi.szDevice + i };
                    m.Name = EdidName(m.Id) ?? (ok ? dd.DeviceString : "Monitor");
                    MonitorInfo k;
                    if (known.TryGetValue(m.Id, out k))
                    {
                        m.HasBrightness = k.HasBrightness; m.UsesWmi = k.UsesWmi; m.Brightness = k.Brightness; m.Max = k.Max;
                        m.Input = k.Input; m.Inputs = k.Inputs;
                    }
                    list.Add(m);
                }
                return true;
            };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            if (full)
            {
                foreach (MonitorInfo m in list) Fill(m);
                if (!list.Any(m => m.HasBrightness)) WmiBrightness.Attach(list);
            }
            Monitors = list;
        }

        static void ReadValues(MonitorInfo m)
        {
            if (m.UsesWmi || m.Dirty) return;
            int c, x;
            bool ok = Read(m.H, VCP_BRIGHTNESS, out c, out x);
            if (m.Dirty) return;                    // mudou pela rodinha durante a leitura
            if (ok) { m.HasBrightness = true; m.Max = x > 0 ? x : 100; m.Brightness = (int)Math.Round(c * 100.0 / m.Max); }
            m.InputRead = Read(m.H, VCP_INPUT, out c, out x) && (c & 0xFF) != 0;
            if (m.InputRead) m.Input = c & 0xFF;
        }

        List<int> ReadInputs(MonitorInfo m)
        {
            List<int> res;
            if (capsCache.TryGetValue(m.Id, out res)) return res;
            res = new List<int>();
            for (int tries = 0; tries < 3 && res.Count == 0; tries++)
            {
                uint len;
                if (!GetCapabilitiesStringLength(m.H, out len) || len == 0) { Thread.Sleep(100); continue; }
                var sb = new StringBuilder((int)len + 1);
                if (!CapabilitiesRequestAndCapabilitiesReply(m.H, sb, len)) { Thread.Sleep(100); continue; }
                Match k = Regex.Match(sb.ToString(), @"[ (]60\s*\(([0-9A-Fa-f ]+)\)");
                if (!k.Success) break;
                foreach (string s in k.Groups[1].Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    res.Add(int.Parse(s, NumberStyles.HexNumber) & 0xFF);
            }
            bool real = res.Count > 0;             // a lista padrao nao e guardada: tenta ler de novo na proxima
            if (!real) res.AddRange(new[] { 0x0F, 0x11, 0x12 });
            if (!res.Contains(m.Input)) res.Insert(0, m.Input);
            if (real) capsCache[m.Id] = res;
            return res;
        }

        static string EdidName(string id)
        {
            try
            {
                string[] p = id.Split('#');
                if (p.Length < 3) return null;
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY\" + p[1] + "\\" + p[2] + @"\Device Parameters"))
                {
                    var e = k == null ? null : k.GetValue("EDID") as byte[];
                    if (e == null) return null;
                    for (int o = 54; o + 18 <= 126; o += 18)
                        if (e[o] == 0 && e[o + 1] == 0 && e[o + 3] == 0xFC)
                            return Encoding.ASCII.GetString(e, o + 5, 13).Split('\n')[0].Trim();
                }
            }
            catch { }
            return null;
        }

        public MonitorInfo At(POINT p)
        {
            List<MonitorInfo> l = Monitors;
            return l.FirstOrDefault(m => m.Rect.Contains(p)) ?? l.FirstOrDefault();
        }

        // So o ultimo valor pedido e enviado, para a rodinha nunca acumular atraso
        public void SetBrightness(MonitorInfo m, int pct)
        {
            if (!m.HasBrightness) return;
            m.Brightness = Math.Max(0, Math.Min(100, pct));
            m.Dirty = true;
            if (Interlocked.Exchange(ref flushQueued, 1) == 0) queue.Add(Flush);
        }

        void Flush()
        {
            Interlocked.Exchange(ref flushQueued, 0);
            foreach (MonitorInfo m in Monitors)
                if (m.Dirty)
                {
                    m.Dirty = false;
                    if (m.UsesWmi) WmiBrightness.Set(m.Brightness);
                    else Write(m.H, VCP_BRIGHTNESS, (int)Math.Round(m.Brightness * m.Max / 100.0));
                }
        }

        // autoReturnMs > 0: volta sozinho depois desse tempo (usado no teste)
        public void SwitchInput(string id, int target, bool protect, int autoReturnMs, Dictionary<int, int> jumpKeys)
        {
            queue.Add(delegate { DoSwitch(id, target, protect, autoReturnMs, jumpKeys); });
        }

        void DoSwitch(string id, int target, bool protect, int autoReturnMs, Dictionary<int, int> jumpKeys)
        {
            int pc; lock (home) home.TryGetValue(id, out pc);
            if (pc != 0 && target == pc) { GoHome(id, pc); return; }
            MonitorInfo m = Monitors.FirstOrDefault(x => x.Id == id);
            if (m == null) return;
            int cur, max;
            int orig = Read(m.H, VCP_INPUT, out cur, out max) ? cur & 0xFF : m.Input;
            if (orig == target || orig == 0) { FullRefresh(); return; }
            if (!protect)
            {
                lock (home) if (pc == 0) home[id] = orig;
                leftAt = Environment.TickCount;
                App.Log("entrada: de " + orig + " para " + target + ", PC continua em uso");
                bool went = pc != 0 ? MoveTo(id, target, 8, null) : Write(m.H, VCP_INPUT, target);
                if (went)
                {
                    MonitorInfo now2 = Monitors.FirstOrDefault(x => x.Id == id) ?? m; now2.Input = target; known[id] = now2; Raise(); return;
                }
                if (pc == 0) { lock (home) home.Remove(id); Refused(); }
                FullRefresh(); return;
            }
            if (pc != 0) { orig = pc; lock (home) home.Remove(id); }      // a protecao foi ligada com a tela ja fora do PC
            InputGuard guard = null;
            guard = new InputGuard(1500, jumpKeys); guard.Start();
            try
            {
                if (!Write(m.H, VCP_INPUT, target))
                {
                    Refused(); return;
                }
                m.Input = target;
                Away = true;
                App.Log("entrada: PC=" + orig + ", foi para " + target);
                int next, now = target;
                while ((next = guard.Wait(autoReturnMs)) != 0 && next != orig)
                {
                    if (next == now) continue;
                    App.Log("entrada: atalho para pular de " + now + " para " + next);
                    guard.Rearm();
                    InputGuard g = guard;
                    MoveTo(id, next, 8, delegate { return g.Returning; });
                    now = next;
                }
                App.Log("entrada: pedido de volta ao PC");
                MoveTo(id, orig, 20, null);
                MonitorInfo back;
                if (known.TryGetValue(id, out back)) back.Input = orig;
            }
            finally
            {
                guard.Stop();
                Away = false;
            }
            FullRefresh();
        }

        void Refused()
        {
            Action<string> f = Failed;
            if (f != null) f(Lang.T("O monitor não aceitou a troca de entrada. Confira se a opção DDC/CI está ligada no menu dele.", "The monitor did not accept the input switch. Check that DDC/CI is turned on in its menu."));
        }

        // Repete o pedido ate o monitor confirmar, acabar as tentativas ou alguem cancelar
        bool MoveTo(string id, int input, int tries, Func<bool> cancel)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            // O monitor ignora pedidos enquanto acorda na nova entrada. No VG270 a volta levou de 2 a 5 s
            // com qualquer intervalo entre pedidos: o tempo e do monitor, so resta insistir.
            for (int i = 0; i < tries && (cancel == null || !cancel()); i++)
            {
                MonitorInfo m = Monitors.FirstOrDefault(x => x.Id == id);
                bool sent = m != null && SetVCPFeature(m.H, VCP_INPUT, (uint)input);
                uint c = 0, x2;
                if (sent)
                {
                    Thread.Sleep(400);
                    if (GetVCPFeatureAndVCPFeatureReply(m.H, VCP_INPUT, IntPtr.Zero, out c, out x2) && (c & 0xFF) == input)
                    {
                        App.Log("entrada: confirmou " + input + " no pedido " + (i + 1) + " em " + sw.ElapsedMilliseconds + " ms");
                        return true;
                    }
                }
                App.Log("entrada: pedido " + (i + 1) + " monitor=" + (m != null) + " enviado=" + sent + " lido=" + c + " em " + sw.ElapsedMilliseconds + " ms");
                if (!sent) Thread.Sleep(300);
                // O Windows pode ter recriado o monitor durante a troca: pega identificadores novos
                if (!sent || i % 3 == 2) Enumerate(false);
            }
            App.Log("entrada: o monitor nao confirmou a entrada " + input); return false;
        }
    }

    // Telas de notebook nao usam DDC; o Windows controla o brilho delas por WMI
    static class WmiBrightness
    {
        public static void Attach(List<MonitorInfo> list)
        {
            if (list.Count == 0) return;
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"))
                    foreach (System.Management.ManagementBaseObject o in s.Get())
                    {
                        list[0].UsesWmi = list[0].HasBrightness = true;
                        list[0].Brightness = Convert.ToInt32(o["CurrentBrightness"]);
                        return;
                    }
            }
            catch { }
        }

        public static void Set(int pct)
        {
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE"))
                    foreach (System.Management.ManagementObject o in s.Get())
                        o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)pct });
            }
            catch (Exception ex) { App.Log(ex); }
        }
    }
}
