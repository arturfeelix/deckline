using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace Deckline
{
    // Setinha no canto dos atalhos. O Windows deixa trocar essa imagem: aponta para uma vazia que ja vem nele, sem arquivo extra.
    // Vale para o PC todo (por usuario o Windows ignora), entao mudar pede a permissao de administrador.
    // Os atalhos em si nao mudam. O Explorador le isso ao abrir, entao precisa reiniciar ele.
    static class ShortcutArrows
    {
        const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons", Value = "29";
        const string Mark = @"Software\Deckline", MarkName = "SemSetinha";      // foi o Deckline que tirou: o desinstalador so desfaz se achar

        static string Blank { get { return Path.Combine(Environment.SystemDirectory, "shell32.dll") + ",-50"; } }

        // Mudou e o Explorador ainda nao foi reiniciado
        public static bool Pending { get; private set; }
        public static bool Busy { get; private set; }
        public static void Applied() { Pending = false; }

        public static bool Hidden
        {
            get
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Key))
                { string v = k == null ? null : k.GetValue(Value) as string; return !string.IsNullOrEmpty(v); }
            }
        }

        // O pedido de permissao pode demorar: roda fora da janela, para a barra nao travar. "done" e chamado em segundo plano
        public static void Set(bool hide, Action done)
        {
            if (Busy) return;
            Busy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    bool before = Hidden;
                    if (before != hide)
                    {
                        string args = hide ? "add \"HKLM\\" + Key + "\" /v " + Value + " /t REG_SZ /d \"" + Blank + "\" /f /reg:64" : "delete \"HKLM\\" + Key + "\" /v " + Value + " /f /reg:64";
                        var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"), args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                        using (Process p = Process.Start(i)) if (p != null) p.WaitForExit();
                        if (Hidden == hide)
                        {
                            Pending = !Pending;           // ligar e desligar em seguida nao muda nada
                            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Mark)) if (hide) k.SetValue(MarkName, 1); else k.DeleteValue(MarkName, false);
                        }
                    }
                }
                catch (System.ComponentModel.Win32Exception ex) { if (ex.NativeErrorCode != 1223) App.Log(ex); }      // 1223 = a pessoa disse nao
                catch (Exception ex) { App.Log(ex); }
                Busy = false; done();
            });
        }
    }
}
