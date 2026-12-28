using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Deckline
{
    // Versao nova: pergunta ao GitHub uma vez por dia (se ligado) e atualiza com um clique.
    // Instalado: baixa o instalador novo e ele troca tudo em silencio. Portatil: troca o proprio arquivo.
    // So baixa do repositorio oficial e confere o arquivo pelo resumo SHA-256 que o GitHub publica junto.
    static class Updater
    {
        const string Api = "https://api.github.com/repos/arturfeelix/deckline/releases/latest";
        const string Allowed = "https://github.com/arturfeelix/deckline/releases/download/";

        public static readonly Version Current = typeof(Updater).Assembly.GetName().Version;
        public static string CurrentText { get { return Current.ToString(3); } }
        public static string Latest, Page;                  // Latest fica null enquanto nao houver versao nova
        static string setupUrl, setupHash, zipUrl, zipHash;
        public static string Status = "";                   // o que as configuracoes mostram embaixo do botao
        public static volatile bool Busy;
        public static Action Changed = delegate { };        // sempre chamado na thread da interface
        public static Action<Action> Post = delegate(Action a) { a(); };
        public static Action Quit = delegate { };

        public static bool On { get { return Config.Bool("atualizar.verificar", true); } }

        static string Exe { get { return Process.GetCurrentProcess().MainModule.FileName; } }
        static string Temp { get { return Path.Combine(Path.GetTempPath(), "Deckline-atualizacao"); } }

        // Instalado pelo instalador: na pasta dele, com o desinstalador ao lado
        public static bool Installed
        {
            get
            {
                string dir = Path.GetDirectoryName(Exe);
                string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Deckline");
                return string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), Path.GetFullPath(home).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                    && File.Exists(Path.Combine(dir, "Desinstalar.exe"));
            }
        }

        // Logo depois de abrir: apaga o que sobrou da troca e avisa que deu certo
        public static string AfterUpdate()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                for (int i = 0; i < 20; i++)
                {
                    try
                    {
                        string old = Exe + ".old"; if (File.Exists(old)) File.Delete(old);
                        if (Directory.Exists(Temp)) Directory.Delete(Temp, true);
                        return;
                    }
                    catch (Exception) { Thread.Sleep(1000); }       // a versao antiga ainda esta fechando
                }
            });
            string from = Config.Get("atualizar.de", "");
            if (from.Length == 0) return null;
            Config.Set("atualizar.de", "");
            return from != CurrentText ? Lang.T("O Deckline foi atualizado para a versão ", "Deckline was updated to version ") + CurrentText + "." : null;
        }

        // Chamado de hora em hora (e logo depois de abrir): so pergunta ao GitHub se ja passou um dia
        public static void Maybe()
        {
            if (!On || Busy) return;
            long last; long.TryParse(Config.Get("atualizar.ultima", "0"), out last);
            if (Math.Abs(DateTime.UtcNow.Ticks - last) < TimeSpan.TicksPerDay) return;
            Check(false);
        }

        public static void Check(bool manual)
        {
            if (Busy) return;
            Busy = true;
            if (manual) Status = Lang.T("Procurando...", "Checking...");
            Changed();
            var t = new Thread(delegate()
            {
                string status = "", err = null;
                try
                {
                    Read();
                    status = Latest != null ? "" : Lang.T("Você está com a versão mais recente.", "You have the latest version.");
                }
                catch (Exception ex) { err = ex.Message; status = manual ? Lang.T("Não foi possível procurar atualizações. Verifique a conexão e tente novamente.", "Could not check right now. Check your internet connection and try again.") : ""; }
                Post(delegate
                {
                    Busy = false; Status = status;
                    if (err == null) Config.Set("atualizar.ultima", DateTime.UtcNow.Ticks.ToString());
                    Changed();
                });
            });
            t.IsBackground = true; t.Name = "Atualizacao"; t.Start();
        }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var w = new WebClient { Encoding = Encoding.UTF8 };
            w.Headers[HttpRequestHeader.UserAgent] = "Deckline";
            return w;
        }

        static void Read()
        {
            string json;
            using (WebClient w = Client()) { w.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json"; json = w.DownloadString(Api); }
            var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
            string tag = Str(d, "tag_name").TrimStart('v', 'V'); Version v;
            if (!Version.TryParse(tag, out v)) { Latest = null; return; }
            v = new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
            if (v <= Current) { Latest = null; return; }
            string su = null, sh = null, zu = null, zh = null;
            object[] assets = d.ContainsKey("assets") ? d["assets"] as object[] : null;
            foreach (object o in assets ?? new object[0])
            {
                var a = o as Dictionary<string, object>; if (a == null) continue;
                string name = Str(a, "name"), url = Str(a, "browser_download_url"), dg = Str(a, "digest");
                string hash = dg.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? dg.Substring(7).ToLowerInvariant() : null;
                if (name.EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase)) { su = url; sh = hash; }
                else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) { zu = url; zh = hash; }
            }
            setupUrl = su; setupHash = sh; zipUrl = zu; zipHash = zh;
            Page = Str(d, "html_url");
            if (!Page.StartsWith("https://github.com/arturfeelix/deckline/", StringComparison.OrdinalIgnoreCase)) Page = "https://github.com/arturfeelix/deckline/releases/latest";
            Latest = v.ToString(3);
        }

        static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o is string ? (string)o : ""; }

        public static void OpenPage()
        {
            try { Process.Start(new ProcessStartInfo(Page ?? "https://github.com/arturfeelix/deckline/releases/latest") { UseShellExecute = true }); } catch (Exception ex) { App.Log(ex); }
        }

        // O botao Atualizar: baixa, confere e troca. Qualquer problema deixa a versao atual como esta
        public static void Install()
        {
            if (Busy || Latest == null) return;
            Busy = true; Status = Lang.T("Baixando a versão ", "Downloading version ") + Latest + "..."; Changed();
            bool installed = Installed;
            string url = installed ? setupUrl : zipUrl, hash = installed ? setupHash : zipHash;
            var t = new Thread(delegate()
            {
                string status = null, ready = null; bool page = false;
                try
                {
                    if (url == null || hash == null || !url.StartsWith(Allowed, StringComparison.OrdinalIgnoreCase))
                    {
                        page = true;
                        status = Lang.T("Esta versão precisa ser baixada pela página. Ela foi aberta no navegador.", "This version has to be downloaded from its page. It was opened in your browser.");
                    }
                    else
                    {
                        if (Directory.Exists(Temp)) Directory.Delete(Temp, true);
                        Directory.CreateDirectory(Temp);
                        string file = Path.Combine(Temp, installed ? "Deckline-Setup.exe" : "Deckline.zip");
                        using (WebClient w = Client()) w.DownloadFile(url, file);
                        if (Sha256(file) != hash)
                        {
                            File.Delete(file);
                            status = Lang.T("O arquivo baixado não confere com o publicado. Nada foi trocado.", "The downloaded file does not match the published one. Nothing was changed.");
                        }
                        else
                        {
                            ready = file;
                        }
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    page = true;
                    status = Lang.T("O Windows não permitiu substituir o arquivo nesta pasta. A página da nova versão foi aberta no navegador.", "Windows did not allow replacing the file in this folder. The new version's page was opened in your browser.");
                }
                catch (Exception ex)
                {
                    App.Log(ex);
                    status = Lang.T("Não foi possível baixar a atualização. Verifique a conexão e tente novamente.", "Could not download right now. Check your internet connection and try again.");
                }
                Post(delegate
                {
                    Busy = false;
                    if (page) OpenPage();
                    if (ready != null)
                    {
                        // Grava antes de trocar: o instalador fecha o Deckline assim que comeca
                        Config.Set("atualizar.de", CurrentText);
                        try
                        {
                            if (installed) Process.Start(new ProcessStartInfo(ready, "/atualizar") { UseShellExecute = false, WorkingDirectory = Temp });
                            else Swap(ready);
                            Quit(); return;
                        }
                        catch (UnauthorizedAccessException)
                        {
                            OpenPage(); status = Lang.T("O Windows não permitiu substituir o arquivo nesta pasta. A página da nova versão foi aberta no navegador.", "Windows did not allow replacing the file in this folder. The new version's page was opened in your browser.");
                        }
                        catch (Exception ex) { App.Log(ex); status = Lang.T("Não foi possível atualizar. Nada foi alterado.", "Could not replace the version right now. Nothing was changed."); }
                        Config.Set("atualizar.de", "");
                    }
                    Status = status ?? ""; Changed();
                });
            });
            t.IsBackground = true; t.Name = "Atualizacao"; t.Start();
        }

        static string Sha256(string file)
        {
            using (var s = File.OpenRead(file)) using (var h = SHA256.Create())
                return string.Concat(h.ComputeHash(s).Select(b => b.ToString("x2")));
        }

        // Portatil: o arquivo aberto nao pode ser apagado, mas pode mudar de nome. A versao nova abre e apaga a antiga
        static void Swap(string zip)
        {
            string exe = Exe, dir = Path.GetDirectoryName(exe), fresh = Path.Combine(Temp, "novo");
            Directory.CreateDirectory(fresh);
            using (ZipArchive z = ZipFile.OpenRead(zip))
            {
                ZipArchiveEntry e = z.Entries.FirstOrDefault(x => x.Name.Equals("Deckline.exe", StringComparison.OrdinalIgnoreCase));
                if (e == null) throw new InvalidDataException("Deckline.exe nao esta no zip");
                e.ExtractToFile(Path.Combine(fresh, "Deckline.exe"), true);
                ZipArchiveEntry c = z.Entries.FirstOrDefault(x => x.Name.Equals("Deckline.exe.config", StringComparison.OrdinalIgnoreCase));
                if (c != null) c.ExtractToFile(Path.Combine(fresh, "Deckline.exe.config"), true);
                foreach (ZipArchiveEntry t in z.Entries.Where(x => x.Name.StartsWith("DecklineTap", StringComparison.OrdinalIgnoreCase) && x.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                {
                    string target = Path.Combine(dir, t.Name);
                    try { t.ExtractToFile(target, true); } catch (Exception) { if (!File.Exists(target)) throw; }
                }
            }
            string old = exe + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try
            {
                File.Copy(Path.Combine(fresh, "Deckline.exe"), exe, true);
                if (File.Exists(Path.Combine(fresh, "Deckline.exe.config"))) File.Copy(Path.Combine(fresh, "Deckline.exe.config"), exe + ".config", true);
            }
            catch { if (File.Exists(exe)) File.Delete(exe); File.Move(old, exe); throw; }
            Process.Start(new ProcessStartInfo(exe, "/atualizado") { UseShellExecute = false, WorkingDirectory = dir });
        }
    }
}
