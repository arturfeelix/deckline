using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Deckline
{
    public class Bar : Window
    {
        readonly App app;
        IntPtr hwnd;
        bool docked, compact, ultra, hiddenByFullscreen, vertical;
        public bool Vertical { get { return vertical; } }
        public bool UserHidden;

        TextBlock cpu, gpu, ram, down, up, brightTxt, volIcon, volTxt, devIcon, devTxt, micIcon, micTxt, inputTxt, clockTime, clockDate;
        FrameworkElement clockSeg; bool clockSecs; string clockShow;
        StackPanel batteries, row; FrameworkElement batterySeg, brightSeg, volSeg, devSeg, micSeg, inputSeg;
        string batterySig;

        // arrastar
        bool pressed, dragging; POINT downAt; RECT downRect;
        // troca de dispositivo pela rodinha
        AudioDevice pending; readonly DispatcherTimer commit;
        // modo compacto: o nome aparece so por um instante, enquanto a rodinha escolhe
        readonly DispatcherTimer conceal;

        public Bar(App a)
        {
            app = a;
            Title = "Deckline"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false;
            Topmost = true; SizeToContent = SizeToContent.Width; FontFamily = Ui.Font; Left = Top = -10000;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            commit = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            commit.Tick += delegate { commit.Stop(); CommitDevice(); };

            conceal = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
            conceal.Tick += delegate
            {
                conceal.Stop(); if (!compact) return;
                if (devTxt != null) devTxt.Visibility = Visibility.Collapsed;
                if (micTxt != null) micTxt.Visibility = Visibility.Collapsed;
                if (inputTxt != null) inputTxt.Visibility = Visibility.Collapsed;
                if (ultra) { Level(brightTxt, false); Level(volTxt, false); }
            };

            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle; Ui.ThemeChanged += TakeColors;
                long ex = Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE).ToInt64();
                Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, new IntPtr(ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE));
                Rebuild();
            };
            SizeChanged += delegate { if (!dragging) Place(); };
            // Anexada: scroll num item sem funcao propria (CPU, memoria, internet...) segue a parte da barra de tarefas
            int areaAcc = 0;
            MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                if (e.Handled || !docked || Arranging || !TaskbarMouse.AreasOn) return;
                if ((Native.GetAsyncKeyState(0x10) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x11) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x12) & 0x8000) != 0) return;
                e.Handled = true;
                areaAcc += e.Delta; int k = areaAcc / 120; areaAcc %= 120; if (k == 0) return;
                POINT p; RECT tb; IntPtr t = Native.FindWindow("Shell_TrayWnd", null);
                if (!Native.GetCursorPos(out p) || t == IntPtr.Zero || !Native.GetWindowRect(t, out tb)) return;
                string what = TaskbarMouse.AreaAction(TaskbarMouse.AreaAt(tb, p));
                if (what == "vol" || what == "brilho") app.ScrollArea(what, k, p, tb);
            };
            PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (Arranging && StartMove(e)) return; pressed = true; dragging = false; Native.GetCursorPos(out downAt); Native.GetWindowRect(hwnd, out downRect); };
            PreviewMouseMove += OnDrag; PreviewMouseMove += OnMove;
            PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                pressed = false;
                if (moving != null) { EndMove(); e.Handled = true; return; }
                if (!dragging) return;
                e.Handled = true; ReleaseMouseCapture(); EndDrag();
            };
            MouseRightButtonUp += delegate { app.ShowMenu(); };
        }

        double Scale { get { return VisualTreeHelper.GetDpi(this).DpiScaleX; } }
        public IntPtr Handle { get { return hwnd; } }

        // ---------- Montagem ----------

        // Barra de tarefas em qualquer lado da tela. "tray" e onde comeca a area do relogio:
        // a esquerda dela (barra deitada) ou em cima dela (barra em pe, na esquerda ou na direita)
        static bool Taskbar(out RECT tb, out int tray, out bool vert)
        {
            IntPtr h = Native.FindWindow("Shell_TrayWnd", null);
            tb = new RECT(); tray = 0; vert = false;
            if (h == IntPtr.Zero || !Native.GetWindowRect(h, out tb) || tb.W <= 0 || tb.H <= 0) return false;
            vert = tb.W < tb.H;
            RECT tr = new RECT(); IntPtr t = Native.FindWindowEx(h, IntPtr.Zero, "TrayNotifyWnd", null);
            bool ok = t != IntPtr.Zero && Native.GetWindowRect(t, out tr) && tr.W > 0 && tr.H > 0;
            if (vert) tray = ok && tr.T > tb.T + tb.H / 2 ? tr.T : tb.B - 200;
            else tray = ok ? tr.L : tb.R - 200;
            return true;
        }
        static bool Taskbar(out RECT tb, out int tray) { bool v; return Taskbar(out tb, out tray, out v); }

        // Windows 11 com icones no centro: o espaco livre fica a esquerda (depois do botao Widgets, se houver)
        static bool CenteredIcons(out int offset)
        {
            offset = -1;
            if (Environment.OSVersion.Version.Build < 22000) return false;
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"))
            {
                if (k == null || Convert.ToInt32(k.GetValue("TaskbarAl", 1)) == 0) return false;
                offset = Convert.ToInt32(k.GetValue("TaskbarDa", 1)) == 0 ? 8 : 170;
                return true;
            }
        }

        // Anexada, a barra nao tem fundo proprio: as cores precisam combinar com a barra de tarefas, e nao com o modo escolhido
        void TakeColors()
        {
            Resources.MergedDictionaries.Clear();
            if (docked) Resources.MergedDictionaries.Add(Themes.Colors(Themes.Current, Themes.TaskbarLight));
        }

        // Barra em pe colada no lado direito da tela: paineis e dicas abrem para a esquerda
        public bool OnRight
        {
            get
            {
                if (hwnd == IntPtr.Zero) return false;
                RECT w; Native.GetWindowRect(hwnd, out w); RECT a = Native.WorkArea(new POINT { X = w.L, Y = w.T });
                RECT tb; int tray; bool v;
                if (docked && Taskbar(out tb, out tray, out v)) a = Native.MonitorArea(new POINT { X = tb.L, Y = tb.T });
                return (w.L + w.R) / 2 > (a.L + a.R) / 2;
            }
        }

        const int OwnerCalm = 3;                // respostas seguidas do Explorador, uma por segundo, antes de se prender a ele
        int ownerWait;                          // maior que 0: ainda solta, esperando

        void TakeOwner()
        {
            if (ownerWait == 0) return;
            IntPtr owner = Native.FindWindow("Shell_TrayWnd", null);
            if (owner == IntPtr.Zero || !Native.Answers(owner, 60)) { ownerWait = OwnerCalm; return; }
            if (--ownerWait > 0) return;
            Native.SetWindowLongPtr(hwnd, Native.GWLP_HWNDPARENT, owner);
            App.Log("barra: o Explorador respondeu, presa a barra de tarefas");
            Place();
        }

        // Tamanho da barra: "normal", "compacto" ou "ultra". Antes so existia a chave "compacta"
        public static string Mode
        {
            get { string m = Config.Get("modo", ""); return m == "normal" || m == "compacto" || m == "ultra" ? m : Config.Bool("compacta", false) ? "compacto" : "normal"; }
        }

        public void Rebuild()
        {
            RECT tb; int tl;
            compact = Mode != "normal";
            bool tbVert = false; tb = new RECT();
            docked = Config.Bool("anexada", false) && Taskbar(out tb, out tl, out tbVert);
            // Em pe: anexada a uma barra de tarefas na esquerda ou na direita, ou solta se a pessoa escolheu
            vertical = docked ? tbVert : Config.Get("formato", "horizontal") == "vertical";
            if (vertical) compact = true;          // nomes nao cabem na largura de um icone
            ultra = !vertical && Mode == "ultra";  // em pe os numeros ja ficam embaixo dos icones
            IntPtr owner = docked ? Native.FindWindow("Shell_TrayWnd", null) : IntPtr.Zero;
            // Presa a barra de tarefas, a nossa janela espera o Explorador para tudo: no login ele fica ocupado e a barra
            // demorava uns 30 s a mais para aparecer. Se ele nao responde, ela aparece solta por cima e se prende depois.
            ownerWait = owner != IntPtr.Zero && !Native.Answers(owner, 60) ? OwnerCalm : 0;
            Native.SetWindowLongPtr(hwnd, Native.GWLP_HWNDPARENT, ownerWait > 0 ? IntPtr.Zero : owner);
            if (vertical)
            {
                SizeToContent = SizeToContent.Height;
                Width = docked ? tb.W / Scale : 66;
            }
            else
            {
                SizeToContent = SizeToContent.Width;
                Height = docked ? tb.H / Scale : 44;
            }

            TakeColors();
            row = new StackPanel { Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal };
            cpu = gpu = ram = down = up = brightTxt = volIcon = volTxt = devIcon = devTxt = micIcon = micTxt = inputTxt = clockTime = clockDate = null; clockSeg = null;
            batteries = null; batterySeg = brightSeg = volSeg = devSeg = micSeg = inputSeg = null; batterySig = null;

            if (Config.Bool("ver.cpu", true))
            {
                cpu = Usage();
                nextId = "cpu"; Tight(Add(row, Named(Ui.Icon("\uEEA1", 15, "Cpu"), "CPU", cpu), "", null, app.OpenTaskManager));
            }
            if (Config.Bool("ver.gpu", true))
            {
                gpu = Usage();
                nextId = "gpu"; Tight(Add(row, Named(Ui.GpuIcon("Gpu"), "GPU", gpu), "", null, app.OpenTaskManager));
            }
            if (Config.Bool("ver.ram", true))
            {
                ram = Usage();
                nextId = "ram"; Tight(Add(row, Named(Ui.Icon("\uEEA0", 15, "Ram"), "RAM", ram), "", null, app.OpenTaskManager));
            }
            netLines = null;
            if (Config.Bool("ver.rede", true))
            {
                down = Small(); up = Small(); Ui.Paint(down, TextBlock.ForegroundProperty, "DownN"); Ui.Paint(up, TextBlock.ForegroundProperty, "UpN");
                var g = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                g.Children.Add(Speed("↓", down, "Down")); g.Children.Add(Speed("↑", up, "Up"));
                FrameworkElement net = g;
                if (!vertical)
                {
                    // O texto tem a largura dele; uma linha invisivel reserva o espaco de "12,3 MB/s" e a barra nao muda de tamanho
                    foreach (TextBlock t in new[] { down, up }) { t.Width = double.NaN; t.MaxWidth = 48; }
                    netRoom = Small(); netFresh = true; StackPanel room = Speed("↓", netRoom, "Down"); room.Visibility = Visibility.Hidden;
                    var box = new Grid { VerticalAlignment = VerticalAlignment.Center }; box.Children.Add(room); box.Children.Add(g); net = box; netLines = g;
                }
                nextId = "rede"; Add(row, net, Lang.T("Internet agora: ↓ download, ↑ upload", "Internet now: ↓ download, ↑ upload"), null, app.OpenTaskManager);
            }
            if (Config.Bool("ver.bateria", true) || Config.Bool("ver.fone", true) || Config.Bool("ver.mouse", true))
            {
                batteries = new StackPanel { Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal };
                nextId = "bateria"; batterySeg = Add(row, batteries, "", null, delegate { app.ShowPanel("bateria", batterySeg); });
            }
            bool b = Config.Bool("ver.brilho", true), v = Config.Bool("ver.audio", true), n = Config.Bool("ver.entrada", true);
            // "ver.audio" antes valia para volume e dispositivo juntos; quem desligou continua sem os dois
            bool sd = Config.Bool("ver.som", v), mc = Config.Bool("ver.mic", true);
            if (b)
            {
                brightTxt = Value();
                nextId = "brilho"; brightSeg = Add(row, Pair("", brightTxt, "Sun"), Hint(Lang.T("Brilho do monitor", "Monitor brightness"), "brilho", Lang.T("ajustar", "adjust"), Lang.T("mais opções", "more options")), Wheel("brilho", delegate(int k) { app.StepBrightness(k); ShowLevel(brightTxt); }), delegate { app.ShowPanel("tela", brightSeg); });
                if (ultra) Narrow(brightSeg);
            }
            if (v)
            {
                volTxt = Value();
                StackPanel p = Pair("", volTxt, "Snd"); volIcon = (TextBlock)p.Children[0];
                if (!ultra) volIcon.Width = 18;
                bool vp = Controls.ClickOpens("vol");
                nextId = "vol"; volSeg = Add(row, p, Hint("Volume", "vol", Lang.T("ajustar", "adjust"), vp ? Lang.T("abrir os controles de som", "open the sound controls") : Lang.T("ligar/desligar o som", "mute/unmute")), Wheel("vol", delegate(int k) { app.StepVolume(k); ShowLevel(volTxt); }), delegate { if (vp) app.ShowPanel("audio", volSeg); else app.ToggleMute(); });
                if (ultra) Narrow(volSeg);
            }
            if (sd)
            {
                devTxt = Ui.Text("", 12.5, "Fg"); if (compact) { devTxt.MaxWidth = 128; devTxt.Visibility = Visibility.Collapsed; } else devTxt.Width = docked ? 90 : 128; devTxt.Margin = new Thickness(7, 0, 0, 0);
                var d = new StackPanel { Orientation = Orientation.Horizontal };
                devIcon = Ui.Icon("\uE7F5", 15, "Dev"); d.Children.Add(devIcon); d.Children.Add(devTxt);
                nextId = "som"; devSeg = Add(row, d, "", Wheel("som", CycleDevice), delegate { if (Controls.ClickOpens("som")) app.ShowPanel("audio", devSeg); else CycleDevice(-1); });
                if (ultra) { Tight((Border)devSeg); devIcon.FontSize = 14; }
            }
            if (mc)
            {
                micTxt = Ui.Text("", 12.5, "Fg"); if (compact) { micTxt.MaxWidth = 128; micTxt.Visibility = Visibility.Collapsed; } else micTxt.Width = docked ? 90 : 128; micTxt.Margin = new Thickness(7, 0, 0, 0);
                var d = new StackPanel { Orientation = Orientation.Horizontal };
                micIcon = Ui.Icon("\uE720", 15, "Snd"); micIcon.Width = 16; d.Children.Add(micIcon); d.Children.Add(micTxt);
                nextId = "mic"; micSeg = Add(row, d, "", Wheel("mic", CycleMic), delegate { if (Controls.ClickOpens("mic")) app.ShowPanel("audio", micSeg); else app.ToggleMicMute(); });
                if (ultra) { Tight((Border)micSeg); micIcon.FontSize = 14; }
            }
            if (n)
            {
                inputTxt = Ui.Text("", 12.5, "Fg"); inputTxt.Margin = new Thickness(7, 0, 0, 0); if (compact) inputTxt.Visibility = Visibility.Collapsed;
                var p = new StackPanel { Orientation = Orientation.Horizontal };
                p.Children.Add(Ui.Icon("", 15, "Scr")); p.Children.Add(inputTxt);
                nextId = "entrada"; inputSeg = Add(row, p, "", Wheel("entrada", delegate(int k) { app.StepInput(k); Reveal(inputTxt); }), delegate { if (Controls.ClickOpens("entrada")) app.ShowPanel("tela", inputSeg); else app.SwitchToTarget(); });
                if (ultra) { Tight((Border)inputSeg); ((TextBlock)p.Children[0]).FontSize = 14; }
            }

            weatherTxt = null;
            if (Weather.On)
            {
                weatherTxt = Usage(); weatherIcon = Weather.Icon(3, true, 1);
                var w = new StackPanel { Orientation = Orientation.Horizontal }; w.Children.Add(weatherIcon); w.Children.Add(weatherTxt);
                nextId = "clima"; weatherSeg = Add(row, ultra ? Mini(w) : Stand(w), "", null, delegate { app.ShowWeather(weatherSeg); });
                Tight(weatherSeg); UpdateWeather();
            }

            if (Config.Bool("ver.relogio", false))
            {
                // Igual ao relogio do Windows: hora em cima, data embaixo, no formato escolhido nas configuracoes do Windows
                clockShow = Config.Get("relogio.mostrar", "hora_data");
                clockSecs = Config.Bool("relogio.segundos", WindowsSeconds());
                clockTime = Ui.Text("", 12, "Fg"); clockDate = Ui.Text("", 12, "Fg");
                clockTime.HorizontalAlignment = clockDate.HorizontalAlignment = HorizontalAlignment.Right;
                clockTime.TextAlignment = clockDate.TextAlignment = TextAlignment.Right;
                var c = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                if (clockShow != "data") c.Children.Add(clockTime);
                if (clockShow == "data" || (clockShow == "hora_data" && !vertical)) c.Children.Add(clockDate);
                nextId = "relogio"; clockSeg = Add(row, c, "", null, OpenCalendar);
                UpdateClock();
            }
            Arrange();
            var frame = new Border { Child = row, Padding = new Thickness(4, 0, 4, 0), CornerRadius = new CornerRadius(docked ? 4 : 10) };
            // Transparente, mas com 1/255 de opacidade para receber o mouse
            if (docked) frame.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            else
            {
                Ui.Paint(frame, Border.BackgroundProperty, "Bg"); Ui.Paint(frame, Border.BorderBrushProperty, "Line");
                frame.BorderThickness = new Thickness(1);
            }
            Content = frame;
            UpdateStats(); UpdateAudio(); UpdateDisplay(); UpdateBattery();
            UpdateLayout(); Place();
        }

