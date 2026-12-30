using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Deckline
{
    // Painel que abre ao clicar num item da barra. E criado ao abrir e descartado ao fechar.
    public class Flyout : Window
    {
        readonly App app; public readonly string Kind;
        readonly StackPanel body = new StackPanel(); readonly ScrollViewer view;
        readonly Dictionary<string, Slider> sliders = new Dictionary<string, Slider>();
        readonly Dictionary<string, Button> mutes = new Dictionary<string, Button>();
        readonly RECT anchor; System.Windows.Threading.DispatcherTimer outside;
        bool syncing, closing; string sig;
        // Volume de cada programa, aberto pela setinha ao lado da saida em uso
        List<AppSound> apps = new List<AppSound>(); System.Windows.Threading.DispatcherTimer appsTimer;
        static bool AppsOpen { get { return Config.Bool("som.programas", false); } }

        public Flyout(App a, string kind, RECT anchorPx)
        {
            app = a; Kind = kind; anchor = anchorPx;
            Title = "Deckline"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
            Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; FontFamily = Ui.Font;
            Width = kind == "menu" ? 270 : 340; SizeToContent = SizeToContent.Height; Left = Top = -10000;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            var frame = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(kind == "menu" ? 6 : 14) };
            // So rola quando a lista nao cabe no espaco livre acima (ou abaixo) da barra
            view = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            frame.Child = view;
            Ui.Paint(frame, Border.BackgroundProperty, "Bg"); Ui.Paint(frame, Border.BorderBrushProperty, "Line");
            Content = frame;
            if (kind == "audio" && AppsOpen) WatchApps();
            Build();
            Deactivated += delegate { Dismiss(); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Dismiss(); };
            SizeChanged += delegate { PlaceNear(); };
        }

        public void Open()
        {
            Show(); UpdateLayout(); PlaceNear(); Activate();
            // O Windows nem sempre deixa o painel receber o foco (menu da bandeja), e sem foco ele nao saberia
            // que clicaram fora. Enquanto estiver aberto, confere os botoes do mouse.
            outside = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            bool held = false;
            outside.Tick += delegate
            {
                int l = Native.GetAsyncKeyState(1), r = Native.GetAsyncKeyState(2);
                bool wasHeld = held; held = ((l | r) & 0x8000) != 0;
                // So o inicio de um clique conta: arrastar um controle para fora do painel nao o fecha
                if (wasHeld || ((l | r) & 0x8001) == 0) return;
                POINT p; RECT me, bar; Native.GetCursorPos(out p);
                Native.GetWindowRect(new WindowInteropHelper(this).Handle, out me); Native.GetWindowRect(app.BarHandle, out bar);
                if (!me.Contains(p) && !bar.Contains(p)) Dismiss();
            };
            Native.GetAsyncKeyState(1); Native.GetAsyncKeyState(2);   // descarta o clique que abriu o painel
            outside.Start();
        }
        public void Dismiss() { if (closing) return; closing = true; if (outside != null) outside.Stop(); ForgetApps(); app.PanelClosed(this); Close(); }

        // Barra em pe: o painel abre do lado (1 a direita, -1 a esquerda), na altura do item
        public int Beside;
        void PlaceNear()
        {
            IntPtr h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return;
            double sc = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)(ActualWidth * sc), hh = (int)(ActualHeight * sc);
            var c = new POINT { X = (anchor.L + anchor.R) / 2, Y = (anchor.T + anchor.B) / 2 };
            RECT a = Native.WorkArea(c);
            if (Beside != 0)
            {
                MaxHeight = Math.Max(120, a.B - a.T - 8) / sc;
                int sx = Beside > 0 ? anchor.R + 8 : anchor.L - 8 - w;
                sx = Math.Max(a.L + 4, Math.Min(a.R - w - 4, sx));
                int sy = Math.Max(a.T + 4, Math.Min(a.B - hh - 4, c.Y - hh / 2));
                Native.SetWindowPos(h, IntPtr.Zero, sx, sy, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | 4);
                return;
            }
            // Nunca cobre a barra: usa o lado com espaco e limita a altura a ele
            int top = Math.Min(anchor.T, a.B), above = top - 8 - (a.T + 4), below = (a.B - 4) - (anchor.B + 8);
            bool up = above >= 500 || above >= below || above >= hh;
            MaxHeight = Math.Max(120, up ? above : below) / sc;
            int x = Math.Max(a.L + 8, Math.Min(a.R - w - 8, c.X - w / 2));
            int y = up ? Math.Max(a.T + 4, top - 8 - hh) : anchor.B + 8;
            Native.SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | 4);
        }

        // Dados mudaram: redesenha so se a lista mudou; senao apenas move os controles
        public void Sync()
        {
            if (Signature() != sig) { Build(); return; }
            syncing = true;
            foreach (AudioDevice d in app.Audio.Devices) SetSlider("a" + d.Id, d.Volume);
            foreach (AudioDevice d in app.Audio.Devices)
            {
                Button b; if (mutes.TryGetValue(d.Id, out b)) Ui.Put((TextBlock)b.Content, MuteGlyph(d));
            }
            foreach (AppSound a in apps)
            {
                SetSlider("a:" + a.Key, a.Volume);
                Button b; if (mutes.TryGetValue("a:" + a.Key, out b)) Ui.Put((TextBlock)b.Content, Ui.VolumeGlyph(a.Volume, a.Muted));
            }
            foreach (MonitorInfo m in app.Displays.Monitors) SetSlider("m" + m.Id, m.Brightness);
            syncing = false;
        }

        static string MuteGlyph(AudioDevice d) { return d.IsInput ? (d.Muted ? "" : "") : Ui.VolumeGlyph(d.Volume, d.Muted); }

        void SetSlider(string k, int v)
        {
            Slider s; if (sliders.TryGetValue(k, out s) && !s.IsMouseCaptureWithin && Math.Abs(s.Value - v) >= 1) s.Value = v;
        }

        string Signature()
        {
            if (Kind == "audio") return string.Join("|", app.Audio.Devices.Select(d => d.Id + d.IsDefault + Config.DeviceHidden(d.Id)).ToArray()) + (AppsOpen ? "|>" + string.Join("|", apps.Select(a => a.Key).ToArray()) : "");
            if (Kind == "tela") return string.Join("|", app.Displays.Monitors.Select(m => m.Id + m.HasBrightness + m.Input + m.Inputs.Count).ToArray());
            if (Kind == "clima") return Weather.City + (Weather.Now == null ? "" + Weather.Failed : Weather.Now.At.Ticks.ToString());
            if (Kind == "bateria") return string.Join("|", app.Battery.Items.Select(b => b.Name + b.Text + b.Charging).ToArray());
            return "";
        }

        void Build()
        {
            sig = Signature(); body.Children.Clear(); sliders.Clear(); mutes.Clear();
            syncing = true;
            if (Kind == "audio") Audio(); else if (Kind == "tela") Screen(); else if (Kind == "bateria") Batteries(); else if (Kind == "clima") Climate(); else Menu();
            syncing = false;
        }

        void Head(string s, bool first)
        {
            TextBlock t = Ui.Text(s, 14, "Fg"); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(2, first ? 0 : 14, 0, 8);
            body.Children.Add(t);
        }

        void Note(string s)
        {
            TextBlock t = Ui.Text(s, 12, "Dim"); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, 0, 0, 4); body.Children.Add(t);
        }

        Slider Sld(string key, int value, Action<int> set)
        {
            var s = new Slider { Style = (Style)Application.Current.Resources["Sld"], Value = value };
            s.ValueChanged += delegate { if (!syncing) set((int)Math.Round(s.Value)); };
            sliders[key] = s;
            // Com a lista rolando, a rodinha e so da lista: passar por cima nao pode mexer no volume
            Ui.OnWheel(s, delegate(int n) { s.Value += n * Config.Step; }, delegate { return view.ScrollableHeight < 1 && Controls.Wheel(key[0] == 'a' ? "vol" : "brilho"); });
            return s;
        }

        static Grid Row(params GridLength[] cols)
        {
            var g = new Grid(); foreach (GridLength c in cols) g.ColumnDefinitions.Add(new ColumnDefinition { Width = c }); return g;
        }
        static T At<T>(Grid g, int col, T e) where T : UIElement { Grid.SetColumn(e, col); g.Children.Add(e); return e; }
        static readonly GridLength Auto = GridLength.Auto, Star = new GridLength(1, GridUnitType.Star);

        // ---------- Som ----------
        void Audio()
        {
            Head(Lang.T("Saída de som", "Sound output"), true);
            foreach (AudioDevice d in app.Audio.Shown(false)) Device(d);
            List<AudioDevice> mics = app.Audio.Shown(true);
            if (mics.Count > 0) Head(Lang.T("Entrada de som", "Sound input"), false);
            foreach (AudioDevice d in mics) Device(d);
            Button more = Ui.Btn(Ui.Text(Lang.T("Escolher quais aparecem", "Choose which ones show"), 12, "Dim"), app.OpenSoundSettings);
            more.Background = Brushes.Transparent; more.Margin = new Thickness(0, 8, 0, 0); body.Children.Add(more);
        }

        void Device(AudioDevice d)
        {
            var card = new StackPanel();
            Grid name = Row(Auto, Star, Auto);
            At(name, 0, Ui.Icon(d.Glyph, 15, d.IsDefault ? "Accent" : "Dim"));
            TextBlock t = At(name, 1, Ui.Text(d.Name, 13, "Fg")); t.Margin = new Thickness(10, 0, 6, 0);
            if (d.IsDefault) { t.FontWeight = FontWeights.SemiBold; At(name, 2, Ui.Icon("", 13, "Accent")); }
            Button b = Ui.Btn(name, delegate { if (!d.IsDefault) app.SetOutput(d); });
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Background = Brushes.Transparent; b.Padding = new Thickness(8, 7, 8, 7);
            b.ToolTip = d.FullName;
            bool lists = d.IsDefault && !d.IsInput;
            if (lists)
            {
                Grid top = Row(Star, Auto); At(top, 0, b);
                At(top, 1, Ui.IconBtn(AppsOpen ? "\uE70E" : "\uE70D", AppsOpen ? Lang.T("Esconder o volume dos programas", "Hide app volumes") : Lang.T("Volume de cada programa", "Volume of each app"), ToggleApps));
                card.Children.Add(top);
            }
            else card.Children.Add(b);
            Grid vol = Row(Auto, Star, new GridLength(38));
            mutes[d.Id] = At(vol, 0, Ui.IconBtn(MuteGlyph(d), Lang.T("Ligar/desligar o som", "Mute/unmute"), delegate { d.Muted = !d.Muted; }));
            Slider s = At(vol, 1, Sld("a" + d.Id, d.Volume, delegate(int v) { d.Volume = v; }));
            TextBlock pct = At(vol, 2, Ui.Text(d.Volume + "%", 12, "Dim")); pct.TextAlignment = TextAlignment.Right; pct.Margin = new Thickness(0, 0, 4, 0);
            s.ValueChanged += delegate { Ui.Put(pct, (int)Math.Round(s.Value) + "%"); };
            card.Children.Add(vol);
            if (lists && AppsOpen) Apps(card);
            var box = new Border { Child = card, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 2), Padding = new Thickness(2) };
            if (d.IsDefault) Ui.Paint(box, Border.BackgroundProperty, "Card");
            body.Children.Add(box);
        }

        // ---------- Volume de cada programa ----------
        void ToggleApps()
        {
            Config.Set("som.programas", !AppsOpen);
            if (AppsOpen) WatchApps(); else ForgetApps();
            Build();
        }

        void ReadApps()
        {
            AudioDevice main = app.Audio.Output;
            try { List<AppSound> old = apps; apps = AppVolume.All(old, main == null ? "" : main.Id); foreach (AppSound a in old) a.Release(); }
            catch (Exception ex) { App.Log(ex); }
        }

        void ForgetApps()
        {
            if (appsTimer != null) appsTimer.Stop();
            foreach (AppSound a in apps) a.Release();
            apps = new List<AppSound>();
        }

        // O Windows nao avisa daqui quando um programa abre ou muda o volume: confere de tempo em tempo, so com a lista na tela
        void WatchApps()
        {
            ReadApps();
            if (appsTimer == null)
            {
                appsTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
                appsTimer.Tick += delegate
                {
                    if (sliders.Values.Any(s => s.IsMouseCaptureWithin)) return;     // arrastando: nao mexer na lista
                    ReadApps(); Sync();
                };
            }
            appsTimer.Start();
        }

        void Apps(StackPanel card)
        {
            var line = new Border { Height = 1, Margin = new Thickness(8, 6, 8, 4) }; card.Children.Add(Ui.Paint(line, Border.BackgroundProperty, "Line"));
            if (apps.Count == 0)
            {
                TextBlock none = Ui.Text(Lang.T("Nenhum programa com som aberto agora.", "No app is using sound right now."), 12, "Dim");
                none.Margin = new Thickness(8, 4, 8, 8); card.Children.Add(none);
            }
            foreach (AppSound a in apps) AppRow(card, a.Key);
        }

        void AppRow(StackPanel card, string key)
        {
            // A lista e lida de novo a cada segundo: os botoes procuram sempre o programa atual, nao o de quando foram criados
            Func<AppSound> now = delegate { return apps.FirstOrDefault(x => x.Key == key); };
            AppSound a = now(); string k = "a:" + key;
            Grid g = Row(new GridLength(34), new GridLength(96), Auto, Star, new GridLength(38));
            if (a.Icon != null)
            {
                var img = new Image { Source = a.Icon, Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); At(g, 0, img);
            }
            else { TextBlock ic = At(g, 0, Ui.Icon(key == "*" ? "\uE770" : "\uECAA", 15, "Dim")); ic.HorizontalAlignment = HorizontalAlignment.Center; }
            TextBlock name = At(g, 1, Ui.Text(a.Name, 12, "Fg")); name.ToolTip = a.Name;
            Button mute = null;
            mute = Ui.IconBtn(Ui.VolumeGlyph(a.Volume, a.Muted), Lang.T("Ligar/desligar o som", "Mute/unmute") + ": " + a.Name, delegate
            {
                AppSound x = now(); if (x == null) return;
                x.Muted = !x.Muted; Ui.Put((TextBlock)mute.Content, Ui.VolumeGlyph(x.Volume, x.Muted));
            });
            mutes[k] = At(g, 2, mute);
            Slider s = At(g, 3, Sld(k, a.Volume, delegate(int v)
            {
                AppSound x = now(); if (x == null) return;
                x.Volume = v; Ui.Put((TextBlock)mute.Content, Ui.VolumeGlyph(v, x.Muted));
            }));
            System.Windows.Automation.AutomationProperties.SetName(s, a.Name);
            TextBlock pct = At(g, 4, Ui.Text(a.Volume + "%", 12, "Dim")); pct.TextAlignment = TextAlignment.Right; pct.Margin = new Thickness(0, 0, 4, 0);
            s.ValueChanged += delegate { Ui.Put(pct, (int)Math.Round(s.Value) + "%"); };
            card.Children.Add(g);
        }

        // ---------- Tela ----------
        void Screen()
        {
            List<MonitorInfo> ms = app.Displays.Monitors;
            if (ms.Count == 0) { Head("Monitor", true); Note(Lang.T("Procurando o monitor…", "Looking for the monitor…")); return; }
            bool first = true;
            foreach (MonitorInfo mm in ms)
            {
                MonitorInfo m = mm;
                Head(m.Name, first); first = false;
                if (m.HasBrightness)
                {
                    Grid g = Row(Auto, Star, new GridLength(38));
                    TextBlock ic = At(g, 0, Ui.Icon("", 15, "Sun")); ic.Margin = new Thickness(4, 0, 10, 0);
                    Slider s = At(g, 1, Sld("m" + m.Id, m.Brightness, delegate(int v) { app.SetBrightness(m, v); }));
                    TextBlock pct = At(g, 2, Ui.Text(m.Brightness + "%", 12, "Dim")); pct.TextAlignment = TextAlignment.Right;
                    s.ValueChanged += delegate { Ui.Put(pct, (int)Math.Round(s.Value) + "%"); };
                    body.Children.Add(g);
                    var pre = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Thickness(-2, 6, -2, 0) };
                    foreach (int v in new[] { 0, 25, 50, 75, 100 })
                    {
                        int val = v; Button b = Ui.Btn(v + "%", delegate { s.Value = val; });
                        b.Margin = new Thickness(2); b.Padding = new Thickness(0, 6, 0, 6); pre.Children.Add(b);
                    }
                    body.Children.Add(pre);
                }
                else Note(Lang.T("Este monitor não respondeu. Ligue a opção DDC/CI no menu dele.", "This monitor did not respond. Turn on DDC/CI in its menu."));
                if (m.Inputs.Count > 1)
                {
                    TextBlock t = Ui.Text(Lang.T("Entrada de vídeo", "Video input"), 12, "Dim"); t.Margin = new Thickness(2, 14, 0, 4); body.Children.Add(t);
                    foreach (int code in m.Inputs)
                    {
                        int c = code; bool cur = c == m.Input;
                        Grid g = Row(Star, Auto);
                        At(g, 0, Ui.Text(Config.InputName(c), 13, "Fg")); At(g, 1, Ui.Text(cur ? Lang.T("em uso", "in use") : Lang.T("mudar", "switch"), 12, cur ? "Accent" : "Dim"));
                        Button b = Ui.Btn(g, delegate { if (!cur) { Dismiss(); app.SwitchInput(m, c); } });
                        b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0, 2, 0, 2); body.Children.Add(b);
                    }
                }
            }
        }

        // ---------- Clima ----------
        void Climate()
        {
            Head(Weather.City, true);
            Weather.Report r = Weather.Now;
            if (r == null) Note(Weather.Failed ? Lang.T("Sem resposta do serviço de clima. Nova tentativa em alguns minutos.", "No response from the weather service. Trying again in a few minutes.") : Lang.T("Consultando o clima…", "Checking the weather…"));
            else
            {
                Grid g = Row(Auto, Auto, Star); g.Margin = new Thickness(4, 0, 0, 10);
                At(g, 0, Weather.Icon(r.Code, r.IsDay, 2.4));
                TextBlock big = At(g, 1, Ui.Text(Weather.Deg(r.Temp), 30, "Fg")); big.FontWeight = FontWeights.SemiBold; big.Margin = new Thickness(14, 0, 14, 0);
                var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; At(g, 2, side);
                side.Children.Add(Ui.Text(Weather.Describe(r.Code), 13, "Fg"));
                side.Children.Add(Ui.Text(Lang.T("Sensação de ", "Feels like ") + Weather.Deg(r.Feels), 12, "Dim"));
                side.Children.Add(Ui.Text(Lang.T("Umidade ", "Humidity ") + r.Humidity + "%  ·  " + Lang.T("Vento ", "Wind ") + Weather.Speed(r.Wind), 12, "Dim"));
                body.Children.Add(g);
                var days = new StackPanel();
                foreach (Weather.Day d in r.Days)
                {
                    string name = d == r.Days[0] ? Lang.T("Hoje", "Today") : Lang.Numbers.TextInfo.ToTitleCase(d.Date.ToString("dddd", Lang.Numbers).Replace("-feira", ""));
                    Grid l = Row(Star, new GridLength(30), new GridLength(64), new GridLength(38), new GridLength(38)); l.Margin = new Thickness(0, 5, 0, 5);
                    At(l, 0, Ui.Text(name, 13, "Fg"));
                    System.Windows.Shapes.Path ic = At(l, 1, Weather.Icon(d.Code, true, 1.1)); ic.ToolTip = Weather.Describe(d.Code);
                    TextBlock rain = At(l, 2, Ui.Text(d.Rain < 0 ? "" : d.Rain + "%", 12, "Dim")); rain.TextAlignment = TextAlignment.Right; rain.ToolTip = Lang.T("Chance de chuva", "Chance of rain");
                    TextBlock min = At(l, 3, Ui.Text(Weather.Deg(d.Min), 13, "Dim")); min.TextAlignment = TextAlignment.Right; min.ToolTip = Lang.T("Mínima", "Low");
                    TextBlock max = At(l, 4, Ui.Text(Weather.Deg(d.Max), 13, "Fg")); max.TextAlignment = TextAlignment.Right; max.ToolTip = Lang.T("Máxima", "High");
                    days.Children.Add(l);
                }
                body.Children.Add(Ui.Paint(new Border { Child = days, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 5, 12, 5) }, Border.BackgroundProperty, "Card"));
            }
            // A licenca dos dados (CC BY 4.0) pede o credito com link
            string when = r == null ? "" : Lang.T("Atualizado às ", "Updated at ") + r.At.ToLocalTime().ToString("t", CultureInfo.CurrentCulture) + "  ·  ";
            Button from = Ui.Btn(Ui.Text(when + Lang.T("Dados: Open-Meteo.com", "Data: Open-Meteo.com"), 12, "Dim"), delegate { try { System.Diagnostics.Process.Start(Weather.Site); } catch (Exception ex) { App.Log(ex); } });
            from.Background = Brushes.Transparent; from.Margin = new Thickness(0, 8, 0, 0); body.Children.Add(from);
        }

        // ---------- Bateria ----------
        void Batteries()
        {
            Head(Lang.T("Bateria", "Battery"), true);
            List<BatteryItem> l = app.Battery.Items;
            if (l.Count == 0) Note(Lang.T("Nenhum aparelho com bateria conectado. Ligue o controle ou o fone e ele aparece aqui.", "No device with a battery connected. Turn on the controller or headset and it will show up here."));
            foreach (BatteryItem b in l)
            {
                Grid g = Row(Auto, Star, Auto); g.Margin = new Thickness(2, 5, 2, 5);
                At(g, 0, Ui.Icon(b.IsController ? "" : Ui.BatteryGlyph(b), 18, b.IsHeadset ? "Snd" : "Pad"));
                var mid = new StackPanel { Margin = new Thickness(12, 0, 12, 0) }; At(g, 1, mid);
                mid.Children.Add(Ui.Text(b.Name, 13, "Fg"));
                string color = Ui.BatteryColor(b);
                if (b.Percent >= 0)
                {
                    Grid bar = Row(new GridLength(Math.Max(1, b.Percent), GridUnitType.Star), new GridLength(Math.Max(0, 100 - b.Percent), GridUnitType.Star));
                    bar.Height = 4; bar.Margin = new Thickness(0, 6, 0, 0);
                    var bg = new Border { CornerRadius = new CornerRadius(2) }; Grid.SetColumnSpan(bg, 2); bar.Children.Add(Ui.Paint(bg, Border.BackgroundProperty, "Track"));
                    At(bar, 0, Ui.Paint(new Border { CornerRadius = new CornerRadius(2) }, Border.BackgroundProperty, color == "Fg" ? "Good" : color));
                    mid.Children.Add(bar);
                }
                else mid.Children.Add(Ui.Text(b.Wired ? Lang.T("Conectado, mas não informa a bateria por USB", "Connected, but does not report its battery over USB") : Lang.T("Conectado, mas não informa a bateria", "Connected, but does not report its battery"), 11.5, "Dim"));
                if (b.Percent >= 0) At(g, 2, Ui.Text(b.Text + (b.Charging ? " ⚡" : ""), 13, color));
                body.Children.Add(g);
            }
        }

        // ---------- Menu ----------
        void Menu()
        {
            Item("", Lang.T("Configurações", "Settings"), app.OpenSettings);
            bool d = Config.Bool("anexada", false);
            Item(d ? "" : "", d ? Lang.T("Soltar da barra de tarefas", "Detach from the taskbar") : Lang.T("Anexar à barra de tarefas", "Attach to the taskbar"), app.ToggleDock);
            Sizes();
            if (app.BarArranging)
            {
                Item("\uE72E", Lang.T("Travar os itens da barra", "Lock the bar items"), app.ToggleArranging);
                Item("\uE777", Lang.T("Voltar à ordem padrão", "Restore the default order"), app.ResetOrder);
            }
            else Item("\uE8AB", Lang.T("Organizar os itens da barra", "Arrange the bar items"), app.ToggleArranging);
            Item(app.BarHidden ? "" : "", app.BarHidden ? Lang.T("Mostrar a barra", "Show the bar") : Lang.T("Ocultar a barra", "Hide the bar"), app.ToggleBar);
            Item("", Lang.T("Sair", "Quit"), app.Quit);
        }

        // Os tres tamanhos lado a lado, com o atual em destaque
        void Sizes()
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(Ui.Icon("\uE740", 14, "Dim"));
            TextBlock t = Ui.Text(Lang.T("Tamanho da barra", "Bar size"), 13, "Fg"); t.Margin = new Thickness(12, 0, 0, 0); p.Children.Add(t);
            p.Margin = new Thickness(10, 8, 10, 6); body.Children.Add(p);
            Grid g = Row(Star, Auto, Auto); g.Margin = new Thickness(8, 0, 8, 6);
            string[] all = { "normal", Lang.T("Normal", "Normal"), "compacto", Lang.T("Compacto", "Compact"), "ultra", Lang.T("Ultracompacto", "Ultra-compact") };
            for (int i = 0; i < all.Length; i += 2)
            {
                string mode = all[i]; bool on = Bar.Mode == mode;
                Button b = At(g, i / 2, Ui.Btn(Ui.Text(all[i + 1], 12, on ? "OnAccent" : "Fg"), delegate { Dismiss(); app.SetSize(mode); }));
                b.Padding = new Thickness(8, 6, 8, 6); b.Margin = new Thickness(i == 0 ? 0 : 4, 0, 0, 0); Ui.Paint(b, Button.BackgroundProperty, on ? "Accent" : "Track");
                System.Windows.Automation.AutomationProperties.SetName(b, Lang.T("Tamanho da barra: ", "Bar size: ") + all[i + 1] + (on ? Lang.T(" (escolhido)", " (selected)") : ""));
            }
            body.Children.Add(g);
        }

        void Item(string glyph, string text, Action act)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(Ui.Icon(glyph, 14, "Dim")); TextBlock t = Ui.Text(text, 13, "Fg"); t.Margin = new Thickness(12, 0, 0, 0); p.Children.Add(t);
            Button b = Ui.Btn(p, delegate { Dismiss(); act(); });
            b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Background = Brushes.Transparent; b.Padding = new Thickness(10, 8, 10, 8);
            body.Children.Add(b);
        }
    }
}
