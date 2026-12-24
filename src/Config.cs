using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Deckline
{
    // Configuracao em texto simples (chave=valor). Fica ao lado do .exe quando a pasta permite gravar.
    public static class Config
    {
        static readonly Dictionary<string, string> map = new Dictionary<string, string>();
        static string file;
        public static string Folder { get { return Path.GetDirectoryName(file); } }

        public static void Load()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            file = Path.Combine(dir, "Deckline.ini");
            if (!CanWrite(dir))
            {
                dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Deckline");
                Directory.CreateDirectory(dir);
                file = Path.Combine(dir, "Deckline.ini");
            }
            // O programa se chamava WidgetBar: leva as configuracoes de quem ja usava
            string old = Path.Combine(dir, "WidgetBar.ini");
            if (!File.Exists(file) && File.Exists(old)) try { File.Move(old, file); } catch { }
            if (!File.Exists(file)) { FirstLayout(); return; }
            foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
            {
                int i = line.IndexOf('=');
                if (i > 0) map[line.Substring(0, i)] = line.Substring(i + 1);
            }
            // Antes a opcao do processador valia tambem para a memoria
            if (map.ContainsKey("ver.cpu") && !map.ContainsKey("ver.ram")) map["ver.ram"] = map["ver.cpu"];
            // Quem ja usava e nunca mexeu na ordem fica com a de antes; "Voltar a ordem padrao" passa a usar a nova
            if (!map.ContainsKey("disposicao"))
            {
                string o; if (!map.TryGetValue("ordem", out o) || o.Length == 0) map["ordem"] = "cpu,gpu,ram,rede,bateria,brilho,vol,som,mic,entrada,relogio";
                map["disposicao"] = "1";
            }
        }

        // Instalacao nova (nenhuma configuracao ainda): a disposicao escolhida pelo autor. A ordem vem de Bar.DefaultOrder
        static void FirstLayout()
        {
            foreach (string kv in "disposicao=1 modo=ultra modo.volta=ultra anexada=1 anexada.esq=-1 anexada.dist=6 ver.mic=0 ver.mouse=0".Split(' '))
            {
                int i = kv.IndexOf('='); map[kv.Substring(0, i)] = kv.Substring(i + 1);
            }
        }

        static bool CanWrite(string dir)
        {
            try
            {
                string t = Path.Combine(dir, ".w" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(t, ""); File.Delete(t); return true;
            }
            catch { return false; }
        }

        static void Save()
        {
            try { File.WriteAllLines(file, map.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value).ToArray(), Encoding.UTF8); }
            catch (Exception ex) { App.Log(ex); }
        }

        public static string Get(string k, string d) { string v; return map.TryGetValue(k, out v) ? v : d; }
        public static int Int(string k, int d) { int v; return int.TryParse(Get(k, ""), out v) ? v : d; }
        public static bool Bool(string k, bool d) { return Int(k, d ? 1 : 0) != 0; }
        public static void Set(string k, string v) { map[k] = v; Save(); }
        public static void Set(string k, int v) { Set(k, v.ToString()); }
        public static void Set(string k, bool v) { Set(k, v ? "1" : "0"); }

        // O id do dispositivo de audio nao contem "="
        // Quanto cada giro da rodinha (ou atalho) muda o volume e o brilho, em %
        public const int StepMax = 50;
        public static int Step { get { return Math.Max(1, Math.Min(StepMax, Int("passo", 5))); } }

        public static bool DeviceHidden(string id) { return Bool("esconder." + id, false); }
        public static void HideDevice(string id, bool hide) { Set("esconder." + id, hide); }

        public static string InputName(int code)
        {
            string s = Get("entrada.nome." + code, "");
            return s.Length > 0 ? s : DefaultInputName(code);
        }

        public static string DefaultInputName(int c)
        {
            switch (c)
            {
                case 1: return "VGA 1"; case 2: return "VGA 2"; case 3: return "DVI 1"; case 4: return "DVI 2";
                case 0x0F: return "DisplayPort 1"; case 0x10: return "DisplayPort 2";
                case 0x11: return "HDMI 1"; case 0x12: return "HDMI 2"; case 0x1B: return "USB-C";
            }
            return Lang.T("Entrada ", "Input ") + c;
        }
    }
}
