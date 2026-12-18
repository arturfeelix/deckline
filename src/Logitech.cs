using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Deckline
{
    // Bateria de mouses, teclados e fones Logitech pelo receptor USB (ou pelo cabo).
    // Protocolo HID++ 2.0: cada recurso tem um numero fixo e um indice que muda de aparelho para aparelho.
    // Aqui so ha perguntas; nada e gravado no aparelho. Por Bluetooth quem responde e o proprio Windows.
    static class Logitech
    {
        const int Root = 0x0000, NameType = 0x0005, Level = 0x1000, Voltage = 0x1001, Unified = 0x1004, Adc = 0x1F20;
        const byte Me = 0x0B;                       // marca as nossas perguntas, para nao confundir com as do G HUB

        class Found
        {
            public int Feature; public byte Index; public string Name; public BatteryKind Kind;
            public BatteryItem Last; public int LastTick;
        }
        // O que ja foi descoberto de cada aparelho: depois da primeira vez, cada leitura e uma pergunta so
        static readonly Dictionary<string, Found> cache = new Dictionary<string, Found>();

        public static bool Is(string path) { return Regex.IsMatch(path, "vid_046d", RegexOptions.IgnoreCase); }

        public static void Read(SafeFileHandle h, string path, int pid, int usagePage, int usage, int inLen, int outLen, List<BatteryItem> l)
        {
            // Canal de mensagens longas (20 bytes), o unico que todos os aparelhos HID++ 2.0 entendem
            if (outLen != 20 || inLen != 20 || !((usagePage == 0xFF00 && usage == 2) || usagePage == 0xFF43)) return;
            bool receiver = (pid & 0xFF00) == 0xC500;   // um receptor atende ate 6 aparelhos; os outros sao o proprio aparelho
            for (int n = receiver ? 1 : 0xFF; n <= (receiver ? 6 : 0xFF); n++)
            {
                BatteryItem it = One(h, path, (byte)n);
                if (it != null) l.Add(it);
            }
        }

        static BatteryItem One(SafeFileHandle h, string path, byte dev)
        {
            string key = "logi:" + path + "#" + dev; Found f; bool silent;
            if (!cache.TryGetValue(key, out f))
            {
                f = Discover(h, dev, out silent);
                if (f == null) return null;
                lock (cache) cache[key] = f;
            }
            byte[] r = Ask(h, dev, f.Index, f.Feature == Unified ? 1 : 0, 0, 0, out silent);
            if (r == null)
            {
                // Mouse e teclado dormem e param de responder: mantem a ultima leitura por um tempo.
                // Ja o "estou desligado" que o receptor do fone responde vale na hora.
                if (silent && f.Last != null && unchecked(Environment.TickCount - f.LastTick) < 1800000) return f.Last;
                f.Last = null; if (!silent && f.Kind != BatteryKind.Headset) cache.Remove(key);
                return null;
            }
            var it = new BatteryItem { Key = key, Name = f.Name, Kind = f.Kind };
            if (f.Feature == Unified)
            {
                it.Percent = r[0]; it.Charging = r[2] == 1 || r[2] == 2;
                if (r[0] == 0) { it.Percent = r[1] >= 8 ? 90 : r[1] >= 4 ? 55 : r[1] >= 2 ? 20 : 5; it.Approx = true; }
            }
            else if (f.Feature == Level)
            {
                it.Percent = r[0]; it.Charging = r[2] == 1 || r[2] == 2 || r[2] == 4;
                if (r[0] == 0 && r[2] != 0) it.Percent = -1;
            }
            else
            {
                int mv = r[0] << 8 | r[1];
                if (mv < 2500 || mv > 5000) return null;                        // fone desligado
                it.Charging = f.Feature == Adc ? (r[2] & 0x82) != 0 : (r[2] & 0x80) != 0;
                it.Approx = true;
                // Carregando, a voltagem sobe e enganaria: segue com a ultima leitura feita fora do carregador
                it.Percent = it.Charging && f.Last != null && f.Last.Percent >= 0 ? f.Last.Percent : FromVoltage(mv);
            }
            if (it.Percent > 100) it.Percent = 100;
            f.Last = it; f.LastTick = Environment.TickCount;
            return it;
        }

        static Found Discover(SafeFileHandle h, byte dev, out bool silent)
        {
            foreach (int feature in new[] { Unified, Level, Voltage, Adc })
            {
                byte[] r = Ask(h, dev, 0, 0, (byte)(feature >> 8), (byte)feature, out silent);
                if (r == null) return null;         // ninguem nesse numero, ou aparelho antigo (HID++ 1.0)
                if (r[0] == 0) continue;
                var f = new Found { Feature = feature, Index = r[0], Name = "Logitech", Kind = feature == Adc ? BatteryKind.Headset : BatteryKind.Other };
                byte[] i = Ask(h, dev, 0, 0, NameType >> 8, NameType & 255, out silent);
                if (i != null && i[0] != 0)
                {
                    byte ix = i[0]; byte[] t = Ask(h, dev, ix, 2, 0, 0, out silent);
                    if (t != null) f.Kind = t[0] == 3 || t[0] == 4 || t[0] == 5 ? BatteryKind.Mouse : t[0] == 0 || t[0] == 2 ? BatteryKind.Keyboard : t[0] == 8 ? BatteryKind.Headset : f.Kind;
                    byte[] c = Ask(h, dev, ix, 0, 0, 0, out silent); var name = new StringBuilder();
                    while (c != null && name.Length < c[0] && name.Length < 64)
                    {
                        byte[] part = Ask(h, dev, ix, 1, (byte)name.Length, 0, out silent); if (part == null) break;
                        string s = Encoding.ASCII.GetString(part, 0, Math.Min(16, c[0] - name.Length)).TrimEnd('\0');
                        if (s.Length == 0) break; name.Append(s);
                    }
                    if (name.Length > 0) f.Name = name.ToString();
                }
                return f;
            }
            silent = false; return null;
        }

        // Pergunta e espera a resposta certa. silent = ninguem respondeu; senao o aparelho (ou o receptor) recusou
        static byte[] Ask(SafeFileHandle h, byte dev, byte index, int function, byte a, byte b, out bool silent)
        {
            byte call = (byte)(function << 4 | Me);
            var o = new byte[20]; o[0] = 0x11; o[1] = dev; o[2] = index; o[3] = call; o[4] = a; o[5] = b;
            silent = true;
            if (Hid.Io(h, o, true, 200) <= 0) return null;
            int t0 = Environment.TickCount, left = 300;
            while (left > 0)
            {
                var r = new byte[20];
                if (Hid.Io(h, r, false, left) <= 0) return null;
                if (r[1] == dev && r[2] == index && r[3] == call) { silent = false; return r.Skip(4).ToArray(); }
                if (r[1] == dev && (r[2] == 0xFF || r[2] == 0x8F) && r[3] == index && r[4] == call) { silent = false; return null; }
                left = 300 - unchecked(Environment.TickCount - t0);
            }
            return null;
        }

        // Curva de descarga de uma bateria de litio (a mesma usada pelo Solaar), em degraus de 5%
        static readonly int[] Mv = { 4186, 4067, 3989, 3922, 3859, 3811, 3778, 3751, 3717, 3671, 3646, 3579, 3500 };
        static readonly int[] Pct = { 100, 90, 80, 70, 60, 50, 40, 30, 20, 10, 5, 2, 0 };
        internal static int FromVoltage(int mv)
        {
            if (mv >= Mv[0]) return 100;
            for (int i = 1; i < Mv.Length; i++)
                if (mv >= Mv[i])
                {
                    double p = Pct[i] + (double)(mv - Mv[i]) / (Mv[i - 1] - Mv[i]) * (Pct[i - 1] - Pct[i]);
                    return p < 7.5 ? (int)Math.Round(p) : (int)Math.Round(p / 5) * 5;
                }
            return 0;
        }
    }
}
