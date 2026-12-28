// Instalador do Deckline. Leva o programa dentro de si e instala so para o usuario atual:
// nao pede administrador, nao precisa de nada instalado alem do proprio Windows.
// Setup.exe              instala (ou atualiza)
// Setup.exe /desinstalar remove tudo (e o que o "Adicionar ou remover programas" chama)
using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Deckline Setup")]
[assembly: AssemblyProduct("Deckline")]
[assembly: AssemblyVersion("1.0.0.0")]

static class Setup
{
    const string Name = "Deckline";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Deckline";
    static readonly bool Pt = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt";
    static string T(string pt, string en) { return Pt ? pt : en; }

    static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name); } }
    static string Exe { get { return Path.Combine(Folder, Name + ".exe"); } }
    static string StartMenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk"); } }
    static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Name + ".lnk"); } }
    static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool quiet = args.Any(a => a.Equals("/silencioso", StringComparison.OrdinalIgnoreCase) || a.Equals("/quiet", StringComparison.OrdinalIgnoreCase));
        try
        {
            if (args.Any(a => a.Equals("/desinstalar", StringComparison.OrdinalIgnoreCase) || a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)))
                return Uninstall(quiet);
            // /atualizar: o que o botao Atualizar do Deckline chama. Em silencio, sem recriar o atalho que a pessoa apagou
            if (args.Any(a => a.Equals("/atualizar", StringComparison.OrdinalIgnoreCase) || a.Equals("/update", StringComparison.OrdinalIgnoreCase)))
                return Install(true, true);
            return Install(quiet, false);
        }
        catch (Exception ex)
        {
            if (!quiet) MessageBox.Show(T("Algo deu errado:\n\n", "Something went wrong:\n\n") + ex.Message, Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    // ---------- Instalar ----------

    static int Install(bool quiet, bool update)
    {
        bool desktop = !update || File.Exists(DesktopLink), run = true;
        if (!quiet && !Ask(ref desktop, ref run)) return 2;

        StopRunning();
        Directory.CreateDirectory(Folder);
        Extract("Deckline.exe", Exe);
        Extract("Deckline.exe.config", Exe + ".config");
        // A pecinha da bandeja fica presa no Explorer ate reiniciar o PC: o nome muda a cada versao dela,
        // entao se ja existe uma com o mesmo nome e e a mesma, e as antigas saem quando der
        foreach (string r in Assembly.GetExecutingAssembly().GetManifestResourceNames())
        {
            if (!r.StartsWith("DecklineTap", StringComparison.OrdinalIgnoreCase)) continue;
            string target = Path.Combine(Folder, r);
            try { Extract(r, target); } catch (Exception) { if (!File.Exists(target)) throw; }
            foreach (string old in Directory.GetFiles(Folder, "DecklineTap*.dll"))
                if (!string.Equals(Path.GetFileName(old), r, StringComparison.OrdinalIgnoreCase)) try { File.Delete(old); } catch { }
        }
        // O proprio instalador fica na pasta: e ele que desinstala depois
        string uninstaller = Path.Combine(Folder, "Desinstalar.exe");
        string self = Assembly.GetExecutingAssembly().Location;
        if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(uninstaller), StringComparison.OrdinalIgnoreCase)) File.Copy(self, uninstaller, true);

        Shortcut(StartMenuLink, Exe);
        if (desktop) Shortcut(DesktopLink, Exe); else if (File.Exists(DesktopLink)) File.Delete(DesktopLink);

        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", Name);
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", Name);
            k.SetValue("DisplayIcon", Exe + ",0");
            k.SetValue("InstallLocation", Folder);
            k.SetValue("UninstallString", "\"" + uninstaller + "\" /desinstalar");
            k.SetValue("QuietUninstallString", "\"" + uninstaller + "\" /desinstalar /silencioso");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
        }

        if (run) Process.Start(new ProcessStartInfo(Exe) { WorkingDirectory = Folder, UseShellExecute = true });
        if (!quiet && !run) MessageBox.Show(T("O Deckline foi instalado. Ele está no menu Iniciar.", "Deckline is installed. You can find it in the Start menu."), Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return 0;
    }

    static bool Ask(ref bool desktop, ref bool run)
    {
        var f = new Form
        {
            Text = T("Instalar o Deckline ", "Install Deckline ") + Version, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterScreen, AutoScaleMode = AutoScaleMode.Dpi, ClientSize = new Size(440, 210), Font = SystemFonts.MessageBoxFont,
            Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)
        };
        var about = new Label
        {
            Text = T("Uma barra leve com o desempenho do PC, bateria dos controles e fones, volume, brilho e entrada do monitor.\n\nSerá instalado só para você, em:\n",
                     "A light bar with PC performance, controller and headset battery, volume, brightness and monitor input.\n\nIt will be installed just for you, in:\n") + Folder,
            Location = new Point(16, 14), Size = new Size(408, 96)
        };
        var d = new CheckBox { Text = T("Criar atalho na área de trabalho", "Create a desktop shortcut"), Checked = true, Location = new Point(16, 114), AutoSize = true };
        var r = new CheckBox { Text = T("Abrir o Deckline ao terminar", "Open Deckline when done"), Checked = true, Location = new Point(16, 140), AutoSize = true };
        var ok = new Button { Text = T("Instalar", "Install"), DialogResult = DialogResult.OK, Location = new Point(244, 172), Size = new Size(88, 28) };
        var cancel = new Button { Text = T("Cancelar", "Cancel"), DialogResult = DialogResult.Cancel, Location = new Point(338, 172), Size = new Size(88, 28) };
        f.Controls.AddRange(new Control[] { about, d, r, ok, cancel });
        f.AcceptButton = ok; f.CancelButton = cancel;
        if (f.ShowDialog() != DialogResult.OK) return false;
        desktop = d.Checked; run = r.Checked;
        return true;
    }

    static void Extract(string resource, string target)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        {
            if (s == null) throw new InvalidOperationException(T("O instalador está incompleto: falta ", "The installer is incomplete: missing ") + resource);
            using (FileStream o = File.Create(target)) s.CopyTo(o);
        }
    }

    // Atalho pelo objeto do proprio Windows (WScript.Shell)
    static void Shortcut(string link, string target)
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(t);
        object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
        Type lt = lnk.GetType();
        lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
        lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Path.GetDirectoryName(target) });
        lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { target + ",0" });
        lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { Name });
        lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
    }

    // Fecha so o Deckline desta pasta, para poder trocar o arquivo
    static void StopRunning()
    {
        foreach (Process p in Process.GetProcessesByName(Name))
        {
            try
            {
                string path = p.MainModule.FileName;
                if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase)) continue;
                p.Kill(); p.WaitForExit(5000);
            }
            catch { }
        }
    }

    // ---------- Desinstalar ----------

    static int Uninstall(bool quiet)
    {
        if (!quiet && MessageBox.Show(T("Remover o Deckline e as configurações dele deste PC?", "Remove Deckline and its settings from this PC?"), Name,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 2;

        StopRunning();
        // Abrir junto com o Windows: a tarefa agendada e a reserva na chave Run
        string task = Name + " - " + Regex.Replace(Environment.UserName, @"[\\/:*?""<>|]", "_");
        // So apaga o que aponta para esta pasta: uma copia portatil em outro lugar continua abrindo com o Windows
        try
        {
            string xml = Schtasks("/query /xml /tn \"" + task + "\"");
            if (xml != null && xml.IndexOf(Folder, StringComparison.OrdinalIgnoreCase) >= 0) Schtasks("/delete /f /tn \"" + task + "\"");
        }
        catch { }
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
        {
            string run = k == null ? null : k.GetValue(Name) as string;
            if (run != null && run.IndexOf(Folder, StringComparison.OrdinalIgnoreCase) >= 0) k.DeleteValue(Name, false);
        }

        // Menu completo do botao direito: volta ao padrao do Windows, se foi o Deckline que ligou
        const string menu = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        bool ours; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(menu)) ours = k != null && k.GetValue(Name) != null;
        if (ours) Registry.CurrentUser.DeleteSubKeyTree(menu, false);

        // Setinha dos atalhos: volta, se foi o Deckline que tirou. Pede administrador, entao nao no modo silencioso
        try
        {
            bool arrows; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Deckline")) arrows = k != null && k.GetValue("SemSetinha") != null;
            if (arrows && !quiet)
            {
                var reg = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"), "delete \"HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Shell Icons\" /v 29 /f /reg:64")
                { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                using (Process p = Process.Start(reg)) if (p != null) p.WaitForExit(10000);
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Deckline", false);
            }
        }
        catch { }

        foreach (string link in new[] { StartMenuLink, DesktopLink })
            if (File.Exists(link) && LinkPointsHere(link)) File.Delete(link);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);

        // A pecinha da bandeja pode estar presa no Explorer: o que sobrar sai no proximo login
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\RunOnce"))
                k.SetValue("Deckline - limpar", "cmd.exe /c if exist \"" + Folder + "\" rmdir /s /q \"" + Folder + "\"");
        }
        catch { }
        // A pasta tem o proprio desinstalador, que esta aberto: apaga depois que ele fechar
        var del = new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"" + Folder + "\"")
        { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() };
        Process.Start(del);
        if (!quiet) MessageBox.Show(T("O Deckline foi removido.", "Deckline has been removed."), Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return 0;
    }

    static string Schtasks(string args)
    {
        var psi = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
        using (Process p = Process.Start(psi))
        {
            string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(10000);
            return p.ExitCode == 0 ? o : null;
        }
    }

    static bool LinkPointsHere(string link)
    {
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
            string target = (string)lnk.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, lnk, null);
            return target.StartsWith(Folder, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
}
