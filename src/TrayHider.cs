using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace Deckline
{
    // Esconde icones da bandeja do Windows 11 (relogio, setinha, volume, rede, microfone).
    // A DecklineTap.dll entra na barra de tarefas pela ferramenta oficial de inspecao de XAML e deixa
    // invisiveis os elementos pedidos. Fechar o Deckline (ou desligar tudo) mostra os icones de novo.
    static class TrayHider
    {
        // Nome com versao: a pecinha anterior pode continuar presa no Explorer
        [DllImport("DecklineTap7.dll")] static extern int Inject(uint ownerPid);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string path);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, ref CopyData l, uint flags, uint ms, out IntPtr result);
        [StructLayout(LayoutKind.Sequential)] struct CopyData { public IntPtr Id; public int Size; public IntPtr Data; }

        // Item das configuracoes -> nomes dos elementos dentro da barra de tarefas
        public static readonly string[][] Items = {
            new[] { "relogio", "Relógio e data", "Clock and date" },
            new[] { "seta", "Setinha dos ícones ocultos", "Hidden icons arrow" },
            new[] { "volume", "Volume", "Volume" },
            new[] { "rede", "Rede (Wi-Fi ou cabo)", "Network (Wi-Fi or cable)" },
            new[] { "microfone", "Aviso de microfone em uso", "Microphone in use indicator" },
        };
        static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]> {
            // Regras da pecinha (testadas no Windows 11 25H2): nome igual; A>B@n = n-esimo B dentro de A; A>B = todo B dentro de A
            { "relogio", new[] { "NotificationCenterButton" } },
            { "seta", new[] { "SystemTray.ChevronIconView" } },
            { "rede", new[] { "ControlCenterButton>SystemTrayIcon@0" } },
            { "volume", new[] { "ControlCenterButton>SystemTrayIcon@1" } },
            { "microfone", new[] { "MainStack>SystemTrayIcon" } },
        };

        static IntPtr Tap() { return FindWindowEx(new IntPtr(-3), IntPtr.Zero, "DecklineTap.7", null); }

        // Espaco (em unidades da tela) que o Windows deixa livre a direita da bandeja, para o Deckline encostado ali
        static int space;

        // Largura do botao "mostrar a area de trabalho" no canto: o Deckline encosta logo antes dele
        public static int CornerWidth;

        // Pede o espaco; devolve se a pecinha esta na barra (sem ela, o Deckline volta a ficar antes da bandeja)
        public static bool SetSpace(int units)
        {
            if (units != space || (units > 0 && Tap() == IntPtr.Zero)) { space = units; Apply(); }
            return units == 0 || Tap() != IntPtr.Zero;
        }

        // A barra de tarefas em XAML so existe no Windows 11. Se a pecinha nao entrar, espera um minuto para tentar de novo
        static readonly bool Win11 = Environment.OSVersion.Version.Build >= 22000;

        // A pecinha vem dentro do Deckline.exe: se faltar ao lado dele (portatil, atualizacao antiga), ele mesmo coloca.
        // Se a pasta nao deixar gravar, usa %LOCALAPPDATA%\Deckline. Carregada aqui, o Inject acha ela pelo nome.
        static bool loaded;
        static bool Load()
        {
            if (loaded) return true;
            const string name = "DecklineTap7.dll";
            string here = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
            string local = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Deckline", name);
            foreach (string path in new[] { here, local })
            {
                try
                {
                    if (!System.IO.File.Exists(path))
                        using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                        {
                            if (s == null) { App.Log("bandeja: a pecinha nao veio dentro do Deckline"); return false; }
                            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                            using (var o = System.IO.File.Create(path)) s.CopyTo(o);
                        }
                    if (LoadLibrary(path) != IntPtr.Zero) { loaded = true; return true; }
                }
                catch (Exception ex) { App.Log(ex); }
            }
            return false;
        }
        static int retryAt; static bool failed;

        // O Explorer reiniciou: a pecinha foi junto, pode tentar de novo na hora
        public static void Restart() { failed = false; Apply(); }

        public static void Apply()
        {
            if (!Win11) return;
            var want = new List<string>();
            foreach (string[] it in Items) if (Config.Bool("bandeja." + it[0], false)) want.AddRange(Names[it[0]]);
            IntPtr w = Tap();
            if (want.Count == 0 && space == 0 && w == IntPtr.Zero) return;   // nada pedido: nem entra na barra de tarefas
            if (w == IntPtr.Zero)
            {
                if (failed && unchecked(Environment.TickCount - retryAt) < 0) return;
                failed = true; retryAt = unchecked(Environment.TickCount + 60000);
                try
                {
                    if (!Load()) return;
                    int hr = Inject((uint)Process.GetCurrentProcess().Id);
                    if (hr < 0) { App.Log("bandeja: a pecinha nao entrou (0x" + hr.ToString("X8") + ")"); return; }
                }
                catch (Exception ex) { App.Log(ex); return; }
                w = Tap(); if (w == IntPtr.Zero) return;
                failed = false;
            }
            Send(w, "dono:" + Process.GetCurrentProcess().Id);
            Send(w, "esconder:" + string.Join("|", want.Distinct()));
            CornerWidth = Math.Max(0, (int)Send(w, "margem:" + space) - 1);
        }

        public static void ShowAll() { IntPtr w = Tap(); if (w != IntPtr.Zero) { Send(w, "esconder:"); Send(w, "margem:0"); } }

        static long Send(IntPtr w, string s)
        {
            IntPtr p = Marshal.StringToHGlobalUni(s + "\0");
            try { var c = new CopyData { Size = (s.Length + 1) * 2, Data = p }; IntPtr r; SendMessageTimeout(w, 0x4A, IntPtr.Zero, ref c, 2, 3000, out r); return r.ToInt64(); }
            finally { Marshal.FreeHGlobal(p); }
        }
    }
}