// ---------- Ordem dos itens ----------

        public static readonly string[] DefaultOrder = { "rede", "cpu", "gpu", "ram", "bateria", "brilho", "vol", "entrada", "mic", "som", "clima", "relogio" };
        public bool Arranging;                  // destravada pelo menu: arrastar muda a ordem, clique e scroll nao fazem nada
        string nextId; FrameworkElement moving;

        static List<string> Order()
        {
            List<string> l = Config.Get("ordem", "").Split(',').Where(DefaultOrder.Contains).Distinct().ToList();
            foreach (string id in DefaultOrder) if (!l.Contains(id)) l.Insert(Math.Min(l.Count, Array.IndexOf(DefaultOrder, id)), id);
            return l;
        }
        // Grupo de cada item: a divisoria aparece onde o grupo muda
        static int Group(object id) { string s = id as string; return s == "relogio" || s == "clima" ? 3 : s == "bateria" ? 1 : s == "brilho" || s == "vol" || s == "som" || s == "mic" || s == "entrada" ? 2 : 0; }

        void Arrange()
        {
            List<string> order = Order();
            List<FrameworkElement> segs = row.Children.OfType<FrameworkElement>().Where(x => x.Tag is string).OrderBy(x => order.IndexOf((string)x.Tag)).ToList();
            row.Children.Clear();
            foreach (FrameworkElement s in segs) row.Children.Add(s);
            Lines();
        }

        // A internet encosta no lado onde estao os outros itens, para a sobra do numero curto nao abrir um buraco no meio da barra.
        // Entre dois itens, fica no centro
        StackPanel netLines; TextBlock netRoom; bool netFixed = true; double netMax; int netCalm; bool netFresh;
        void AlignNet()
        {
            if (netLines == null) return;
            List<string> ids = row.Children.OfType<FrameworkElement>().Where(x => x.Tag is string && x.Visibility == Visibility.Visible).Select(x => (string)x.Tag).ToList();
            int i = ids.IndexOf("rede"); if (i < 0) return;
            HorizontalAlignment side = i == 0 && ids.Count > 1 ? HorizontalAlignment.Right : i == ids.Count - 1 ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            foreach (FrameworkElement line in netLines.Children) line.HorizontalAlignment = side;
            // A sobra so pode ficar reservada na ponta livre da barra. Na ponta presa (perto da borda da tela ou do relogio) ela apareceria
            bool left = !docked || Config.Int("anexada.esq", -1) >= 0;
            netFixed = side == HorizontalAlignment.Right ? !left : side == HorizontalAlignment.Left && left && docked;
            FitNet();
        }

        // Sem espaco reservado, a largura acompanha o numero: cresce na hora e so diminui depois de 20 segundos, para a barra nao ficar se mexendo
        const double NetLeast = 36;     // cabe "99 KB/s"
        void FitNet()
        {
            if (netLines == null) return;
            if (netFixed) { netRoom.Width = 48; netMax = 0; netCalm = 0; return; }
            double need = NetLeast;
            foreach (TextBlock t in new[] { down, up }) { t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); need = Math.Max(need, Math.Ceiling(t.DesiredSize.Width - t.Margin.Left)); }
            need = Math.Min(48, need);
            // Barra recem-montada: ja nasce na medida, sem esperar
            if (netFresh || need >= netRoom.Width) { netFresh = false; netRoom.Width = need; netMax = 0; netCalm = 0; return; }
            netMax = Math.Max(netMax, need);
            if (++netCalm >= 20) { netRoom.Width = netMax; netMax = 0; netCalm = 0; }
        }

        // Refaz as divisorias entre itens visiveis de grupos diferentes
        void Lines()
        {
            if (row == null) return;
            AlignNet();
            foreach (UIElement d in row.Children.OfType<Border>().Where(x => x.Tag == null).ToList()) row.Children.Remove(d);
            if (Arranging) return;             // organizando, sem divisorias: fica claro o que e cada item
            FrameworkElement prev = null;
            foreach (FrameworkElement s in row.Children.OfType<FrameworkElement>().ToList())
            {
                if (s.Visibility != Visibility.Visible) continue;
                if (prev != null && Group(prev.Tag) != Group(s.Tag)) row.Children.Insert(row.Children.IndexOf(s), Divider());
                prev = s;
            }
        }

        bool StartMove(MouseButtonEventArgs e)
        {
            DependencyObject o = e.OriginalSource as DependencyObject;
            while (o != null && !(o is FrameworkElement && ((FrameworkElement)o).Tag is string && VisualTreeHelper.GetParent(o) == row)) o = VisualTreeHelper.GetParent(o);
            if (o == null) return false;
            moving = (FrameworkElement)o; moving.Opacity = 0.55; row.CaptureMouse(); e.Handled = true;
            return true;
        }

        void OnMove(object s, MouseEventArgs e)
        {
            if (moving == null) return;
            double x = vertical ? e.GetPosition(row).Y : e.GetPosition(row).X;
            // Vai para antes do primeiro item cujo meio fica a direita do mouse
            int to = 0;
            foreach (FrameworkElement c in row.Children.OfType<FrameworkElement>())
            {
                if (c == moving) continue;
                double mid = vertical ? c.TranslatePoint(new Point(0, c.ActualHeight / 2), row).Y : c.TranslatePoint(new Point(c.ActualWidth / 2, 0), row).X;
                if (x > mid) to++;
            }
            int from = row.Children.IndexOf(moving);
            if (to != from) { row.Children.Remove(moving); row.Children.Insert(Math.Min(to, row.Children.Count), moving); }
        }

        void EndMove()
        {
            moving.Opacity = 1; moving = null; row.ReleaseMouseCapture();
            List<string> shown = row.Children.OfType<FrameworkElement>().Select(x => x.Tag as string).Where(x => x != null).ToList();
            // Os ocultos nas configuracoes guardam o lugar de antes
            List<string> all = Order(); var res = new List<string>(shown);
            foreach (string id in all) if (!res.Contains(id)) res.Insert(Math.Min(res.Count, all.IndexOf(id)), id);
            Config.Set("ordem", string.Join(",", res.ToArray()));
            Place();
        }

        public void ResetOrder() { Config.Set("ordem", ""); Rebuild(); }

        TextBlock Value()
        {
            TextBlock t = Ui.Text("", 12.5, "Fg"); t.Width = compact ? 32 : 34; t.Margin = new Thickness(compact ? 4 : 6, 0, 0, 0); t.TextTrimming = TextTrimming.None; return t;
        }
        // CPU, GPU e RAM: largura para dois digitos; so cresce no raro "100%"
        TextBlock Usage() { TextBlock t = Value(); t.Width = double.NaN; t.MinWidth = 25; t.Margin = new Thickness(4, 0, 0, 0); return t; }
        static void Narrow(FrameworkElement b) { ((Border)b).Padding = new Thickness(2, 0, 2, 0); }
        void Tight(Border b) { if (vertical) return; double p = ultra ? 2 : compact ? 3 : 4; b.Padding = new Thickness(p, 0, p, 0); }
        // Colado na seta; a largura fixa cabe "12,3 MB/s" e impede a barra de mudar de tamanho a cada segundo
        string Short(string speed) { return vertical ? speed.Replace("/s", "").Replace(" ", "") : speed; }
        TextBlock Small() { TextBlock t = Ui.Text("", vertical ? 9.5 : 10.5, "Fg"); t.Width = vertical ? double.NaN : 48; t.Margin = new Thickness(vertical ? 2 : 3, 0, 0, 0); return t; }
        void Reveal(TextBlock t)
        {
            if (!compact || t == null || vertical) return;      // em pe nao ha espaco: o nome fica na dica
            t.Visibility = Visibility.Visible; conceal.Stop(); conceal.Start();
        }
        StackPanel Speed(string arrow, TextBlock v, string color)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Height = 14 };
            if (vertical) p.HorizontalAlignment = HorizontalAlignment.Center;
            p.Children.Add(Ui.Text(arrow, vertical ? 9.5 : 10.5, color)); p.Children.Add(v); return p;
        }
        StackPanel Pair(string glyph, TextBlock v, string color)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(Ui.Icon(glyph, 15, color)); p.Children.Add(v);
            if (ultra) { Mini(p); Level(v, false); return p; }
            return Stand(p);
        }
        // Ultracompacto: icone menor em cima e o numero embaixo. "100%" passa um pouco da largura (margem negativa), para a barra nao mudar de tamanho
        StackPanel Mini(StackPanel p)
        {
            p.Orientation = Orientation.Vertical; p.VerticalAlignment = VerticalAlignment.Center; p.MinWidth = 22;
            var icon = (FrameworkElement)p.Children[0]; icon.HorizontalAlignment = HorizontalAlignment.Center;
            TextBlock i = icon as TextBlock; if (i != null) i.FontSize = 12; else { ((System.Windows.Shapes.Path)icon).Stretch = Stretch.Uniform; icon.Width = 14; icon.Height = 12; }     // o traco continua com 1 px, nitido
            Tiny((TextBlock)p.Children[1]); return p;
        }
        static void Tiny(TextBlock t)
        {
            t.FontSize = 9.5; t.FontWeight = FontWeights.SemiBold; t.Width = double.NaN; t.MinWidth = 0; t.Margin = new Thickness(-4, 1, -4, 0);
            t.LineHeight = 11; t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; t.HorizontalAlignment = HorizontalAlignment.Center;
        }
        // Brilho e volume no ultracompacto: so o icone; o numero aparece embaixo enquanto o valor muda
        static void Level(TextBlock t, bool show)
        {
            if (t == null) return;
            t.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            ((TextBlock)((Panel)t.Parent).Children[0]).FontSize = show ? 12 : 14;
        }
        void ShowLevel(TextBlock t) { if (!ultra || t == null) return; Level(t, true); conceal.Stop(); conceal.Start(); }
        // Mudou por qualquer caminho (rodinha, teclado, barra de tarefas): mostra. A primeira leitura nao conta
        void PutLevel(TextBlock t, string s)
        {
            string old = t.Text; Ui.Put(t, s);
            if (old.Length > 0 && old != "—" && s != "—" && old != s) ShowLevel(t);
        }
        static string Pct(int v) { return v + "%"; }
        // Em pe: o que estava lado a lado vai um embaixo do outro, centralizado
        StackPanel Stand(StackPanel p)
        {
            if (!vertical) return p;
            p.Orientation = Orientation.Vertical; p.HorizontalAlignment = HorizontalAlignment.Center;
            foreach (FrameworkElement c in p.Children)
            {
                c.HorizontalAlignment = HorizontalAlignment.Center; c.Margin = new Thickness(0, 2, 0, 0);
                TextBlock t = c as TextBlock; if (t != null && t.FontSize < 14) { t.Width = double.NaN; t.MinWidth = 0; t.TextAlignment = TextAlignment.Center; t.FontSize = 11.5; }
            }
            if (p.Children.Count > 0) ((FrameworkElement)p.Children[0]).Margin = new Thickness(0);
            return p;
        }
        StackPanel Named(FrameworkElement icon, string label, TextBlock v)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(icon);
            if (!compact) { TextBlock l = Ui.Text(label, 11, "Dim"); l.Margin = new Thickness(4, 0, 0, 0); p.Children.Add(l); }
            p.Children.Add(v); return ultra ? Mini(p) : Stand(p);
        }
        static Action<int> Wheel(string item, Action<int> act) { return Controls.Wheel(item) ? act : null; }
        // A dica so fala do scroll quando ele esta valendo para aquele item
        static string Hint(string title, string item, string wheel, string click)
        {
            return title + (Controls.Wheel(item) ? Lang.T("\nScroll do mouse: ", "\nMouse wheel: ") + wheel : "") + Lang.T("\nClique: ", "\nClick: ") + click;
        }

        Border Divider()
        {
            var d = vertical ? new Border { Width = 20, Height = 1, Margin = new Thickness(0, 3, 0, 3), HorizontalAlignment = HorizontalAlignment.Center }
                : new Border { Width = 1, Height = 16, Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            Ui.Paint(d, Border.BackgroundProperty, "Line"); return d;
        }

        Border Add(Panel row, UIElement content, string tip, Action<int> wheel, Action click)
        {
            var b = new Border { Child = content, Padding = new Thickness(compact ? 5 : docked ? 6 : 8, 0, compact ? 5 : docked ? 6 : 8, 0), Margin = new Thickness(0, docked ? 2 : 5, 0, docked ? 2 : 5), CornerRadius = new CornerRadius(5), Background = Brushes.Transparent };
            if (vertical)
            {
                b.Padding = new Thickness(0, 6, 0, 6); b.Margin = new Thickness(docked ? 3 : 5, 1, docked ? 3 : 5, 1);
                FrameworkElement fe = content as FrameworkElement; if (fe != null) fe.HorizontalAlignment = HorizontalAlignment.Center;
            }
            b.MouseEnter += delegate { Ui.Paint(b, Border.BackgroundProperty, "Hover"); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            if (tip.Length > 0) b.ToolTip = tip;
            ToolTipService.SetInitialShowDelay(b, 700);
            b.ToolTipClosing += delegate { app.TrimSoon(); };         // a dica montada fica na memoria se ninguem devolver
            // Fora da barra: em cima (sem espaco, embaixo) ou, em pe, do lado que da para a tela
            ToolTipService.SetPlacement(b, !vertical ? System.Windows.Controls.Primitives.PlacementMode.Top : OnRight ? System.Windows.Controls.Primitives.PlacementMode.Left : System.Windows.Controls.Primitives.PlacementMode.Right);
            if (vertical) ToolTipService.SetHorizontalOffset(b, OnRight ? -4 : 4); else ToolTipService.SetVerticalOffset(b, -4);
            b.Tag = nextId;
            if (wheel != null) Ui.OnWheel(b, delegate(int k) { if (!Arranging) wheel(k); });
            b.MouseLeftButtonUp += delegate { if (!dragging && !Arranging) click(); };
            if (Arranging)
            {
                Ui.Paint(b, Border.BorderBrushProperty, "Accent"); b.BorderThickness = new Thickness(1); b.Cursor = Cursors.SizeWE;
                b.ToolTip = Lang.T("Arraste para mudar de lugar", "Drag to move");
            }
            row.Children.Add(b);
            return b;
        }

        // ---------- Atualizacao ----------

        TextBlock weatherTxt; System.Windows.Shapes.Path weatherIcon; Border weatherSeg;
        public void UpdateWeather()
        {
            if (weatherTxt == null) return;
            Weather.Report r = Weather.Now; string tip;
            if (Weather.City.Length == 0) tip = Lang.T("Clima: nenhuma cidade escolhida\nClique: escolher a cidade", "Weather: no city selected\nClick: choose the city");
            else if (r == null) tip = Weather.City + "\n" + (Weather.Failed ? Lang.T("Sem resposta do serviço de clima. Nova tentativa em alguns minutos.", "No response from the weather service. Trying again in a few minutes.") : Lang.T("Consultando o clima…", "Checking the weather…"));
            else tip = Weather.City + ": " + Weather.Deg(r.Temp) + ", " + Weather.Describe(r.Code).ToLower() + Lang.T("\nClique: previsão dos próximos dias", "\nClick: forecast for the next days");
            Ui.Put(weatherTxt, r == null ? "—" : Weather.Deg(r.Temp));
            Weather.Draw(weatherIcon, r == null ? 3 : r.Code, r == null || r.IsDay);
            if (!Arranging) weatherSeg.ToolTip = tip;
        }

        public void UpdateStats()
        {
            SysStats s = app.Stats;
            if (cpu != null)
            {
                Ui.Put(cpu, Pct(s.Cpu));
                int t = app.Temps.Cpu.Value;
                Heat(cpu, app.Temps.Cpu, "Cpu"); Tint(cpu, "Cpu", s.Cpu);
                Tip(cpu, Lang.T("Processador: ", "Processor: ") + s.Cpu + Lang.T("% em uso\n", "% in use\n") + (t < 0 ? Lang.T("Temperatura: abra o MSI Afterburner para ver", "Temperature: open MSI Afterburner to see it") : Lang.T("Temperatura: ", "Temperature: ") + t + " °C") + "\n" + Lang.T("Clique: Gerenciador de Tarefas", "Click: Task Manager"));
            }
            if (ram != null)
            {
                Ui.Put(ram, Pct(s.Ram)); Tint(ram, "Ram", s.Ram);
                Tip(ram, string.Format(Lang.Numbers, Lang.T("Memória: {0:0.0} de {1:0} GB em uso", "Memory: {0:0.0} of {1:0} GB in use"), s.RamUsedGb, s.RamTotalGb) + "\n" + Lang.T("Clique: Gerenciador de Tarefas", "Click: Task Manager"));
            }
            if (gpu != null)
            {
                int g = app.Gpu.Usage, t = app.Temps.Gpu.Value;
                Ui.Put(gpu, g < 0 ? "—" : Pct(g));
                Heat(gpu, app.Temps.Gpu, "Gpu"); Tint(gpu, "Gpu", g);
                Tip(gpu, Lang.T("Placa de vídeo", "Graphics card") + (g < 0 ? "" : ": " + g + Lang.T("% em uso", "% in use")) + "\n" + Lang.T("Temperatura: ", "Temperature: ") + (t < 0 ? Lang.T("sem leitura nesta placa", "no reading on this card") : t + " °C") + "\n" + Lang.T("Clique: Gerenciador de Tarefas", "Click: Task Manager"));
            }
            if (down != null) { Ui.Put(down, Short(SysStats.Speed(s.Down))); Ui.Put(up, Short(SysStats.Speed(s.Up))); AlignNet(); }
        }

        // Dica que continua se atualizando enquanto o mouse esta parado em cima
        static void Tip(TextBlock value, string text)
        {
            var seg = (FrameworkElement)((FrameworkElement)value.Parent).Parent;
            var tip = seg.ToolTip as ToolTip;
            if (tip == null) seg.ToolTip = tip = new ToolTip();
            if ((seg.IsMouseOver || tip.Content == null) && !Equals(tip.Content, text)) tip.Content = text;
        }

        static void Tint(TextBlock value, string item, int percent)
        {
            string key = Themes.Load(item, percent);
            if (!Equals(value.Tag, key)) { value.Tag = key; Ui.Paint(value, TextBlock.ForegroundProperty, key); }
        }

        // O icone fica laranja ou vermelho quando esquenta
        static void Heat(TextBlock value, Temps.Sensor s, string normal)
        {
            var icon = (FrameworkElement)((Panel)value.Parent).Children[0];
            int level = Config.Bool("temp.aviso", true) ? s.Level : 0;
            if (Equals(icon.Tag, level)) return;
            icon.Tag = level;
            Ui.Paint(icon, icon is TextBlock ? TextBlock.ForegroundProperty : System.Windows.Shapes.Shape.StrokeProperty, level == 2 ? "Bad" : level == 1 ? "Warn" : normal);
        }

        public void UpdateAudio()
        {
            AudioDevice d = app.Audio.Output;
            if (volTxt != null)
            {
                if (d == null) Ui.Put(volTxt, "—");
                else
                {
                    int v = d.Volume; bool m = d.Muted;
                    PutLevel(volTxt, Pct(v));
                    // Em pe o numero ja mostra o nivel; o icone cheio ocupa a largura toda e fica no centro, alinhado com o numero
                    Ui.Put(volIcon, Ui.VolumeGlyph(vertical && v > 0 ? 100 : v, m));
                    Ui.Paint(volTxt, TextBlock.ForegroundProperty, m ? "Dim" : "Fg");
                }
            }
            if (devTxt != null && (pending == null || pending.IsInput))
            {
                if (d == null) Ui.Put(devTxt, Lang.T("Sem áudio", "No audio")); else ShowDevice(d, false);
            }
            if (micTxt != null && (pending == null || !pending.IsInput))
            {
                AudioDevice mic = app.Audio.Mic;
                if (mic == null) { Ui.Put(micTxt, Lang.T("Sem microfone", "No microphone")); Ui.Put(micIcon, "\uE720"); Ui.Paint(micIcon, TextBlock.ForegroundProperty, "Dim"); micSeg.ToolTip = Lang.T("Nenhum microfone ligado", "No microphone connected"); }
                else ShowDevice(mic, false);
            }
        }

        void ShowDevice(AudioDevice d, bool preview)
        {
            if (d.IsInput)
            {
                // Microfone mudo: icone riscado e vermelho, para nao falar sem ser ouvido
                Ui.Put(micTxt, d.Name); Ui.Put(micIcon, d.Muted ? "\uF781" : "\uE720");
                Ui.Paint(micIcon, TextBlock.ForegroundProperty, d.Muted ? "Bad" : "Snd");
                Ui.Paint(micTxt, TextBlock.ForegroundProperty, preview ? "Accent" : d.Muted ? "Dim" : "Fg");
                micSeg.ToolTip = Hint(Lang.T("Microfone: ", "Microphone: ") + d.FullName + (d.Muted ? Lang.T(" (mudo)", " (muted)") : ""), "mic", Lang.T("trocar de microfone", "switch microphone"),
                    Controls.ClickOpens("mic") ? Lang.T("ver todos", "see all") : Lang.T("ligar/desligar o microfone", "mute/unmute the microphone"));
                return;
            }
            Ui.Put(devTxt, d.Name); Ui.Put(devIcon, d.Glyph);
            Ui.Paint(devTxt, TextBlock.ForegroundProperty, preview ? "Accent" : "Fg");
            devSeg.ToolTip = Hint(Lang.T("Saída de som: ", "Sound output: ") + d.FullName, "som", Lang.T("trocar de dispositivo", "switch device"),
                Controls.ClickOpens("som") ? Lang.T("ver todos", "see all") : Lang.T("próximo dispositivo", "next device"));
        }

        void CycleDevice(int n) { Cycle(n, false); }
        void CycleMic(int n) { Cycle(n, true); }
        void Cycle(int n, bool input)
        {
            if (pending != null && pending.IsInput != input) { commit.Stop(); CommitDevice(); }
            List<AudioDevice> l = app.Audio.Shown(input);
            if (l.Count == 0) return;
            AudioDevice now = input ? app.Audio.Mic : app.Audio.Output;
            string cur = pending != null ? pending.Id : now == null ? null : now.Id;
            int i = l.FindIndex(d => d.Id == cur);
            pending = l[((i - n) % l.Count + l.Count) % l.Count];
            ShowDevice(pending, true); Reveal(input ? micTxt : devTxt);
            commit.Stop(); commit.Start();      // so troca quando a rodinha para
        }

        void CommitDevice()
        {
            AudioDevice p = pending; pending = null;
            if (p != null) app.SetOutput(p);
        }

        public void UpdateDisplay()
        {
            MonitorInfo m = app.CurrentMonitor();
            if (brightTxt != null) PutLevel(brightTxt, m != null && m.HasBrightness ? Pct(m.Brightness) : "—");
            if (inputTxt != null)
            {
                int t = app.TargetInput(m);
                inputSeg.Visibility = t == 0 ? Visibility.Collapsed : Visibility.Visible; Lines();
                if (t == 0) return;
                string name = Config.InputName(t);
                bool away = app.Displays.HomeOf(m) != 0; if (away) name = Lang.T("o PC", "the PC");
                Ui.Put(inputTxt, "→ " + (away ? "PC" : name));
                List<int> all = app.UsableInputs(m);
                bool list = Controls.ClickOpens("entrada"), wheel = !away && all.Count > 1 && Controls.Wheel("entrada");
                inputSeg.ToolTip = Lang.T("Clique: ", "Click: ") + (list ? Lang.T("escolher a entrada do monitor", "choose the monitor input") : Lang.T("mudar a tela para ", "switch the screen to ") + name) +
                    (wheel ? Lang.T("\nScroll do mouse: escolher outro destino (", "\nMouse wheel: pick another destination (") + string.Join(", ", all.Where(i => i != t).Select(Config.InputName).ToArray()) + ")" : "") +
                    (away ? "" : Config.Bool("protecao", true) ? Lang.T("\nPara voltar ao PC: clique ou aperte qualquer tecla", "\nTo return to the PC: click or press any key") : Config.Get("atalho.entrada.voltar", "").Length > 0 ? Lang.T("\nPara voltar ao PC: ", "\nTo return to the PC: ") + Config.Get("atalho.entrada.voltar", "") : "");
            }
        }

        public void UpdateBattery()
        {
            if (batteries == null) return;
            bool showPads = Config.Bool("ver.bateria", true), showEars = Config.Bool("ver.fone", true), showDesk = Config.Bool("ver.mouse", true);
            List<BatteryItem> pads = app.Battery.Items.Where(x => x.IsController ? showPads : x.IsHeadset ? showEars : showDesk && x.Kind != BatteryKind.Other).ToList();
            string sig = string.Join("|", pads.Select(p => p.Name + p.Text + p.Charging).ToArray());
            if (sig == batterySig) return;
            batterySig = sig;
            batteries.Children.Clear();
            // Cada um aparece so enquanto esta conectado. Organizando a barra, o icone do controle fica para dar para escolher o lugar
            if (Arranging && showPads && !pads.Any(p => p.IsController)) { TextBlock pi = Ui.Icon("", 16, "Pad"); if (vertical) pi.HorizontalAlignment = HorizontalAlignment.Center; batteries.Children.Add(pi); }
            batterySeg.Visibility = batteries.Children.Count + pads.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Lines();
            foreach (BatteryItem p in pads)
            {
                TextBlock ic = !p.IsController ? Ui.Icon(Ui.BatteryGlyph(p), 16, p.IsHeadset ? "Snd" : "Pad") : Ui.Icon("", 16, "Pad");
                if (batteries.Children.Count > 0) ic.Margin = vertical ? new Thickness(0, 8, 0, 0) : new Thickness(12, 0, 0, 0);
                if (ultra)
                {
                    var mini = new StackPanel(); if (batteries.Children.Count > 0) mini.Margin = new Thickness(5, 0, 0, 0); ic.Margin = new Thickness(0);
                    mini.Children.Add(ic); mini.Children.Add(Ui.Text(p.Text, 9.5, Ui.BatteryColor(p))); batteries.Children.Add(Mini(mini));
                    if (p.Charging) { mini.Children.Remove(ic); mini.Children.Insert(0, WithBolt(ic, 9)); }
                    continue;
                }
                batteries.Children.Add(p.Charging ? (UIElement)WithBolt(ic, 10) : ic);
                TextBlock t = Ui.Text(p.Text, vertical ? 11.5 : 12.5, Ui.BatteryColor(p)); t.Margin = vertical ? new Thickness(0, 1, 0, 0) : new Thickness(6, 0, 0, 0);
                if (vertical) { ic.HorizontalAlignment = HorizontalAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; }
                batteries.Children.Add(t);
            }
            batterySeg.ToolTip = pads.Count == 0 ? Lang.T("Nenhum controle conectado", "No controller connected")
                : string.Join("\n", pads.Select(p => p.Name + ": " + (p.Percent < 0 ? Lang.T("conectado, sem leitura de bateria", "connected, no battery reading") : p.Text) + (p.Charging ? Lang.T(", carregando", ", charging") : "")).ToArray());
        }

        // Carregando: o raio fica colado no icone do aparelho, e nao depois do numero
        static StackPanel WithBolt(TextBlock icon, double size)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = icon.Margin }; icon.Margin = new Thickness(0);
            TextBlock bolt = Ui.Icon("\uE945", size, "Good"); bolt.Margin = new Thickness(2, 0, 0, 0);
            p.Children.Add(icon); p.Children.Add(bolt); return p;
        }

        // ---------- Posicao ----------

        public void Place()
        {
            if (hwnd == IntPtr.Zero || dragging || ActualWidth == 0) return;
            int w = (int)Math.Ceiling(ActualWidth * Scale), h = (int)Math.Round(ActualHeight * Scale), x, y;
            if (docked && vertical)
            {
                // Em pe: guarda a distancia do topo ou de cima do relogio, como faz deitada com a esquerda e o relogio
                RECT tb; int tray; bool v; if (!Taskbar(out tb, out tray, out v) || !v) { Rebuild(); return; }
                int top = Config.Int("anexada.v.cima", -1), above = Config.Int("anexada.v.dist", -1);
                int c; if (top < 0 && above < 0) { if (CenteredIcons(out c)) top = 4; else above = 6; }
                TrayHider.SetSpace(0);
                y = top >= 0 ? tb.T + top : tray - h - above;
                y = Math.Max(tb.T + 4, Math.Min(tb.B - h, y)); x = tb.L + (tb.W - w) / 2;
                double want = tb.W / Scale;
                if (Math.Abs(want - Width) > 0.5) Width = want;
            }
            else if (docked)
            {
                RECT tb; int tray; bool v; if (!Taskbar(out tb, out tray, out v)) return;
                if (v) { Rebuild(); return; }        // a barra de tarefas mudou de lado
                int left = Config.Int("anexada.esq", -1), right = Config.Int("anexada.dist", -1);
                if (left < 0 && right < 0) { if (CenteredIcons(out left)) right = -1; else right = 6; }
                x = left >= 0 ? tb.L + left : tray - w - right;
                // Encostado na ponta direita: o Windows empurra a bandeja e o Deckline fica no espaco que sobrou
                bool end = Config.Bool("anexada.direita", false) && Config.Bool("bandeja.espaco", true);
                if (end && TrayHider.SetSpace((int)Math.Ceiling((w + 6) / Scale))) x = tb.R - w - (int)Math.Round(TrayHider.CornerWidth * Scale);
                else TrayHider.SetSpace(0);
                x = Math.Max(tb.L + 4, Math.Min(tb.R - w, x)); y = tb.T;
                double want = tb.H / Scale;
                if (Math.Abs(want - Height) > 0.5) Height = want;
            }
            else
            {
                POINT p; p.X = Config.Int("x", int.MinValue); p.Y = Config.Int("y", 0);
                if (p.X == int.MinValue)
                {
                    RECT d = Native.WorkArea(new POINT());
                    p.X = d.R - w - 16; p.Y = d.B - h - 16;
                }
                RECT a = Native.WorkArea(p);
                TrayHider.SetSpace(0);
                x = Math.Max(a.L, Math.Min(a.R - w, p.X)); y = Math.Max(a.T, Math.Min(a.B - h, p.Y));
            }
            RECT now; Native.GetWindowRect(hwnd, out now);
            if (now.L != x || now.T != y) Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | 4);
        }

        void OnDrag(object s, MouseEventArgs e)
        {
            if (!pressed || e.LeftButton != MouseButtonState.Pressed) { pressed = false; return; }
            POINT p; Native.GetCursorPos(out p);
            int dx = p.X - downAt.X, dy = p.Y - downAt.Y;
            if (!dragging)
            {
                if (Math.Abs(dx) < 6 && Math.Abs(dy) < 6) return;
                dragging = true; app.ClosePanel(); CaptureMouse();
            }
            int x = downRect.L + dx, y = downRect.T + dy;
            RECT tb; int tl;
            bool tv;
            if (Taskbar(out tb, out tl, out tv) && tb.Contains(p)) { if (tv) x = tb.L + (tb.W - downRect.W) / 2; else y = tb.T + (tb.H - downRect.H) / 2; }
            else
            {
                RECT a = Native.WorkArea(p); const int snap = 12;
                if (Math.Abs(x - a.L) < snap) x = a.L; if (Math.Abs(x + downRect.W - a.R) < snap) x = a.R - downRect.W;
                if (Math.Abs(y - a.T) < snap) y = a.T; if (Math.Abs(y + downRect.H - a.B) < snap) y = a.B - downRect.H;
            }
            Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | 4);
        }

        // Soltou em cima da barra de tarefas: anexa. Fora dela: flutua.
        void EndDrag()
        {
            POINT p; Native.GetCursorPos(out p);
            RECT r, tb; int tray; Native.GetWindowRect(hwnd, out r);
            bool tv;
            bool dock = Taskbar(out tb, out tray, out tv) && tb.Contains(p);
            Config.Set("anexada", dock);
            if (dock && tv)
            {
                int fromTop = Math.Max(4, r.T - tb.T), fromTray = Math.Max(0, tray - r.B);
                bool useTop = fromTop < fromTray;
                Config.Set("anexada.v.cima", useTop ? fromTop : -1); Config.Set("anexada.v.dist", useTop ? -1 : fromTray);
            }
            else if (dock)
            {
                // Guarda a distancia do lado mais proximo, para nao andar quando a largura mudar
                // Solto por cima da bandeja do Windows: gruda na ponta direita e a bandeja abre espaco
                Config.Set("anexada.direita", r.R > tray + 8);
                int fromLeft = Math.Max(4, r.L - tb.L), fromTray = Math.Max(0, tray - r.R);
                bool useLeft = fromLeft < fromTray;
                Config.Set("anexada.esq", useLeft ? fromLeft : -1); Config.Set("anexada.dist", useLeft ? -1 : fromTray);
            }
            else { Config.Set("x", r.L); Config.Set("y", r.T); }
            dragging = false;
            Rebuild(); UpdateDisplay();
        }

        // Chamado a cada segundo
        void UpdateClock()
        {
            if (clockTime == null) return;
            DateTime now = DateTime.Now; var f = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat;
            Ui.Put(clockTime, now.ToString(clockSecs ? f.LongTimePattern : f.ShortTimePattern)); Ui.Put(clockDate, now.ToString(f.ShortDatePattern));
            string tip = now.ToString(f.LongDatePattern);
            if (!(clockSeg.ToolTip is string) || (string)clockSeg.ToolTip != tip) clockSeg.ToolTip = tip;
        }

        // O Windows mostra os segundos no relogio dele? (Configuracoes > Barra de tarefas)
        public static bool WindowsSeconds()
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced")) { object v = k == null ? null : k.GetValue("ShowSecondsInSystemClock"); return v is int && (int)v != 0; } }
            catch { return false; }
        }

        [System.Runtime.InteropServices.DllImport("user32")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
        [System.Runtime.InteropServices.DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [System.Runtime.InteropServices.DllImport("user32")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);

        // O painel do relogio do Windows esta aberto na frente? (janela do ShellExperienceHost)
        static bool CalendarOpen()
        {
            IntPtr h = GetForegroundWindow(); var c = new System.Text.StringBuilder(64); GetClassName(h, c, 64);
            if (c.ToString() != "Windows.UI.Core.CoreWindow") return false;
            uint pid; GetWindowThreadProcessId(h, out pid);
            try { using (var p = System.Diagnostics.Process.GetProcessById((int)pid)) return p.ProcessName.Equals("ShellExperienceHost", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        // O mesmo painel que o relogio do Windows abre: calendario e notificacoes. Clicar de novo fecha, como no Windows
        static void OpenCalendar()
        {
            if (CalendarOpen()) { keybd_event(0x1B, 0, 0, IntPtr.Zero); keybd_event(0x1B, 0, 2, IntPtr.Zero); return; }
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-actioncenter:") { UseShellExecute = true }); }
            catch (Exception ex) { App.Log(ex); }
        }

        public void Tick()
        {
            UpdateClock(); TakeOwner();
            bool fs = Config.Bool("ocultar.telacheia", true) && Native.FullscreenOver(hwnd);
            if (fs != hiddenByFullscreen) { hiddenByFullscreen = fs; ApplyVisibility(); app.TrimSoon(); }
            if (!IsVisible || dragging) return;
            if (gpu != null) app.Gpu.Update();
            if (cpu != null || gpu != null) app.Temps.Update();
            UpdateStats();
            Place();
            // Outros programas "sempre no topo" podem passar na frente; reafirma sem roubar o foco
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOMOVE | Native.SWP_NOACTIVATE);
        }

        public void ApplyVisibility()
        {
            bool show = !UserHidden && !hiddenByFullscreen;
            if (show && !IsVisible) { Show(); Place(); }
            else if (!show && IsVisible) { app.ClosePanel(); Hide(); }
        }
    }
}
