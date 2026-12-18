using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace Deckline
{
    // Abrir junto com o Windows. A lista comum (chave Run) e uma fila: o Windows espera ate 30 s por programa,
    // e o widget chegou a abrir 3 minutos depois do login. Uma tarefa de logon abre na hora e nao pede administrador.
    // A chave Run fica so como reserva, para PCs onde a criacao de tarefas e bloqueada.
    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        static string TaskName { get { return "Deckline - " + Regex.Replace(Environment.UserName, @"[\\/:*?""<>|]", "_"); } }
        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

        public static bool Enabled
        {
            get { return RunEntry || TaskEnabled(); }
            set
            {
                if (value) { if (CreateTask()) RunEntry = false; else RunEntry = true; }
                else { RunEntry = false; Schtasks("/delete /f /tn \"" + TaskName + "\""); }
            }
        }

        // Versoes antigas usavam a chave Run: passa para a tarefa, respeitando quem desligou no Gerenciador de Tarefas
        public static void Migrate()
        {
            try
            {
                if (!RunEntry) return;
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedKey))
                {
                    var state = k == null ? null : k.GetValue("Deckline") as byte[];
                    if (state != null && state.Length > 0 && (state[0] & 1) != 0) return;
                }
                if (CreateTask()) { RunEntry = false; App.Log("inicio: passou da fila do Windows para o Agendador de Tarefas"); }
            }
            catch (Exception ex) { App.Log(ex); }
        }

        static bool RunEntry
        {
            get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Deckline") != null; }
            set
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue("Deckline", "\"" + Exe + "\""); else k.DeleteValue("Deckline", false);
            }
        }

        static bool TaskEnabled()
        {
            string xml = Schtasks("/query /xml /tn \"" + TaskName + "\"");
            return xml != null && !Regex.IsMatch(xml, @"<Settings>[\s\S]*<Enabled>false</Enabled>[\s\S]*</Settings>");
        }

        static bool CreateTask()
        {
            string sid = WindowsIdentity.GetCurrent().User.Value;
            // Priority 4 = normal (o padrao das tarefas e abaixo do normal)
            string xml = @"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>Abre o Deckline ao entrar no Windows.</Description></RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + sid + @"</UserId></LogonTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>" + sid + @"</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>4</Priority>
    <RestartOnFailure><Interval>PT1M</Interval><Count>3</Count></RestartOnFailure>
  </Settings>
  <Actions Context=""Author""><Exec><Command>" + SecurityElement.Escape("\"" + Exe + "\"") + @"</Command><WorkingDirectory>" + SecurityElement.Escape(Path.GetDirectoryName(Exe)) + @"</WorkingDirectory></Exec></Actions>
</Task>";
            string f = Path.Combine(Path.GetTempPath(), "Deckline-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(f, xml, Encoding.Unicode);
                return Schtasks("/create /f /tn \"" + TaskName + "\" /xml \"" + f + "\"") != null;
            }
            finally { File.Delete(f); }
        }

        // Devolve a saida do comando, ou null se falhou
        static string Schtasks(string args)
        {
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process p = Process.Start(i))
            {
                p.ErrorDataReceived += delegate { };
                p.BeginErrorReadLine();
                string o = p.StandardOutput.ReadToEnd(); p.WaitForExit();
                return p.ExitCode == 0 ? o : null;
            }
        }
    }
}
