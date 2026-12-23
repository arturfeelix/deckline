using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Deckline
{
    public enum BatteryKind { Controller, Headset, Mouse, Keyboard, Other }

    public class BatteryItem
    {
        public string Key, Name;
        public int Percent = -1;        // -1 = o controle nao informa
        public bool Approx;             // leitura por niveis, nao por porcentagem
        public bool Charging, Wired;
        public BatteryKind Kind = BatteryKind.Controller;
        public bool IsController { get { return Kind == BatteryKind.Controller; } }
        public bool IsHeadset { get { return Kind == BatteryKind.Headset; } }
        public string Text
        {
            get { return Percent < 0 ? "—" : (Approx ? "~" : "") + Percent + "%"; }
        }
    }

    public class BatteryMonitor
    {
        public volatile List<BatteryItem> Items = new List<BatteryItem>();
        public event Action Changed;
        readonly AutoResetEvent wake = new AutoResetEvent(false);

        public void Start()
        {
            var t = new Thread(Loop); t.IsBackground = true; t.Name = "Bateria"; t.Priority = ThreadPriority.BelowNormal; t.Start();
        }
        public void Poke() { wake.Set(); }

        void Loop()
        {
            bool again = false;
            while (true)
            {
                try { Items = Scan(); } catch (Exception ex) { App.Log(ex); }
                Action h = Changed; if (h != null) h();
                // Uma leitura por minuto; conectar/desconectar um aparelho acorda antes
                // e confere de novo logo depois, porque o fone so informa a bateria alguns segundos apos conectar
                bool woken = wake.WaitOne(again ? 8000 : 60000); again = woken;
                if (woken) while (wake.WaitOne(1500)) { }
            }
        }

        public static List<BatteryItem> Scan()
        {
            List<BatteryItem> list = Hid.Read();
            foreach (BatteryItem b in Bluetooth.Read()) if (!list.Any(x => x.Key == b.Key)) list.Add(b);
            // O Windows tambem publica a bateria de alguns aparelhos USB; vale se ninguem leu o mesmo nome
            foreach (BatteryItem b in GenericBattery.FromWindows()) if (!list.Any(x => x.Key == b.Key || x.Name == b.Name)) list.Add(b);
            // Um controle Bluetooth aparece tambem no XInput: fica so a leitura mais exata
            int dup = list.Count(b => b.IsController && !Regex.IsMatch(b.Name, "DualS|Switch"));
            foreach (BatteryItem x in XInput.Read())
            {
                if (dup > 0) { dup--; continue; }
                list.Add(x);
            }
            return list.OrderByDescending(b => b.IsController).ThenBy(b => b.Percent < 0).ThenBy(b => b.Name).ToList();
        }
    }

    static class XInput
    {
        [StructLayout(LayoutKind.Sequential)] struct BATT { public byte type, level; }
        [DllImport("xinput1_4")] static extern int XInputGetBatteryInformation(int i, byte devType, out BATT b);
        [DllImport("xinput1_4")] static extern int XInputGetState(int i, byte[] state);
        [DllImport("xinput1_4", EntryPoint = "#108")] static extern int XInputGetCapabilitiesEx(int one, int i, int flags, byte[] caps);

        public static List<BatteryItem> Read()
        {
            var l = new List<BatteryItem>();
            var st = new byte[16];
            for (int i = 0; i < 4; i++)
            {
                if (XInputGetState(i, st) != 0) continue;
                var it = new BatteryItem { Key = "xi:" + i, Name = Lang.T("Controle Xbox ", "Xbox controller ") + (i + 1) };
                try
                {
                    var caps = new byte[64];
                    if (XInputGetCapabilitiesEx(1, i, 0, caps) == 0)
                    {
                        int vid = BitConverter.ToUInt16(caps, 20);
                        if (vid == 0x2DC8) it.Name = "8BitDo " + (i + 1);
                        else if (vid != 0x045E && vid != 0) it.Name = Lang.T("Controle ", "Controller ") + (i + 1);
                    }
                }
                catch (EntryPointNotFoundException) { }
                BATT b;
                if (XInputGetBatteryInformation(i, 0, out b) == 0)
                {
                    if (b.type == 1) it.Wired = true;
                    else if (b.type == 2 || b.type == 3)
                    {
                        it.Approx = true;
                        it.Percent = b.level == 0 ? 5 : b.level == 1 ? 30 : b.level == 2 ? 65 : 100;
                    }
                }
                l.Add(it);
            }
            return l;
        }
    }

    // Porcentagem que o proprio Windows publica para aparelhos Bluetooth (Xbox, 8BitDo, fones...)
    static class Bluetooth
    {
        [StructLayout(LayoutKind.Sequential)] struct DEVPROPKEY { public Guid g; public uint pid; }
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int len, string filter, uint flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buf, int len, uint flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint node, ref DEVPROPKEY k, out uint type, [Out] byte[] buf, ref int size, uint flags);

        static byte[] Prop(uint node, string g, uint pid)
        {
            var k = new DEVPROPKEY { g = new Guid(g), pid = pid };
            var b = new byte[512]; int n = b.Length; uint t;
            return CM_Get_DevNode_PropertyW(node, ref k, out t, b, ref n, 0) == 0 && n > 0 ? b.Take(n).ToArray() : null;
        }

        public static List<BatteryItem> Read()
        {
            var l = new List<BatteryItem>(); var audio = new HashSet<string>();
            foreach (string en in new[] { "BTHLE", "BTHENUM" })
            {
                int len; if (CM_Get_Device_ID_List_SizeW(out len, en, 0x101) != 0 || len < 2) continue;
                var buf = new char[len];
                if (CM_Get_Device_ID_ListW(en, buf, len, 0x101) != 0) continue;
                string[] ids = new string(buf).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string id in ids)
                {
                    // Servicos de audio que so fones e caixas oferecem (celulares oferecem o outro lado: 110A e 111F)
                    if (Regex.IsMatch(id, "{0000(111E|110B|1108)-", RegexOptions.IgnoreCase)) audio.Add(KeyOf(id));
                    uint node; if (CM_Locate_DevNodeW(out node, id, 0) != 0) continue;
                    byte[] pct = Prop(node, "104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2);
                    if (pct == null || pct[0] > 100) continue;
                    string key = KeyOf(id);
                    // Nos fones a bateria fica num servico, e quem sabe se esta conectado e o aparelho em si
                    string owner = ids.FirstOrDefault(x => x.IndexOf("\\DEV_", StringComparison.OrdinalIgnoreCase) > 0 && KeyOf(x) == key);
                    uint dev; if (owner == null || CM_Locate_DevNodeW(out dev, owner, 0) != 0) dev = node;
                    byte[] con = Prop(dev, "83DA6326-97A6-4088-9453-A1923F573B29", 15);
                    if (con != null && con[0] == 0) continue;
                    if (l.Any(x => x.Key == key)) continue;
                    byte[] nm = Prop(node, "A45C254E-DF1C-4EFD-8020-67D146A850E0", 14) ?? Prop(node, "B725F130-47EF-101A-A5F1-02608C9EEBAC", 10);
                    string name = nm == null ? "Bluetooth" : Encoding.Unicode.GetString(nm).TrimEnd('\0');
                    name = Regex.Replace(name, @" (Hands-Free.*|Avrcp.*)$", "");
                    l.Add(new BatteryItem
                    {
                        Key = key, Name = name, Percent = pct[0],
                        Kind = Regex.IsMatch(name, "xbox|8bitdo|controller|gamepad|joy-?con|dualsense|dualshock|controle|stadia", RegexOptions.IgnoreCase) ? BatteryKind.Controller : BatteryKind.Other
                    });
                }
            }
            foreach (BatteryItem b in l)
                if (b.Kind == BatteryKind.Other)
                    b.Kind = audio.Contains(b.Key) || Regex.IsMatch(b.Name, "headset|headphone|earbud|buds|fone", RegexOptions.IgnoreCase) ? BatteryKind.Headset
                        : Regex.IsMatch(b.Name, @"mouse|trackball|mx (master|anywhere|ergo|vertical)|\blift\b|pebble m", RegexOptions.IgnoreCase) ? BatteryKind.Mouse
                        : Regex.IsMatch(b.Name, @"keyboard|teclado|\bkb\b|keys\b|keychron", RegexOptions.IgnoreCase) ? BatteryKind.Keyboard : BatteryKind.Other;
            return l;
        }

        static string KeyOf(string id)
        {
            Match mac = Regex.Match(id, @"(?:DEV_|&)([0-9A-F]{12})(?:\\|_|$)", RegexOptions.IgnoreCase);
            return "bt:" + (mac.Success ? mac.Groups[1].Value.ToUpperInvariant() : id);
        }
    }

    // Leitura direta dos relatorios HID: PlayStation, 8BitDo e Switch Pro
    static class Hid
    {
        [StructLayout(LayoutKind.Sequential)] struct ATTR { public int size; public ushort vid, pid, ver; }
        [DllImport("hid")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref ATTR a);
        [DllImport("hid")] static extern bool HidD_GetFeature(SafeFileHandle h, [In, Out] byte[] b, int n);
        [DllImport("hid")] static extern bool HidD_GetSerialNumberString(SafeFileHandle h, [Out] byte[] b, int n);
        [DllImport("hid")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid")] static extern int HidP_GetCaps(IntPtr p, [Out] ushort[] caps);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid g, string id, uint flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, [Out] char[] buf, int len, uint flags);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string n, uint acc, uint share, IntPtr sec, uint disp, uint fl, IntPtr t);
        [DllImport("kernel32", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int n, IntPtr read, IntPtr ov);
        [DllImport("kernel32", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int n, IntPtr wr, IntPtr ov);
        [DllImport("kernel32", SetLastError = true)] static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);

        public static List<BatteryItem> Read()
        {
            var l = new List<BatteryItem>();
            Guid g; HidD_GetHidGuid(out g);
            int len; if (CM_Get_Device_Interface_List_SizeW(out len, ref g, null, 0) != 0 || len < 2) return l;
            var buf = new char[len];
            if (CM_Get_Device_Interface_ListW(ref g, null, buf, len, 0) != 0) return l;
            foreach (string path in new string(buf).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    BatteryItem it = ReadOne(path, l);
                    if (it == null) continue;
                    // O mesmo controle no cabo e no Bluetooth ao mesmo tempo: fica um so, o do cabo
                    int same = l.FindIndex(x => x.Key == it.Key);
                    if (same < 0) l.Add(it); else if (it.Wired && !l[same].Wired) l[same] = it;
                }
                catch (Exception ex) { App.Log(ex); }
            }
            return l;
        }

        static BatteryItem ReadOne(string path, List<BatteryItem> l)
        {
            // Mouse e teclado o Windows so deixa abrir para consulta (sem ler o que e digitado): basta para a leitura generica
            SafeFileHandle open = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            bool limited = open.IsInvalid;
            if (limited) { open.Dispose(); open = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); }
            using (SafeFileHandle h = open)
            {
                if (h.IsInvalid) return null;
                var a = new ATTR(); a.size = Marshal.SizeOf(a);
                if (!HidD_GetAttributes(h, ref a)) return null;
                IntPtr pp; if (!HidD_GetPreparsedData(h, out pp)) return null;
                var caps = new ushort[40]; HidP_GetCaps(pp, caps); HidD_FreePreparsedData(pp);
                int inLen = caps[2], outLen = caps[3], featLen = caps[4];
                bool known = a.vid == 0x046D || a.vid == 0x054C || a.vid == 0x2DC8 || a.vid == 0x057E;
                bool bt = path.IndexOf("{00001124", StringComparison.OrdinalIgnoreCase) >= 0 || path.IndexOf("{00001812", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!known || limited)
                {
                    BatteryItem g = GenericBattery.FromHid(h, path, caps);
                    // Controle que informa o endereco dele: a mesma chave no cabo, no Bluetooth e na leitura do Windows
                    if (g != null && g.IsController) { string id = Serial(h, path); if (Regex.IsMatch(id, "^(?!0000)[0-9A-F]{12}$")) g.Key = "bt:" + id; }
                    if (g != null && !l.Any(x => x.Key == g.Key)) l.Add(g);
                    return null;
                }
                if (a.vid == 0x046D) { Logitech.Read(h, path, a.pid, caps[1], caps[0], inLen, outLen, l); return null; }
                if (caps[1] != 1 || (caps[0] != 5 && caps[0] != 4) || inLen < 10) return null; // so joystick/gamepad
                var it = new BatteryItem { Key = "bt:" + Serial(h, path) };
                if (a.vid == 0x054C && !bt) SonyMac(h, a.pid, featLen, it);
                if (a.vid == 0x054C) return Sony(h, a.pid, bt, inLen, featLen, it) ? it : null;
                if (a.vid == 0x2DC8) { it.Name = "8BitDo"; return EightBitDo(h, a.pid, bt, inLen, featLen, it) ? it : null; }
                if (a.pid == 0x2009) { it.Name = "Switch Pro"; return SwitchPro(h, inLen, outLen, it) ? it : null; }
                return null;
            }
        }

        static string Serial(SafeFileHandle h, string path)
        {
            var b = new byte[256];
            if (HidD_GetSerialNumberString(h, b, b.Length))
            {
                string s = Encoding.Unicode.GetString(b).Split('\0')[0].Replace(":", "").Replace("-", "").ToUpperInvariant();
                if (s.Length > 0) return s;
            }
            return path;
        }

        // No cabo muitos controles nao informam o numero de serie do jeito comum, e o mesmo controle aparecia duas vezes
        // com o Bluetooth ligado. O endereco Bluetooth dele vem em relatorios proprios (so leitura, os mesmos que a SDL e
        // o driver do Linux usam), de tras para a frente. Se nao vier, a chave continua a de antes.
        static void SetMac(BatteryItem it, byte[] f, int at)
        {
            string s = ""; for (int i = at + 5; i >= at; i--) s += f[i].ToString("X2");
            if (f[at + 5] == 0 && f[at + 4] == 0 || s == "FFFFFFFFFFFF") return;
            it.Key = "bt:" + s;
        }

        static void SonyMac(SafeFileHandle h, int pid, int featLen, BatteryItem it)
        {
            var f = new byte[Math.Max(64, featLen)]; f[0] = (byte)(pid == 0x0CE6 || pid == 0x0DF2 ? 0x09 : 0x12);
            if (HidD_GetFeature(h, f, f.Length)) SetMac(it, f, 1);
        }

        static bool Sony(SafeFileHandle h, int pid, bool bt, int inLen, int featLen, BatteryItem it)
        {
            bool ds5 = pid == 0x0CE6 || pid == 0x0DF2, ds4 = pid == 0x05C4 || pid == 0x09CC || pid == 0x0BA0;
            if (!ds5 && !ds4) return false;
            it.Name = pid == 0x0DF2 ? "DualSense Edge" : ds5 ? "DualSense" : "DualShock 4";
            int full = ds5 ? 0x31 : 0x11;
            byte[] r = bt ? ReadReport(h, inLen, 250, full) : ReadReport(h, inLen, 500, 0x01);
            if (r == null && bt)
            {
                // Por Bluetooth o controle comeca num modo resumido, sem bateria. Ler a calibracao ativa o completo.
                var f = new byte[Math.Max(64, featLen)]; f[0] = 0x05;
                HidD_GetFeature(h, f, f.Length);
                r = ReadReport(h, inLen, 1000, full);
            }
            if (r == null || r.Length < 55) return false;
            it.Wired = !bt;
            if (ds5)
            {
                int s = r[bt ? 54 : 53], st = s >> 4;
                it.Percent = st == 2 ? 100 : Math.Min(100, (s & 15) * 10 + 5);
                it.Charging = st == 1;
            }
            else
            {
                if (pid == 0x0BA0 && (r[31] & 4) != 0) return false; // adaptador sem controle ligado
                int s = r[bt ? 32 : 30], lv = s & 15; bool cable = (s & 16) != 0;
                it.Percent = cable && lv > 10 ? 100 : Math.Min(100, lv * 10 + 5);
                it.Charging = cable && lv <= 10;
            }
            return true;
        }

        static bool EightBitDo(SafeFileHandle h, int pid, bool bt, int inLen, int featLen, BatteryItem it)
        {
            if (pid >= 0x301B && pid <= 0x301D) return false;        // Ultimate 2C: nao envia bateria
            if (pid == 0x6011 || pid == 0x6012 || pid == 0x202F || pid == 0x2067)
            {
                // Ultimate 2 e 3 ja mandam a bateria; no Ultimate 2 so a partir do firmware 1.03 (relatorio de 34 bytes)
                if (inLen < ((pid & 0xFFF0) == 0x6010 ? 34 : 15)) return false;
                if (pid == 0x202F && !bt)
                {
                    var q = new byte[Math.Max(64, featLen)]; q[0] = 0x30;
                    if (HidD_GetFeature(h, q, q.Length)) SetMac(it, q, 11);
                }
            }
            else
            {
                // Modelos anteriores (Pro 2, Pro 3, SN30 Pro...): este pedido ativa o relatorio completo.
                // No modo Xbox (XInput) ele nao existe, e o controle nao informa a bateria ao Windows.
                var f = new byte[Math.Max(64, featLen)]; f[0] = 0x06;
                if (!HidD_GetFeature(h, f, f.Length)) return false;
                if (!bt) SetMac(it, f, 5);
            }
            byte[] r = ReadReport(h, inLen, 600, 0x04) ?? ReadReport(h, inLen, 300, 0x01);
            if (r == null || r.Length < 15) return false;
            int lv = r[14] & 0x7F; if (lv == 0 || lv > 100) return false;
            it.Percent = lv; it.Charging = (r[14] & 0x80) != 0 && lv < 100;
            return true;
        }

        static bool SwitchPro(SafeFileHandle h, int inLen, int outLen, BatteryItem it)
        {
            byte[] r = ReadReport(h, inLen, 150, 0x30);
            if (r == null)
            {
                var o = new byte[Math.Max(49, outLen)];
                new byte[] { 1, 0, 0, 1, 0x40, 0x40, 0, 1, 0x40, 0x40, 0x50 }.CopyTo(o, 0);
                Io(h, o, true, 300);
                r = ReadReport(h, inLen, 600, 0x21);
            }
            if (r == null) return false;
            int b = r[2] >> 4;
            it.Percent = Math.Min(100, (b >> 1) * 25); it.Approx = true; it.Charging = (b & 1) != 0;
            return true;
        }

        static byte[] ReadReport(SafeFileHandle h, int len, int ms, int wantId)
        {
            int t0 = Environment.TickCount, left = ms;
            while (left > 0)
            {
                var b = new byte[len];
                if (Io(h, b, false, left) <= 0) return null;
                if (b[0] == wantId) return b;
                left = ms - unchecked(Environment.TickCount - t0);
            }
            return null;
        }

        internal static int Io(SafeFileHandle h, byte[] data, bool write, int ms)
        {
            IntPtr mem = Marshal.AllocHGlobal(data.Length), ov = Marshal.AllocHGlobal(32);
            using (var ev = new ManualResetEvent(false))
            {
                try
                {
                    for (int i = 0; i < 32; i += 8) Marshal.WriteInt64(ov, i, 0);
                    Marshal.WriteIntPtr(ov, 24, ev.SafeWaitHandle.DangerousGetHandle());
                    Marshal.Copy(data, 0, mem, data.Length);
                    bool ok = write ? WriteFile(h, mem, data.Length, IntPtr.Zero, ov) : ReadFile(h, mem, data.Length, IntPtr.Zero, ov);
                    int n;
                    if (!ok)
                    {
                        if (Marshal.GetLastWin32Error() != 997) return -1;
                        if (!ev.WaitOne(ms)) { CancelIoEx(h, ov); GetOverlappedResult(h, ov, out n, true); return -1; }
                    }
                    if (!GetOverlappedResult(h, ov, out n, true)) return -1;
                    if (!write) Marshal.Copy(mem, data, 0, data.Length);
                    return n;
                }
                finally { Marshal.FreeHGlobal(mem); Marshal.FreeHGlobal(ov); }
            }
        }
    }
}
