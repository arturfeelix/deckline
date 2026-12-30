using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: AssemblyTitle("Deckline")]
[assembly: AssemblyProduct("Deckline")]
[assembly: AssemblyVersion("1.7.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Deckline
{
    public class App : Application
    {
        public AudioManager Audio; public DisplayManager Displays; public BatteryMonitor Battery; public readonly SysStats Stats = new SysStats(); public readonly GpuStats Gpu = new GpuStats(); public readonly Temps Temps = new Temps();
        public readonly HashSet<string> FailedHotkeys = new HashSet<string>();
        VolumeTip volumeTip;
        HwndSource host; Bar bar; Flyout panel; SettingsWindow settings; DispatcherTimer timer;
        uint taskbarCreated; int panelClosedAt; string panelClosedKind; int refreshDisplaysIn, trayHiderIn;
        static uint showMsg;
        bool trayOk, ignoreTrayUp; int audioRetries = 60; DispatcherTimer trayClick;

        public static readonly Dictionary<string, string[]> HotkeyNames = new Dictionary<string, string[]>
        {
            { "entrada", new[] { "Mudar a tela para o destino da barra", "Switch the screen to the bar's destination" } },
            { "som.proximo", new[] { "Próximo dispositivo de som", "Next sound device" } },
            { "som.anterior", new[] { "Dispositivo de som anterior", "Previous sound device" } },
            { "vol.mais", new[] { "Aumentar o volume", "Volume up" } },
            { "vol.menos", new[] { "Diminuir o volume", "Volume down" } },
            { "mudo", new[] { "Ligar/desligar o som", "Mute/unmute" } },
            { "brilho.mais", new[] { "Aumentar o brilho", "Brightness up" } },
            { "brilho.menos", new[] { "Diminuir o brilho", "Brightness down" } },
            { "entrada.voltar", null },     // aparece junto da opcao "protecao", e so vale com ela desligada
            { "barra", new[] { "Mostrar/ocultar a barra", "Show/hide the bar" } },
            // Um atalho direto por entrada; a janela so mostra as que o monitor tem
            { "entrada.ir.1", null }, { "entrada.ir.2", null }, { "entrada.ir.3", null }, { "entrada.ir.4", null },
            { "entrada.ir.15", null }, { "entrada.ir.16", null }, { "entrada.ir.17", null }, { "entrada.ir.18", null }, { "entrada.ir.27", null }
        };

        // Tempo de cada passo da abertura, em ms, para o registro
        static readonly System.Text.StringBuilder steps = new System.Text.StringBuilder(); static int stepAt;
        static void Step(string name) { int t = Environment.TickCount & int.MaxValue; steps.Append(name + "=" + (t - (stepAt == 0 ? mainAt : stepAt)) + " "); stepAt = t; }
        static int mainAt;       // quando o codigo do Deckline comecou a rodar, para o registro da abertura

        [STAThread]
        static int Main(string[] args)
        {
            mainAt = Environment.TickCount & int.MaxValue; Config.Load(); Lang.Load(); Step("config");
            if (args.Length > 0 && args[0].StartsWith("--teste")) return Diag.Run(args);
            showMsg = Native.RegisterWindowMessage("Deckline.Mostrar");
            bool first;
            using (var mx = new Mutex(true, "Deckline.Unico", out first))
            {
                // Logo depois de uma atualizacao a versao antiga ainda esta fechando: espera por ela
                if (!first && args.Length > 0 && args[0] == "/atualizado")
                {
                    try { first = mx.WaitOne(20000); } catch (AbandonedMutexException) { first = true; }
                }
                if (!first) { Native.PostMessage(new IntPtr(0xFFFF), showMsg, IntPtr.Zero, IntPtr.Zero); return 0; }
                // Desenho por software: evita carregar o driver de video (dezenas de MB) para uma janela tao pequena
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Step("wpf");
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Log(e.Exception); e.Handled = true; };
                app.Startup += delegate
                {
                    // Sem interface nao adianta continuar aberto: sai com erro e o Agendador tenta de novo
                    try { app.Begin(); } catch (Exception ex) { Log(ex); Environment.Exit(1); }
                };
                return app.Run();
            }
        }

        void Begin()
        {
            Step("inicio"); Ui.ApplyTheme(); Step("tema");
            var p = new HwndSourceParameters("Deckline.Host") { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW };
            host = new HwndSource(p); host.AddHook(WndProc);
            taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");

            Step("janela"); Audio = new AudioManager(); Step("som"); Displays = new DisplayManager(); Battery = new BatteryMonitor(); Step("monitor+bateria");
            Audio.DevicesChanged += Post(delegate { Audio.Refresh(); AudioUi(); });
            Audio.VolumeChanged += Post(AudioUi);
            Displays.Changed += Post(RefreshDisplayUi);
            Displays.Failed += delegate(string s) { Dispatcher.BeginInvoke(new Action(delegate { Tray.Balloon(host.Handle, s); })); };
            Battery.Changed += Post(delegate { bar.UpdateBattery(); SyncPanel("bateria"); });

            Step("eventos"); Stats.Update(); Step("cpu+rede");
            bar = new Bar(this); Step("barra"); bar.Show(); Step("mostrar");
            // Depois de a barra aparecer na tela
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                int t = Environment.TickCount; Audio.Refresh(); Audio.Listen(); AudioUi();
                t = Environment.TickCount - t; if (t > 1000) Log("inicio: o som respondeu em " + t + " ms");
            }));
            int shown = Environment.TickCount & int.MaxValue;
            Displays.Refresh(); Battery.Start();
            trayOk = AddTray();
            RegisterHotkeys();
            DesktopIcons.Apply();
            TaskbarMouse.Notify = delegate(string s) { Dispatcher.BeginInvoke(new Action(delegate { Tray.Balloon(host.Handle, s); })); };
            TaskbarMouse.VolumeChanged = delegate(int v, Rect icon, RECT tb)
            {
                Dispatcher.BeginInvoke(new Action(delegate { Tip().Say(v, icon, tb); }));
            };
            TaskbarMouse.AreaScrolled = delegate(string what, int n, POINT at, RECT tb)
            {
                Dispatcher.BeginInvoke(new Action(delegate { ScrollArea(what, n, at, tb); }));
            };
            TaskbarMouse.Apply();
            TrayHider.Apply();
            Updater.Post = delegate(Action a) { Dispatcher.BeginInvoke(a); };
            Updater.Quit = Quit;
            Weather.Changed = delegate { bar.UpdateWeather(); SyncPanel("clima"); };
            Updater.Changed = UpdateChanged;
            string updated = Updater.AfterUpdate();
            if (updated != null) Tray.Balloon(host.Handle, updated);
            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += delegate { Tick(); };
            timer.Start();
            trayClick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Native.GetDoubleClickTime()) };
            trayClick.Tick += delegate { trayClick.Stop(); ShowMenu(); };
            int up = Environment.TickCount & int.MaxValue;
            if (up < 600000)
                using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess())
                    Log("inicio: pronto " + up / 1000 + " s depois de ligar o PC (o Windows abriu aos " + (int)(up / 1000.0 - (DateTime.Now - me.StartTime).TotalSeconds) + " s, o programa comecou a rodar aos " + mainAt / 1000 + " s, a barra apareceu aos " + shown / 1000 + " s)");
            Step("resto"); if (up < 600000) Log("inicio: passos em ms: " + steps);
            ThreadPool.QueueUserWorkItem(delegate { Autostart.Migrate(); });
            TrimSoon();      // a abertura carrega bastante coisa que nao volta a ser usada
        }

        // Junta avisos repetidos vindos de outras threads numa unica atualizacao da interface
        Action Post(Action act)
        {
            int queued = 0;
            return delegate
            {
                if (Interlocked.Exchange(ref queued, 1) == 1) return;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { Interlocked.Exchange(ref queued, 0); act(); }));
            };
        }

        // Com o Explorador ocupado, por o icone na bandeja segura o programa por varios segundos: tenta de novo no proximo segundo
        bool AddTray() { IntPtr t = Native.FindWindow("Shell_TrayWnd", null); return t != IntPtr.Zero && Native.Answers(t, 60) && Tray.Add(host.Handle); }

        void Tick()
        {
            if (Displays.Away) return;
            Stats.Update();
            // Rede de seguranca: o que escapar dos enxugamentos de sempre e devolvido a cada 10 minutos
            if (++sinceTrim >= 600) { sinceTrim = 0; TrimSoon(); }
            // Versao nova: a primeira olhada um minuto e meio depois de abrir, depois de hora em hora (o GitHub so e consultado uma vez por dia)
            if (++updateTicks == 90 || updateTicks % 3600 == 0) Updater.Maybe();
            Weather.Tick();
            if (refreshDisplaysIn > 0 && --refreshDisplaysIn == 0) Displays.Refresh();
            if (trayHiderIn > 0 && --trayHiderIn == 0) TrayHider.Restart();
            bar.Tick();
            if (Displays.AnyAway && Environment.TickCount / 1000 % 5 == 0) Displays.RefreshValues();
            // Aberto junto com o Windows, o widget pode chegar antes da barra de tarefas e do servico de som
            if (!trayOk) trayOk = AddTray();
            if (audioRetries > 0 && --audioRetries % 2 == 0)
            {
                if (Audio.Output != null && Audio.Listening) audioRetries = 0;
                else { Audio.Listen(); Audio.Refresh(); AudioUi(); }
            }
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x312) { int i = w.ToInt32(); if (i < HotkeyNames.Count) Do(HotkeyNames.Keys.ElementAt(i)); handled = true; }
            else if (msg == 0x219) Battery.Poke();
            else if (msg == 0x7E) refreshDisplaysIn = 3;                  // espera o monitor assentar
            else if (msg == 0x1A && l != IntPtr.Zero && Marshal.PtrToStringUni(l) == "ImmersiveColorSet") Ui.ApplyTheme();
            else if (msg == Tray.Message)
            {
                int e = l.ToInt32() & 0xFFFF;
                // Duplo: mostra/oculta a barra. Simples: menu, depois de esperar para ver se vem o segundo clique.
                if (e == 0x203) { trayClick.Stop(); ignoreTrayUp = true; ClosePanel(); ToggleBar(); }
                else if (e == 0x202) { if (ignoreTrayUp) ignoreTrayUp = false; else { trayClick.Stop(); trayClick.Start(); } }
                else if (e == 0x205) { trayClick.Stop(); ShowMenu(); }
                else if (e == 0x405 && Updater.Latest != null) OpenSettings();     // clicou no aviso de versao nova
            }
            else if (msg == (int)showMsg) { if (bar.UserHidden) ToggleBar(); }
            else if (msg == (int)taskbarCreated)
            {
                // O Explorer reiniciou: a barra anexada foi destruida junto com a barra de tarefas
                trayOk = AddTray();
                trayHiderIn = 3;          // esconde de novo os icones da bandeja quando a barra nova assentar
                bool hid = bar.UserHidden;
                try { bar.Close(); } catch (InvalidOperationException) { }
                bar = new Bar(this) { UserHidden = hid };
                if (!hid) bar.Show();
            }
            return IntPtr.Zero;
        }

        // ---------- Acoes ----------

        void Do(string a)
        {
            switch (a)
            {
                case "entrada": SwitchToTarget(); break;
                case "entrada.voltar": Displays.ReturnHome(); break;
                case "som.proximo": StepDevice(1); break;
                case "som.anterior": StepDevice(-1); break;
                case "vol.mais": StepVolume(1); break;
                case "vol.menos": StepVolume(-1); break;
                case "mudo": ToggleMute(); break;
                case "brilho.mais": StepBrightness(1); break;
                case "brilho.menos": StepBrightness(-1); break;
                case "barra": ToggleBar(); break;
                default:
                    MonitorInfo m = CurrentMonitor(); int code = int.Parse(a.Substring("entrada.ir.".Length));
                    if (m != null && m.Inputs.Contains(code) && code != m.Input) SwitchInput(m, code);
                    break;
            }
        }

        public void StepVolume(int n)
        {
            AudioDevice d = Audio.Output; if (d == null) return;
            if (n > 0 && d.Muted) d.Muted = false;
            d.Volume = d.Volume + n * Config.Step; AudioUi();
        }
        public void ToggleMicMute() { AudioDevice d = Audio.Mic; if (d != null) { d.Muted = !d.Muted; AudioUi(); } }
        public void ToggleMute() { AudioDevice d = Audio.Output; if (d != null) { d.Muted = !d.Muted; AudioUi(); } }
        void StepDevice(int n)
        {
            List<AudioDevice> l = Audio.Cycle(); if (l.Count < 2) return;
            int i = l.FindIndex(d => d.IsDefault);
            SetOutput(l[((i + n) % l.Count + l.Count) % l.Count]);
        }
        public void SetOutput(AudioDevice d)
        {
            // a lista pode ter sido refeita desde que o item foi mostrado
            AudioDevice x = Audio.Devices.FirstOrDefault(y => y.Id == d.Id);
            if (x != null && !Audio.SetDefault(x)) Tray.Balloon(host.Handle, Lang.T("O Windows não permitiu trocar para ", "Windows did not allow switching to ") + x.Name + ".");
            AudioUi();
            if (settings != null) settings.Build();      // a marca "em uso" muda de lugar
        }
        void AudioUi() { bar.UpdateAudio(); SyncPanel("audio"); }

        public MonitorInfo CurrentMonitor()
        {
            RECT r = new RECT(); if (bar != null && bar.Handle != IntPtr.Zero) Native.GetWindowRect(bar.Handle, out r);
            return Displays.At(new POINT { X = (r.L + r.R) / 2, Y = (r.T + r.B) / 2 });
        }
        VolumeTip Tip()
        {
            if (volumeTip == null) { volumeTip = new VolumeTip(); volumeTip.Gone = TrimSoon; }
            return volumeTip;
        }

        // Scroll numa parte da barra de tarefas: volume geral ou brilho do monitor daquela barra, com o aviso em cima
        public void ScrollArea(string what, int n, POINT at, RECT tb)
        {
            if (what == "vol")
            {
                AudioDevice d = Audio.Output; if (d == null) return;
                StepVolume(n);
                Tip().Level(d.Volume, Ui.VolumeGlyph(d.Volume, d.Muted), at, tb);
            }
            else if (what == "brilho")
            {
                MonitorInfo m = Displays.At(at); if (m == null || !m.HasBrightness || m.Brightness < 0) return;
                SetBrightness(m, m.Brightness + n * Config.Step);
                Tip().Level(m.Brightness, "\uE706", at, tb);
            }
        }

        public void StepBrightness(int n) { MonitorInfo m = CurrentMonitor(); if (m != null) SetBrightness(m, m.Brightness + n * Config.Step); }
        public void SetBrightness(MonitorInfo m, int v)
        {
            MonitorInfo x = Displays.Monitors.FirstOrDefault(y => y.Id == m.Id);
            if (x != null) { Displays.SetBrightness(x, v); RefreshDisplayUi(); }
        }
        public void RefreshDisplayUi() { bar.UpdateDisplay(); SyncPanel("tela"); }

        // Entradas que o usuario deixou ligadas nas configuracoes, sem a do proprio PC
        public List<int> UsableInputs(MonitorInfo m)
        {
            if (m == null) return new List<int>();
            return m.Inputs.Where(i => i != m.Input && Config.Bool("entrada.usar." + i, true)).ToList();
        }
        // Entrada para onde o botao leva: a ultima escolhida na rodinha ou a primeira HDMI disponivel
        public int TargetInput(MonitorInfo m)
        {
            List<int> l = UsableInputs(m);
            if (Displays.HomeOf(m) != 0) return Displays.HomeOf(m);
            if (l.Count == 0) return 0;
            int t = Config.Int("entrada.alvo", 0);
            return l.Contains(t) ? t : l.Contains(0x11) ? 0x11 : l.Contains(0x12) ? 0x12 : l[0];
        }
        // A rodinha so escolhe o destino; quem troca a tela e o clique
        public void StepInput(int n)
        {
            MonitorInfo m = CurrentMonitor(); List<int> l = UsableInputs(m);
            if (l.Count < 2 || Displays.HomeOf(m) != 0) return;
            int i = l.IndexOf(TargetInput(m));
            Config.Set("entrada.alvo", l[((i - n) % l.Count + l.Count) % l.Count]);
            RefreshDisplayUi();
        }
        public void SwitchToTarget() { if (Displays.AnyAway) { ClosePanel(); Displays.ReturnHome(); return; } MonitorInfo m = CurrentMonitor(); int t = TargetInput(m); if (t != 0) SwitchInput(m, t); }
        // Atalhos "ir direto para" que continuam valendo com a tela em outra entrada
        static Dictionary<int, int> JumpKeys(MonitorInfo m)
        {
            var d = new Dictionary<int, int>();
            foreach (int code in m.Inputs)
            {
                uint mods, vk;
                if (Hotkeys.Parse(Config.Get("atalho.entrada.ir." + code, ""), out mods, out vk)) d[(int)(mods << 16 | vk)] = code;
            }
            return d;
        }
        public void SwitchInput(MonitorInfo m, int code)
        {
            if (Displays.Away) return;
            ClosePanel();
            Displays.SwitchInput(m.Id, code, Config.Bool("protecao", true), 0, JumpKeys(m));
        }

        // ---------- Janelas ----------

        public IntPtr BarHandle { get { return bar.Handle; } }
        public bool BarHidden { get { return bar.UserHidden; } }
        public void ToggleBar() { bar.UserHidden = !bar.UserHidden; bar.ApplyVisibility(); }
        // Barra, dica da bandeja e nomes dos controles; a janela de configuracoes se refaz sozinha
        public void ApplyLanguage() { Lang.Load(); ClosePanel(); RebuildBar(); if (trayOk) Tray.Add(host.Handle); Battery.Poke(); }

        public void ToggleDock() { Config.Set("anexada", !Config.Bool("anexada", false)); RebuildBar(); if (settings != null) settings.Build(); }
        // Pelo menu: vai para o normal e volta para o compacto que estava em uso
        public void SetSize(string mode)
        {
            if (Bar.Mode == mode) return;
            Config.Set("modo", mode); RebuildBar();
            if (settings != null) settings.Build();
        }
        public void RebuildBar() { ClosePanel(); bar.Rebuild(); }
        public bool BarArranging { get { return bar.Arranging; } }
        public void ToggleArranging() { bar.Arranging = !bar.Arranging; bar.Rebuild(); }
        public void ResetOrder() { bar.ResetOrder(); }

        public void ShowPanel(string kind, FrameworkElement at)
        {
            Point a = at.PointToScreen(new Point(0, 0)), b = at.PointToScreen(new Point(at.ActualWidth, at.ActualHeight));
            RECT r, w; Native.GetWindowRect(bar.Handle, out w);
            if (bar.Vertical) { r.L = w.L; r.R = w.R; r.T = (int)a.Y; r.B = (int)b.Y; }
            else { r.L = (int)a.X; r.R = (int)b.X; r.T = w.T; r.B = w.B; }
            if (kind == "tela") Displays.RefreshValues();
            if (kind == "bateria") Battery.Poke();
            OpenPanel(kind, r);
        }
        // Sem cidade escolhida, o clique leva direto para a escolha
        public void ShowWeather(FrameworkElement at)
        {
            if (Weather.City.Length > 0) { ShowPanel("clima", at); return; }
            OpenSettings(); if (settings != null) settings.ShowClimate();
        }
        public void ShowMenu()
        {
            POINT p; Native.GetCursorPos(out p);
            OpenPanel("menu", new RECT { L = p.X, R = p.X, T = p.Y, B = p.Y });
        }
        void OpenPanel(string kind, RECT r)
        {
            bool same = panel != null && panel.Kind == kind;
            // O clique que fecha o painel chega logo depois dele perder o foco: nao reabrir
            if (panel == null && panelClosedKind == kind && unchecked(Environment.TickCount - panelClosedAt) < 250) return;
            ClosePanel();
            if (same && kind != "menu") return;
            panel = new Flyout(this, kind, r);
            if (bar.Vertical && bar.IsVisible) panel.Beside = bar.OnRight ? -1 : 1;
            panel.Open();
        }
        public void ClosePanel() { if (panel != null) panel.Dismiss(); }
        public void PanelClosed(Flyout f) { TrimSoon(); if (panel == f) panel = null; panelClosedKind = f.Kind; panelClosedAt = Environment.TickCount; }
        void SyncPanel(string kind) { if (panel != null && panel.Kind == kind) panel.Sync(); }

        // Devolve ao Windows a memoria que as janelas usaram e o programa nao precisa mais. So depois de um tempo
        // parado, para nao pesar logo em seguida, e nunca em repeticao: o Gerenciador de Tarefas mostra o valor real.
        DispatcherTimer trim; int sinceTrim;
        public void TrimSoon()
        {
            if (trim == null)
            {
                trim = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(20) };
                trim.Tick += delegate
                {
                    trim.Stop(); sinceTrim = 0; if (settings != null || panel != null) return;
                    GC.Collect(); GC.WaitForPendingFinalizers();
                    Native.SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
                };
            }
            trim.Stop(); trim.Start();
        }

        public void OpenSoundSettings() { OpenSettings(); settings.ShowSound(); }
        public void OpenSettings()
        {
            if (settings == null) { settings = new SettingsWindow(this); settings.Closed += delegate { settings = null; TrimSoon(); }; settings.Show(); }
            settings.Activate();
        }
        public void OpenTaskManager()
        {
            try { Process.Start("taskmgr.exe"); } catch (System.ComponentModel.Win32Exception) { } // usuario recusou a elevacao
        }
        int updateTicks;
        // Busca ou download terminou: as configuracoes mostram o resultado, e uma versao nova e avisada uma vez so
        void UpdateChanged()
        {
            if (settings != null) settings.Build();
            if (!Updater.Busy) TrimSoon();
            if (Updater.Latest != null && Config.Get("atualizar.avisada", "") != Updater.Latest)
            {
                Config.Set("atualizar.avisada", Updater.Latest);
                Tray.Balloon(host.Handle, Lang.T("A versão ", "Version ") + Updater.Latest + Lang.T(" do Deckline está disponível. Clique aqui ou abra as configurações para atualizar.", " of Deckline is available. Click here or open the settings to update."));
            }
        }

        public void Quit() { TrayHider.ShowAll(); Tray.Remove(host.Handle); SuspendHotkeys(true); Shutdown(); }

        // ---------- Atalhos ----------

        public void RegisterHotkeys()
        {
            FailedHotkeys.Clear();
            int i = 0;
            foreach (string id in HotkeyNames.Keys)
            {
                Native.UnregisterHotKey(host.Handle, i);
                uint m, vk;
                uint noRepeat = id.StartsWith("vol.") || id.StartsWith("brilho.") ? 0u : 0x4000u;
                if ((id != "entrada.voltar" || !Config.Bool("protecao", true)) && Hotkeys.Parse(Config.Get("atalho." + id, ""), out m, out vk) && !Native.RegisterHotKey(host.Handle, i, m | noRepeat, vk)) FailedHotkeys.Add(id);
                i++;
            }
        }
        public void SuspendHotkeys(bool off)
        {
            if (!off) { RegisterHotkeys(); return; }
            for (int i = 0; i < HotkeyNames.Count; i++) Native.UnregisterHotKey(host.Handle, i);
        }

        // ---------- Geral ----------

        static readonly object logLock = new object();
        public static void Log(object o)
        {
            lock (logLock)
            {
                try
                {
                    string f = Path.Combine(Config.Folder, "Deckline.log");
                    if (File.Exists(f) && new FileInfo(f).Length > 200000) File.Delete(f);
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + o + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }
        }
    }

    // Icone na bandeja, direto pela API para nao carregar o Windows Forms
    static class Tray
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NOTIFYICONDATA
        {
            public int cbSize; public IntPtr hWnd; public int uID, uFlags, uCallbackMessage; public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public int dwState, dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public int uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public int dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
        }
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(int m, ref NOTIFYICONDATA d);
        public const int Message = 0x8001;
        static IntPtr icon;

        static NOTIFYICONDATA Data(IntPtr h)
        {
            var d = new NOTIFYICONDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = h; d.uID = 1; return d;
        }
        public static bool Add(IntPtr h)
        {
            if (icon == IntPtr.Zero)
            {
                var big = new IntPtr[1]; var small = new IntPtr[1];
                Native.ExtractIconEx(Assembly.GetExecutingAssembly().Location, 0, big, small, 1); icon = small[0];
            }
            NOTIFYICONDATA d = Data(h); d.uFlags = 7; d.uCallbackMessage = Message; d.hIcon = icon; d.szTip = Lang.T("Deckline\nClique duplo: mostrar ou ocultar", "Deckline\nDouble-click: show or hide");
            return Shell_NotifyIconW(1, ref d) || Shell_NotifyIconW(0, ref d);   // se ja existe, so atualiza
        }
        public static void Balloon(IntPtr h, string text)
        {
            NOTIFYICONDATA d = Data(h); d.uFlags = 0x10; d.szInfo = text; d.szInfoTitle = "Deckline"; Shell_NotifyIconW(1, ref d);
        }
        public static void Remove(IntPtr h) { NOTIFYICONDATA d = Data(h); Shell_NotifyIconW(2, ref d); }
    }

    // Deckline.exe --teste arquivo.txt            mostra o que foi detectado, sem mudar nada
    // Deckline.exe --teste arquivo.txt entrada 5  troca a entrada e volta sozinho em 5 segundos
    static class Diag
    {
        public static int Run(string[] a)
        {
            var o = new StringBuilder();
            var done = new AutoResetEvent(false);
            var dm = new DisplayManager(); dm.Changed += delegate { done.Set(); }; dm.Failed += delegate(string s) { o.AppendLine(s); done.Set(); };
            dm.Refresh(); done.WaitOne(15000);
            foreach (MonitorInfo m in dm.Monitors)
                o.AppendLine(string.Format("monitor {0}: brilho={1} ({2}) entrada={3} opcoes={4}", m.Name, m.HasBrightness, m.Brightness, Config.DefaultInputName(m.Input), string.Join(", ", m.Inputs.Select(Config.DefaultInputName).ToArray())));
            if (a.Length > 2 && a[2] == "falha")
            {
                // Imita o monitor mudo logo apos a volta: as opcoes nao podem sumir e a leitura tem de se recuperar
                Func<string> st = delegate { MonitorInfo m = dm.Monitors[0]; return "brilho=" + m.HasBrightness + " entrada=" + m.Input + " opcoes=" + m.Inputs.Count + " leu=" + m.InputRead; };
                DisplayManager.SimulatedFailures = 4; dm.Refresh(); done.WaitOne(15000); o.AppendLine("mudo: " + st());
                done.WaitOne(15000); done.WaitOne(1800); o.AppendLine("depois: " + st());
            }
            if (a.Length > 3 && a[2] == "entrada" && dm.Monitors.Count > 0)
            {
                MonitorInfo m = dm.Monitors[0];
                var sw = Stopwatch.StartNew();
                dm.SwitchInput(m.Id, m.Inputs.First(i => i != m.Input && i != 0x0F), true, int.Parse(a[3]) * 1000, null);
                bool ok = done.WaitOne(60000);
                o.AppendLine("troca terminou=" + ok + " em " + sw.ElapsedMilliseconds + " ms, entrada final=" + Config.DefaultInputName(dm.Monitors[0].Input));
            }
            foreach (BatteryItem b in BatteryMonitor.Scan()) o.AppendLine("bateria " + b.Name + ": " + b.Text + (b.Charging ? " carregando" : "") + (b.IsController ? "" : " (nao e controle)"));
            var am = new AudioManager(); am.Refresh();
            foreach (AudioDevice d in am.Devices) o.AppendLine((d.IsInput ? "entrada " : "saida ") + (d.IsDefault ? "* " : "  ") + d.Name + " | " + d.FullName + " | vol " + d.Volume + (d.Muted ? " mudo" : ""));
            var g1 = new GpuStats(); for (int i = 0; i < 4; i++) { g1.Update(); Thread.Sleep(700); }
            o.AppendLine("gpu " + g1.Usage + "%");
            var t1 = new Temps(); t1.Read(); o.AppendLine("temperatura cpu " + t1.Cpu.Value + " gpu " + t1.Gpu.Value + " (-1 = sem sensor)");
            var s1 = new SysStats(); s1.Update(); Thread.Sleep(1000); s1.Update();
            o.AppendLine(string.Format("cpu {0}% ram {1}% ({2:0.0}/{3:0.0} GB) baixa {4} sobe {5}", s1.Cpu, s1.Ram, s1.RamUsedGb, s1.RamTotalGb, SysStats.Speed(s1.Down), SysStats.Speed(s1.Up)));
            File.WriteAllText(a.Length > 1 ? a[1] : "teste.txt", o.ToString(), Encoding.UTF8);
            return 0;
        }
    }
}
