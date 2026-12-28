using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.Win32;

namespace Deckline
{
    // Menu do botao direito completo no Windows 11, sem o "Mostrar mais opcoes".
    // E um ajuste do proprio Windows, so para este usuario: com esta chave vazia ele nao acha o menu novo e usa o completo.
    // O Explorador le isso ao abrir, entao precisa reiniciar ele. Desligar apaga a chave e volta ao padrao.
    static class ContextMenus
    {
        const string Key = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        const string Mark = "Deckline";      // marca que foi o Deckline que ligou: o desinstalador so desfaz se achar

        public static bool Available { get { return Environment.OSVersion.Version.Build >= 22000; } }

        // Mudou e o Explorador ainda nao foi reiniciado
        public static bool Pending { get; private set; }

        public static bool Full
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + @"\InprocServer32"))
                    return k != null && (k.GetValue("") as string) == "";
            }
            set
            {
                if (value == Full) return;
                if (value)
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(Mark, 1);
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key + @"\InprocServer32")) k.SetValue("", "");
                }
                else Registry.CurrentUser.DeleteSubKeyTree(Key, false);
                Pending = !Pending;           // ligar e desligar em seguida nao muda nada
            }
        }

        // Fecha o Explorador desta sessao; o Windows abre outro sozinho. Se nao abrir em alguns segundos, abre aqui.
        public static void RestartExplorer()
        {
            Pending = false; ShortcutArrows.Applied();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int session; using (Process me = Process.GetCurrentProcess()) session = me.SessionId;
                    foreach (Process p in Process.GetProcessesByName("explorer"))
                        using (p) try { if (p.SessionId == session) { p.Kill(); p.WaitForExit(3000); } } catch (Exception ex) { App.Log(ex); }
                    for (int i = 0; i < 16; i++) { Thread.Sleep(500); if (Native.FindWindow("Shell_TrayWnd", null) != IntPtr.Zero) return; }
                    Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
                }
                catch (Exception ex) { App.Log(ex); }
            });
        }
    }
}
