using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Deckline
{
    // Bateria pelos caminhos padrao, sem nada especifico de marca:
    // 1. a porcentagem que o proprio Windows publica para qualquer aparelho (nao so Bluetooth)
    // 2. o campo "Battery Strength" da especificacao HID, que mouses, teclados e fones podem declarar
    static class GenericBattery
    {
        [StructLayout(LayoutKind.Sequential)] struct DEVPROPKEY { public Guid g; public uint pid; }
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int len, string filter, uint flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buf, int len, uint flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint node, ref DEVPROPKEY k, out uint type, [Out] byte[] buf, ref int size, uint flags);
        [DllImport("hid")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid")] static extern int HidP_GetCaps(IntPtr p, [Out] ushort[] caps);
        [DllImport("hid")] static extern int HidP_GetValueCaps(int type, [Out] byte[] caps, ref ushort len, IntPtr p);
        [DllImport("hid")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint v, IntPtr p, byte[] report, int len);
        [DllImport("hid")] static extern bool HidD_GetFeature(SafeFileHandle h, [In, Out] byte[] b, int n);
        [DllImport("hid")] static extern bool HidD_GetInputReport(SafeFileHandle h, [In, Out] byte[] b, int n);
        [DllImport("hid")] static extern bool HidD_GetProductString(SafeFileHandle h, [Out] byte[] b, int n);

        static Guid BatteryKey = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5");

        static byte[] Prop(uint node, Guid g, uint pid)
        {
            var k = new DEVPROPKEY { g = g, pid = pid };
            var b = new byte[512]; int n = b.Length; uint t;
            return CM_Get_DevNode_PropertyW(node, ref k, out t, b, ref n, 0) == 0 && n > 0 ? b.Take(n).ToArray() : null;
        }

        // 1. Aparelhos conectados com a porcentagem publicada pelo Windows (USB, receptores, Bluetooth...)
        public static List<BatteryItem> FromWindows()
        {
            var l = new List<BatteryItem>();
            int len; if (CM_Get_Device_ID_List_SizeW(out len, null, 0x100) != 0 || len < 2) return l;   // so os presentes
            var buf = new char[len];
            if (CM_Get_Device_ID_ListW(null, buf, len, 0x100) != 0) return l;
            foreach (string id in new string(buf).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                // Bluetooth tem leitura propria, que sabe se o aparelho esta conectado
                if (id.StartsWith("BTH", StringComparison.OrdinalIgnoreCase)) continue;
                uint node; if (CM_Locate_DevNodeW(out node, id, 0) != 0) continue;
                byte[] pct = Prop(node, BatteryKey, 2);
                if (pct == null || pct[0] == 0 || pct[0] > 100) continue;
                byte[] nm = Prop(node, new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14) ?? Prop(node, new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 2);
                string name = nm == null ? "" : Encoding.Unicode.GetString(nm).TrimEnd('\0');
                if (name.Length == 0) continue;
                l.Add(new BatteryItem { Key = "win:" + id, Name = name, Percent = pct[0], Kind = KindOf(name, id) });
            }
            return l;
        }

        // 2. Campo padrao de bateria nos relatorios HID. A descricao de cada aparelho so e lida uma vez.
        class Spot { public int Type; public byte Report; public int Min, Max; public string Name; public BatteryKind Kind; }
        static readonly Dictionary<string, Spot> spots = new Dictionary<string, Spot>();

        public static BatteryItem FromHid(SafeFileHandle h, string path, ushort[] caps)
        {
            Spot s;
            if (!spots.TryGetValue(path, out s)) { s = Find(h, path, caps); spots[path] = s; }
            if (s == null) return null;
            IntPtr pp; if (!HidD_GetPreparsedData(h, out pp)) return null;
            try
            {
                int n = s.Type == 2 ? caps[4] : caps[2]; if (n < 2) return null;
                var r = new byte[n]; r[0] = s.Report;
                if (!(s.Type == 2 ? HidD_GetFeature(h, r, n) : HidD_GetInputReport(h, r, n))) return null;
                uint v; if (HidP_GetUsageValue(s.Type, 0x06, 0, 0x20, out v, pp, r, n) != 0x110000) return null;
                if (s.Max <= s.Min) return null;
                int pct = (int)Math.Round(((int)v - s.Min) * 100.0 / (s.Max - s.Min));
                if (pct <= 0 || pct > 100) return null;           // zero costuma ser "sem leitura"
                return new BatteryItem { Key = "hid:" + Instance(path), Name = s.Name, Percent = pct, Kind = s.Kind };
            }
            finally { HidD_FreePreparsedData(pp); }
        }

        static Spot Find(SafeFileHandle h, string path, ushort[] caps)
        {
            IntPtr pp; if (!HidD_GetPreparsedData(h, out pp)) return null;
            try
            {
                foreach (int type in new[] { 2, 0 })                  // feature primeiro: e o que da para pedir a qualquer hora
                {
                    ushort count = caps[type == 2 ? 30 : 24]; if (count == 0) continue;
                    var vc = new byte[72 * count];
                    if (HidP_GetValueCaps(type, vc, ref count, pp) != 0x110000) continue;
                    for (int i = 0; i < count; i++)
                    {
                        int o = i * 72;
                        if (BitConverter.ToUInt16(vc, o) != 0x06 || vc[o + 16] != 0 || BitConverter.ToUInt16(vc, o + 56) != 0x20) continue;
                        var name = new byte[256];
                        string product = HidD_GetProductString(h, name, name.Length) ? Encoding.Unicode.GetString(name).Split('\0')[0].Trim() : "";
                        if (product.Length == 0) product = "USB";
                        return new Spot { Type = type, Report = vc[o + 2], Min = BitConverter.ToInt32(vc, o + 44), Max = BitConverter.ToInt32(vc, o + 48), Name = product, Kind = KindOf(product, path, caps) };
                    }
                }
                return null;
            }
            finally { HidD_FreePreparsedData(pp); }
        }

        static string Instance(string path)
        {
            Match m = Regex.Match(path, @"vid_[0-9a-f]{4}&pid_[0-9a-f]{4}", RegexOptions.IgnoreCase);
            return m.Success ? m.Value.ToUpperInvariant() : path;
        }

        static BatteryKind KindOf(string name, string id) { return KindOf(name, id, null); }
        static BatteryKind KindOf(string name, string id, ushort[] caps)
        {
            if (Regex.IsMatch(name, "headset|headphone|earbud|buds|fone|audio|áudio", RegexOptions.IgnoreCase)) return BatteryKind.Headset;
            if (Regex.IsMatch(name, "mouse|trackball", RegexOptions.IgnoreCase) || (caps != null && caps[1] == 1 && caps[0] == 2)) return BatteryKind.Mouse;
            if (Regex.IsMatch(name, "keyboard|teclado|\\bkb\\b", RegexOptions.IgnoreCase) || (caps != null && caps[1] == 1 && caps[0] == 6)) return BatteryKind.Keyboard;
            if (Regex.IsMatch(name, "controller|gamepad|controle|joystick", RegexOptions.IgnoreCase) || (caps != null && caps[1] == 1 && (caps[0] == 4 || caps[0] == 5))) return BatteryKind.Controller;
            return BatteryKind.Other;
        }
    }
}
