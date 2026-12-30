using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Deckline
{
    public class SettingsWindow : Window
    {
        readonly App app;
        StackPanel body; ScrollViewer view; bool? autostart;

        public SettingsWindow(App a)
        {
            app = a;
            Width = 520; Height = 680; MinWidth = 420; MinHeight = 360;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = Ui.Font; UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Ui.Paint(this, BackgroundProperty, "Bg");
            Action title = delegate { Ui.PaintTitle(this); };
            SourceInitialized += delegate { title(); }; Ui.ThemeChanged += title;
            Build();
            Closed += delegate { Ui.ThemeChanged -= title; app.SuspendHotkeys(false); };
        }

        public void Build()
        {
            if (view != null) scroll = view.VerticalOffset;
            Title = Lang.T("Configurações do Deckline", "Deckline settings");
            body = new StackPanel { Margin = new Thickness(24, 8, 20, 24) };
            view = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            view.ScrollToVerticalOffset(scroll);      // refazer a janela nao pode voltar ao topo

            // Abas: cada assunto numa pagina, para a janela nao virar uma lista gigante
            var tabs = new WrapPanel { Margin = new Thickness(20, 14, 20, 4) };
            foreach (string[] t in Tabs())
            {
                string id = t[0]; bool on = id == tab;
                TextBlock label = Ui.Text(t[1], 13, on ? "OnAccent" : "Dim"); if (on) label.FontWeight = FontWeights.SemiBold;
                Button b = Ui.Btn(label, delegate { if (tab != id) { tab = id; scroll = 0; Build(); } });
                b.Padding = new Thickness(12, 6, 12, 6); b.Margin = new Thickness(0, 0, 6, 6);
                if (on) Ui.Paint(b, BackgroundProperty, "Accent"); else b.Background = Brushes.Transparent;
                System.Windows.Automation.AutomationProperties.SetName(b, t[1]);
                tabs.Children.Add(b);
            }
            var line = new Border { Height = 1, Margin = new Thickness(20, 0, 20, 0) }; Ui.Paint(line, Border.BackgroundProperty, "Line");
            var top = new StackPanel(); top.Children.Add(tabs); top.Children.Add(line);
            var page = new DockPanel(); DockPanel.SetDock(top, Dock.Top); page.Children.Add(top); page.Children.Add(view);
            Content = page;

            if (tab == "barra") { Shows(); Climate(); Moves(); Steps(); }
            else if (tab == "som") Sound();
            else if (tab == "monitor") Monitor();
            else if (tab == "atalhos") Shortcuts();
            else if (tab == "windows") { DesktopPart(); if (ContextMenus.Available) MenuPart(); TaskbarPart(); if (Environment.OSVersion.Version.Build >= 22000) TrayPart(); }
            else { Looks(); Behavior(); Updates(); }
        }

        string tab = "geral"; double scroll;
        static string[][] Tabs()
        {
            return new[] {
                new[] { "geral", Lang.T("Geral", "General") }, new[] { "barra", Lang.T("Barra", "Bar") }, new[] { "som", Lang.T("Som", "Sound") },
                new[] { "monitor", "Monitor" }, new[] { "atalhos", Lang.T("Atalhos", "Shortcuts") }, new[] { "windows", "Windows" } };
        }

        void Looks()
        {
            Head(Lang.T("Aparência e idioma", "Appearance and language"));
            // O rotulo traz os dois idiomas para quem caiu no errado conseguir achar a opcao
            Choice(Lang.T("Idioma (Language)", "Language (Idioma)"), "idioma", Lang.Current, new[] { Lang.Pt, "Português", Lang.En, "English" }, app.ApplyLanguage);
            Choice(Lang.T("Tema", "Theme"), "tema", Themes.Current, new[] { Themes.Standard, Lang.T("Padrão", "Standard"), Themes.Colorful, Lang.T("Colorido", "Colorful"), Themes.Dracula, Lang.T("Drácula", "Dracula") }, Ui.ApplyTheme);
            if (Themes.Current == Themes.Dracula) Note(Lang.T("O Drácula é sempre escuro.", "Dracula is always dark."));
            else
            {
                Choice(Lang.T("Modo", "Mode"), "tema.modo", Config.Get("tema.modo", "auto"), new[] { "auto", Lang.T("Automático", "Automatic"), "claro", Lang.T("Claro", "Light"), "escuro", Lang.T("Escuro", "Dark") }, Ui.ApplyTheme);
                Note(Lang.T("No automático, acompanha o modo claro ou escuro do Windows. Anexada à barra de tarefas, a barra sempre segue a cor dela, para continuar legível.", "Automatic follows the Windows light or dark mode. When attached to the taskbar, the bar always matches the taskbar color so it stays readable."));
            }
        }

        void Behavior()
        {
            Head(Lang.T("Comportamento", "Behavior"));
            Choice(Lang.T("Tamanho da barra", "Bar size"), "modo", Bar.Mode, new[] { "normal", Lang.T("Normal", "Normal"), "compacto", Lang.T("Compacto", "Compact"), "ultra", Lang.T("Ultracompacto", "Ultra-compact") }, app.RebuildBar);
            Note(Lang.T("O ultracompacto exibe os números abaixo dos ícones. O brilho e o volume mostram o número apenas durante o ajuste. Disponível na barra horizontal.", "Ultra-compact shows the numbers below the icons. Brightness and volume show their number only during adjustment. Available on the horizontal bar."));
            Toggle(Lang.T("Anexar à barra de tarefas", "Attach to the taskbar"), "anexada", false, app.RebuildBar);
            Choice(Lang.T("Orientação da barra solta", "Floating bar orientation"), "formato", Config.Get("formato", "horizontal"), new[] { "horizontal", Lang.T("Horizontal", "Horizontal"), "vertical", Lang.T("Vertical", "Vertical") }, app.RebuildBar);
            Note(Lang.T("Anexada a uma barra de tarefas à esquerda ou à direita, ela fica vertical automaticamente. Na parte superior ou inferior, fica horizontal.", "When attached to a taskbar on the left or right, the bar becomes vertical automatically. At the top or bottom, it becomes horizontal."));
            Toggle(Lang.T("Ocultar quando houver jogo ou vídeo em tela cheia", "Hide during full-screen games or videos"), "ocultar.telacheia", true, null);
            Toggle(Lang.T("Indicar com cor quando a CPU ou a GPU aquecer", "Change color when the CPU or GPU gets hot"), "temp.aviso", true, app.RebuildBar);
            if (autostart == null) autostart = Autostart.Enabled;
            CheckBox st = Check(Lang.T("Abrir junto com o Windows", "Start with Windows"), autostart.Value);
            st.Click += delegate { Autostart.Enabled = st.IsChecked == true; autostart = Autostart.Enabled; st.IsChecked = autostart; };
        }

        void Updates()
        {
            Head(Lang.T("Atualizações", "Updates"));
            bool fresh = Updater.Latest != null;
            Grid g = Line(fresh ? Lang.T("Versão nova disponível: ", "New version available: ") + Updater.Latest + Lang.T(" (você tem a ", " (you have ") + Updater.CurrentText + ")"
                                : Lang.T("Versão ", "Version ") + Updater.CurrentText);
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            if (fresh)
            {
                Button what = Ui.Btn(Lang.T("O que mudou", "What's new"), Updater.OpenPage); what.Margin = new Thickness(6, 0, 0, 0);
                Ui.Paint(what, Button.BackgroundProperty, "Track"); p.Children.Add(what);
            }
            Button act = Ui.Btn(fresh ? Lang.T("Atualizar", "Update") : Lang.T("Procurar agora", "Check now"), delegate { if (fresh) Updater.Install(); else Updater.Check(true); });
            act.Margin = new Thickness(6, 0, 0, 0); act.IsEnabled = !Updater.Busy;
            Ui.Paint(act, Button.BackgroundProperty, fresh ? "Accent" : "Track"); Ui.Paint(act, Button.ForegroundProperty, fresh ? "OnAccent" : "Fg");
            p.Children.Add(act);
            Put(g, 1, p);
            if (Updater.Status.Length > 0) Note(Updater.Status);
            if (fresh) Note(Lang.T("Ao clicar em Atualizar, o Deckline baixa a nova versão, faz a instalação e abre novamente. As suas configurações são mantidas.", "When you click Update, Deckline downloads the new version, installs it and reopens. Your settings are kept."));
            Toggle(Lang.T("Procurar atualizações automaticamente (uma vez por dia)", "Check for updates automatically (once a day)"), "atualizar.verificar", true, null);
            Note(Lang.T("O Deckline apenas consulta no GitHub qual é a versão mais recente. Nenhum dado pessoal é enviado.", "Deckline only checks GitHub for the latest version. No personal data is sent."));
        }

        void Shows()
        {
            Head(Lang.T("O que aparece na barra", "What the bar shows"));
            Toggle(Lang.T("Processador (CPU)", "Processor (CPU)"), "ver.cpu", true, app.RebuildBar);
            Toggle(Lang.T("Placa de vídeo (GPU)", "Graphics card (GPU)"), "ver.gpu", true, app.RebuildBar);
            Toggle(Lang.T("Memória (RAM)", "Memory (RAM)"), "ver.ram", true, app.RebuildBar);
            Toggle(Lang.T("Velocidade da internet", "Internet speed"), "ver.rede", true, app.RebuildBar);
            Toggle(Lang.T("Bateria dos controles", "Controller battery"), "ver.bateria", true, app.RebuildBar);
            Toggle(Lang.T("Bateria dos fones de ouvido", "Headphone battery"), "ver.fone", true, app.RebuildBar);
            Toggle(Lang.T("Bateria do mouse e do teclado", "Mouse and keyboard battery"), "ver.mouse", true, app.RebuildBar);
            Toggle(Lang.T("Brilho do monitor", "Monitor brightness"), "ver.brilho", true, app.RebuildBar);
            Toggle(Lang.T("Volume", "Volume"), "ver.audio", true, app.RebuildBar);
            Toggle(Lang.T("Dispositivo de som (caixa, fone)", "Sound device (speakers, headphones)"), "ver.som", Config.Bool("ver.audio", true), app.RebuildBar);
            Toggle(Lang.T("Microfone", "Microphone"), "ver.mic", true, app.RebuildBar);
            Toggle(Lang.T("Troca de entrada do monitor", "Monitor input switch"), "ver.entrada", true, app.RebuildBar);
            Toggle(Lang.T("Relógio", "Clock"), "ver.relogio", false, app.RebuildBar);
            Choice(Lang.T("O que o relógio mostra", "What the clock shows"), "relogio.mostrar", Config.Get("relogio.mostrar", "hora_data"), new[] { "hora_data", Lang.T("Hora e data", "Time and date"), "hora", Lang.T("Só a hora", "Time only"), "data", Lang.T("Só a data", "Date only") }, app.RebuildBar);
            Toggle(Lang.T("Segundos no relógio", "Seconds on the clock"), "relogio.segundos", Bar.WindowsSeconds(), app.RebuildBar);
        }

        // ---------- Clima ----------
        string cityText = "", cityStatus = ""; List<Weather.Place> cityFound; int citySearch;
        void Climate()
        {
            Head(Lang.T("Clima", "Weather"));
            CheckBox c = Check(Lang.T("Mostrar o clima na barra", "Show the weather on the bar"), Weather.On);
            RoutedEventHandler changed = delegate { Config.Set("ver.clima", c.IsChecked == true); app.RebuildBar(); Build(); SeeClimate(); };
            c.Checked += changed; c.Unchecked += changed;
            if (Weather.On)
            {
                Grid g = Line(Weather.City.Length > 0 ? Lang.T("Cidade: ", "City: ") + Weather.City : Lang.T("Escolha a cidade", "Choose the city"));
                var box = new TextBox { Style = Res("Txt"), Text = cityText, Width = 170, MaxLength = 60, Margin = new Thickness(6, 0, 6, 0) };
                System.Windows.Automation.AutomationProperties.SetName(box, Lang.T("Nome da cidade", "City name"));
                box.TextChanged += delegate { cityText = box.Text; };
                box.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; FindCity(); } };
                Put(g, 1, box); Put(g, 2, Ui.Btn(Lang.T("Buscar", "Search"), FindCity));
                if (cityStatus.Length > 0) Note(cityStatus);
                foreach (Weather.Place found in cityFound ?? new List<Weather.Place>())
                {
                    Weather.Place p = found;
                    var t = new StackPanel(); t.Children.Add(Ui.Text(p.Name, 13, "Fg")); if (p.Detail.Length > 0) t.Children.Add(Ui.Text(p.Detail, 11, "Dim"));
                    Button b = Ui.Btn(t, delegate { Weather.Choose(p); cityText = cityStatus = ""; cityFound = null; app.RebuildBar(); Build(); });
                    b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 2, 0, 2);
                    System.Windows.Automation.AutomationProperties.SetName(b, p.Name + ", " + p.Detail); body.Children.Add(b);
                }
                Choice(Lang.T("Temperatura em", "Temperature in"), "clima.unidade", Weather.Fahrenheit ? "f" : "c", new[] { "c", "°C", "f", "°F" }, app.RebuildBar);
            }
            Note(Lang.T("Os dados são da Open-Meteo.com, consultada a cada 30 minutos enquanto a opção estiver ativada. O Deckline envia apenas a cidade pesquisada e as coordenadas dela.", "Data comes from Open-Meteo.com, checked every 30 minutes while this option is on. Deckline only sends the city you search for and its coordinates."));
            climateEnd = (FrameworkElement)body.Children[body.Children.Count - 1];
        }
        // A cidade e os resultados ficam no meio da pagina: rola ate aparecerem
        FrameworkElement climateEnd;
        void SeeClimate() { Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate { if (tab == "barra" && climateEnd != null) climateEnd.BringIntoView(); })); }
        public void ShowClimate() { tab = "barra"; scroll = 0; Build(); SeeClimate(); }

        void FindCity()
        {
            string q = cityText.Trim(); if (q.Length < 2) return;
            int mine = ++citySearch; cityFound = null; cityStatus = Lang.T("Buscando…", "Searching…"); Build();
            Weather.Search(q, delegate(List<Weather.Place> l)
            {
                if (mine != citySearch || !IsLoaded) return;
                cityFound = l; cityStatus = l == null ? Lang.T("Não foi possível buscar. Verifique a conexão e tente novamente.", "Could not search. Check your internet connection and try again.") : l.Count == 0 ? Lang.T("Nenhuma cidade encontrada com esse nome.", "No city found with that name.") : Lang.T("Selecione a cidade:", "Select the city:");
                if (tab == "barra") { Build(); SeeClimate(); }
            });
        }

        void Moves()
        {
            Head(Lang.T("Controle da barra", "Bar control"));
            Choice(Lang.T("Modo de controle", "Control style"), "controles", Controls.Mode, new[] { Controls.Scroll, "Scroll", Controls.Click, Lang.T("Clique", "Click"), Controls.Custom, Lang.T("Personalizado", "Custom") }, app.RebuildBar);
            if (Controls.Mode == Controls.Scroll) Note(Lang.T("O scroll do mouse em cima de cada item ajusta ou troca na hora. O clique liga ou desliga o som, abre os painéis e muda a tela.", "The mouse wheel over each item adjusts or switches it right away. A click mutes the sound, opens the panels and switches the screen."));
            else if (Controls.Mode == Controls.Click) Note(Lang.T("O clique abre um painel para arrastar o volume e o brilho ou escolher o dispositivo e a entrada. O scroll do mouse não muda nada na barra.", "A click opens a panel where you drag the volume and brightness or pick the device and input. The mouse wheel changes nothing on the bar."));
            else
            {
                Note(Lang.T("Escolha o que o scroll do mouse muda e o que cada clique faz.", "Choose what the mouse wheel changes and what each click does."));
                Toggle(Lang.T("Scroll ajusta o volume", "Wheel adjusts the volume"), "scroll.vol", true, app.RebuildBar);
                Toggle(Lang.T("Scroll ajusta o brilho", "Wheel adjusts the brightness"), "scroll.brilho", true, app.RebuildBar);
                Toggle(Lang.T("Scroll troca o dispositivo de som", "Wheel switches the sound device"), "scroll.som", true, app.RebuildBar);
                Toggle(Lang.T("Scroll troca o microfone", "Wheel switches the microphone"), "scroll.mic", true, app.RebuildBar);
                Toggle(Lang.T("Scroll escolhe a entrada do monitor", "Wheel picks the monitor input"), "scroll.entrada", true, app.RebuildBar);
                ClickChoice(Lang.T("Clique no volume", "Click on the volume"), "vol", Lang.T("Mudo", "Mute"), Lang.T("Abrir painel", "Open panel"));
                ClickChoice(Lang.T("Clique no dispositivo de som", "Click on the sound device"), "som", Lang.T("Próximo", "Next"), Lang.T("Ver lista", "See list"));
                ClickChoice(Lang.T("Clique no microfone", "Click on the microphone"), "mic", Lang.T("Mudo", "Mute"), Lang.T("Ver lista", "See list"));
                ClickChoice(Lang.T("Clique na entrada do monitor", "Click on the monitor input"), "entrada", Lang.T("Mudar a tela", "Switch screen"), Lang.T("Ver lista", "See list"));
            }
        }

        void Steps()
        {
            Head(Lang.T("Volume e brilho", "Volume and brightness"));
            Number(Lang.T("Ajuste a cada passo (%)", "Change per step (%)"), "passo", Config.Step, 1, Config.StepMax);
            Note(Lang.T("Vale para o volume geral, o volume de cada programa e o brilho, no scroll do mouse e nos atalhos de teclado.", "Applies to the main volume, each app's volume and the brightness, with the mouse wheel and keyboard shortcuts."));
        }

        void DesktopPart()
        {
            Head(Lang.T("Área de trabalho", "Desktop"));
            Toggle(Lang.T("Clique duplo oculta ou mostra os ícones", "Double-click hides or shows the icons"), "area.cliqueduplo", false, DesktopIcons.Apply);
            Note(Lang.T("Clique duas vezes em um lugar vazio da área de trabalho. O Windows lembra a escolha ao desligar o PC.", "Double-click an empty spot on the desktop. Windows remembers the choice after you shut down."));
            CheckBox c = Check(Lang.T("Remover a seta dos atalhos", "Remove the arrow from shortcuts"), ShortcutArrows.Hidden);
            c.IsEnabled = !ShortcutArrows.Busy;
            RoutedEventHandler changed = delegate
            {
                c.IsEnabled = false;
                ShortcutArrows.Set(c.IsChecked == true, delegate { Dispatcher.BeginInvoke(new Action(delegate { if (IsLoaded) Build(); })); });
            };
            c.Checked += changed; c.Unchecked += changed;
            if (ShortcutArrows.Pending) RestartPart();
            else Note(Lang.T("Remove a seta exibida no canto dos ícones de atalho, na área de trabalho e nas pastas. O funcionamento dos atalhos não muda. O Windows pede permissão de administrador, porque vale para todos os usuários deste PC. Continua valendo com o Deckline fechado.", "Removes the arrow shown in the corner of shortcut icons, on the desktop and in folders. Shortcuts work as before. Windows asks for administrator permission, because it applies to every user of this PC. It stays on while Deckline is closed."));
        }

        // Ajuste do Windows que o Explorador so le ao abrir
        void RestartPart()
        {
            Grid g = Line(Lang.T("Reinicie o Explorador para aplicar", "Restart File Explorer to apply"));
            Button b = Ui.Btn(Lang.T("Reiniciar agora", "Restart now"), delegate { ContextMenus.RestartExplorer(); Build(); });
            Ui.Paint(b, Button.BackgroundProperty, "Accent"); Ui.Paint(b, Button.ForegroundProperty, "OnAccent");
            Put(g, 1, b);
            Note(Lang.T("A barra de tarefas desaparece por alguns segundos e volta. As janelas de pastas abertas fecham, e uma cópia de arquivos em andamento é interrompida. Os outros programas continuam abertos. Se preferir, a mudança também é aplicada ao reiniciar o PC.", "The taskbar disappears for a few seconds and comes back. Open folder windows close, and any file copy in progress is interrupted. Your other apps stay open. If you prefer, it also applies after you restart the PC."));
        }

        void MenuPart()
        {
            Head(Lang.T("Menu do botão direito", "Right-click menu"));
            CheckBox c = Check(Lang.T("Mostrar sempre o menu completo", "Always show the full menu"), ContextMenus.Full);
            RoutedEventHandler changed = delegate
            {
                try { ContextMenus.Full = c.IsChecked == true; } catch (Exception ex) { App.Log(ex); }
                Build();
            };
            c.Checked += changed; c.Unchecked += changed;
            if (ContextMenus.Pending) RestartPart();
            else Note(Lang.T("Abre a lista completa na área de trabalho e nas pastas, sem passar por \"Mostrar mais opções\". É um ajuste do próprio Windows, só para o seu usuário, e continua valendo com o Deckline fechado. Desligue aqui para voltar ao menu do Windows 11.", "Opens the full list on the desktop and in folders, without going through \"Show more options\". It is a setting of Windows itself, only for your user, and it stays on while Deckline is closed. Turn it off here to go back to the Windows 11 menu."));
        }

        void TaskbarPart()
        {
            Head(Lang.T("Barra de tarefas", "Taskbar"));
            Toggle(Lang.T("Scroll em cima do programa muda o volume dele", "Scroll over an app to change its volume"), "tarefas.volume", false, TaskbarMouse.Apply);
            Toggle(Lang.T("Clique do scroll fecha o programa", "Middle-click closes the app"), "tarefas.fechar", false, TaskbarMouse.Apply);
            Toggle(Lang.T("Alt + clique do scroll força o encerramento", "Alt + middle-click forces the app to quit"), "tarefas.forcar", true, TaskbarMouse.Apply);
            Note(Lang.T("Vale para os ícones da barra de tarefas. O volume muda só quando o programa tem som. Fechar ainda deixa o programa perguntar se quer salvar. Forçar encerra na hora e perde o que não foi salvo.", "Applies to the taskbar icons. The volume only changes when the app has sound. Closing still lets the app ask you to save. Forcing quits right away and loses anything unsaved."));
            Toggle(Lang.T("Scroll na barra de tarefas muda o volume ou o brilho", "Scroll on the taskbar changes the volume or brightness"), "tarefas.areas", false, delegate { TaskbarMouse.Apply(); Build(); });
            if (Config.Bool("tarefas.areas", false))
            {
                bool up = TaskbarMouse.Upright();
                string[] what = { "nada", Lang.T("Nada", "Nothing"), "vol", "Volume", "brilho", Lang.T("Brilho", "Brightness") };
                Choice(up ? Lang.T("Em cima", "Top") : Lang.T("Esquerda", "Left"), "tarefas.area.inicio", TaskbarMouse.AreaAction("inicio"), what, TaskbarMouse.Apply);
                Choice(up ? Lang.T("No meio", "Middle") : Lang.T("Centro", "Center"), "tarefas.area.meio", TaskbarMouse.AreaAction("meio"), what, TaskbarMouse.Apply);
                Choice(up ? Lang.T("Embaixo", "Bottom") : Lang.T("Direita", "Right"), "tarefas.area.fim", TaskbarMouse.AreaAction("fim"), what, TaskbarMouse.Apply);
                Note(Lang.T("A barra de tarefas é dividida em três partes. Vale nos espaços vazios, perto do relógio e nos itens do Deckline que não usam o scroll, como CPU e internet. Para a barra inteira, escolha o mesmo nas três. Os ícones dos programas continuam mudando o volume deles, se essa opção estiver ligada. O brilho muda no monitor daquela barra. Com Shift, Ctrl ou Alt o scroll não muda nada.", "The taskbar is split into three parts. It works on empty spots, near the clock and on Deckline items that don't use the wheel, like CPU and internet. For the whole taskbar, pick the same in all three. App icons keep changing their own volume, if that option is on. The brightness changes on that taskbar's monitor. With Shift, Ctrl or Alt held the wheel changes nothing."));
            }
        }

        void TrayPart()
        {
            Head(Lang.T("Ícones do Windows na bandeja", "Windows icons in the tray"));
            Toggle(Lang.T("Abrir espaço na bandeja quando o Deckline estiver encostado à direita", "Make room in the tray when Deckline sits at the right end"), "bandeja.espaco", true, app.RebuildBar);
            foreach (string[] it in TrayHider.Items) Toggle(Lang.T("Esconder: ", "Hide: ") + Lang.T(it[1], it[2]), "bandeja." + it[0], false, TrayHider.Apply);
            Note(Lang.T("Arraste o Deckline para cima da bandeja e solte: ele se encaixa na extremidade direita e os ícones do Windows passam para o lado esquerdo. Para isso, o Deckline é anexado à barra de tarefas. Ao fechar o Deckline, tudo volta ao normal.", "Drag Deckline over the tray and drop it: it docks at the right end and the Windows icons move to its left. For this, Deckline is attached to the taskbar. Everything returns to normal when Deckline closes."));
        }

        void Monitor()
        {
            MonitorInfo m = app.CurrentMonitor();
            if (m == null || m.Inputs.Count < 2) { Note(Lang.T("Este monitor não permite trocar a entrada pelo PC ou ainda está sendo detectado.", "This monitor does not allow switching inputs from the PC, or it is still being detected.")); return; }
            if (m != null && m.Inputs.Count > 1)
            {
                Head(Lang.T("Entradas do monitor ", "Monitor inputs: ") + m.Name);
                int own = app.Displays.HomeOf(m) != 0 ? app.Displays.HomeOf(m) : m.Input;
                Toggle(Lang.T("Qualquer clique ou tecla traz a tela de volta ao PC", "Any click or key brings the screen back to the PC"), "protecao", true, delegate
                {
                    // Sem isso, quem desliga a opcao ficaria sem um jeito de voltar
                    if (!Config.Bool("protecao", true) && Config.Get("atalho.entrada.voltar", null) == null) Config.Set("atalho.entrada.voltar", "Ctrl+Alt+0");
                    app.RegisterHotkeys(); app.RefreshDisplayUi(); Build();
                });
                if (Config.Bool("protecao", true)) Note(Lang.T("Enquanto a tela mostra o outro aparelho, o mouse e o teclado do PC ficam bloqueados. O primeiro clique ou tecla apenas traz a tela de volta.", "While the screen shows the other device, the PC mouse and keyboard are blocked. The first click or key only brings the screen back."));
                else
                {
                    Note(Lang.T("O mouse e o teclado continuam funcionando no PC enquanto a tela mostra o outro aparelho. Para voltar, use este atalho:", "The mouse and keyboard keep working on the PC while the screen shows the other device. To return, use this shortcut:"));
                    Hotkey("entrada.voltar", Lang.T("Trazer a tela de volta ao PC", "Bring the screen back to the PC"));
                    if (Config.Get("atalho.entrada.voltar", "").Length == 0 || app.FailedHotkeys.Contains("entrada.voltar"))
                        Note(Lang.T("Atenção: sem um atalho ativo, só é possível voltar pelos botões do monitor.", "Warning: without a working shortcut, you can only return using the monitor buttons."));
                }
                Note(Lang.T("Dê um nome ao aparelho ligado em cada entrada e desligue as que estão vazias.", "Name the device connected to each input and turn off the empty ones."));
                foreach (int code in m.Inputs)
                {
                    int c = code;
                    Grid g = Line(Config.DefaultInputName(c));
                    var box = new TextBox { Style = Res("Txt"), Text = Config.InputName(c), Width = 150, MaxLength = 18 };
                    box.TextChanged += delegate { Config.Set("entrada.nome." + c, box.Text.Trim()); app.RefreshDisplayUi(); };
                    box.ToolTip = Lang.T("Nome que aparece na barra", "Name shown on the bar");
                    Put(g, 1, box);
                    if (c == own)
                    {
                        TextBlock pc = Ui.Text(Lang.T("este PC", "this PC"), 12, "Dim"); pc.Width = 54; pc.TextAlignment = TextAlignment.Right; Put(g, 2, pc);
                        continue;
                    }
                    var use = new CheckBox { Style = Res("Toggle"), IsChecked = Config.Bool("entrada.usar." + c, true), ToolTip = Lang.T("Mostrar esta entrada na barra", "Show this input on the bar") };
                    System.Windows.Automation.AutomationProperties.SetName(use, Lang.T("Mostrar " + Config.DefaultInputName(c) + " na barra", "Show " + Config.DefaultInputName(c) + " on the bar"));
                    use.Click += delegate { Config.Set("entrada.usar." + c, use.IsChecked == true); app.RefreshDisplayUi(); };
                    Put(g, 2, use);
                }
            }
        }

        void Shortcuts()
        {
            MonitorInfo m = app.CurrentMonitor();
            Head(Lang.T("Atalhos de teclado", "Keyboard shortcuts"));
            Note(Lang.T("Clique em um campo e pressione a combinação. Backspace limpa o campo.", "Click a field and press the combination. Backspace clears it."));
            foreach (KeyValuePair<string, string[]> h in App.HotkeyNames) if (h.Value != null) Hotkey(h.Key, Lang.T(h.Value[0], h.Value[1]));
            if (m != null)
                foreach (int code in m.Inputs)
                    if (code != (app.Displays.HomeOf(m) != 0 ? app.Displays.HomeOf(m) : m.Input) && App.HotkeyNames.ContainsKey("entrada.ir." + code)) Hotkey("entrada.ir." + code, Lang.T("Ir direto para ", "Go straight to ") + Config.InputName(code));
            if (m != null && m.Inputs.Count > 2) Note(Lang.T("Os atalhos \"Ir direto para\" também funcionam com a tela no console, para pular de um aparelho para outro.", "The \"Go straight to\" shortcuts also work while the screen is on the console, to jump from one device to another."));
        }

        void Sound()
        {
            Devices(Lang.T("Saída de som", "Sound output"), Lang.T("Dispositivos de reprodução: caixas de som, fones e monitor.", "Playback devices: speakers, headphones and monitor."), false);
            Devices(Lang.T("Entrada de som", "Sound input"), Lang.T("Dispositivos de captação: microfones.", "Recording devices: microphones."), true);
            Note(Lang.T("Os desativados não aparecem na lista de som nem no scroll do mouse. O que estiver em uso aparece sempre.", "Devices turned off here disappear from the sound list and the mouse wheel. The one in use always shows."));
        }

        void Devices(string title, string about, bool input)
        {
            List<AudioDevice> l = app.Audio.Devices.Where(d => d.IsInput == input).ToList();
            Head(title);
            Note(l.Count == 0 ? Lang.T("Nenhum dispositivo encontrado.", "No device found.") : about);
            if (l.Count == 0) return;
            var list = new StackPanel();
            foreach (AudioDevice dev in l)
            {
                AudioDevice d = dev;
                var text = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
                text.Children.Add(Ui.Text(d.Name, 13, "Fg"));
                string kind = d.Kind + (d.IsDefault ? (d.Kind.Length > 0 ? " · " : "") + Lang.T("em uso", "in use") : "");
                if (kind.Length > 0) text.Children.Add(Ui.Text(kind, 11, d.IsDefault ? "Accent" : "Dim"));
                var row = new DockPanel(); row.Children.Add(Ui.Icon(d.Glyph, 16, d.IsDefault ? "Accent" : "Dim")); row.Children.Add(text);
                var c = new CheckBox { Content = row, IsChecked = !Config.DeviceHidden(d.Id), Style = Res("Toggle"), Margin = new Thickness(0, 6, 0, 6), ToolTip = d.FullName };
                System.Windows.Automation.AutomationProperties.SetName(c, d.FullName);
                c.Click += delegate { Config.HideDevice(d.Id, c.IsChecked != true); };
                list.Children.Add(c);
            }
            // Cada grupo no seu quadro, para entradas e saidas nao se misturarem
            var box = new Border { Child = list, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(-12, 2, -12, 6) };
            body.Children.Add(Ui.Paint(box, Border.BackgroundProperty, "Card"));
        }

        // Abre direto na aba de som (botao no fim da lista de dispositivos)
        public void ShowSound() { tab = "som"; scroll = 0; Build(); }

        static Style Res(string k) { return (Style)Application.Current.Resources[k]; }

        void Head(string s)
        {
            TextBlock t = Ui.Text(s, 16, "Fg"); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(0, body.Children.Count == 0 ? 8 : 20, 0, 6); body.Children.Add(t);
        }
        void Note(string s)
        {
            TextBlock t = Ui.Text(s, 12, "Dim"); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 6); body.Children.Add(t);
        }

        CheckBox Check(string label, bool on)
        {
            var c = new CheckBox { Content = label, IsChecked = on, Style = Res("Toggle"), Margin = new Thickness(0, 7, 0, 7) };
            body.Children.Add(c); return c;
        }
        void Toggle(string label, string key, bool def, Action after)
        {
            CheckBox c = Check(label, Config.Bool(key, def));
            // Checked/Unchecked, e nao Click: leitores de tela mudam a chave sem clicar
            RoutedEventHandler changed = delegate { Config.Set(key, c.IsChecked == true); if (after != null) after(); };
            c.Checked += changed; c.Unchecked += changed;
        }

        // Botoes lado a lado, um escolhido. Opcoes em pares: valor gravado, texto
        void Choice(string label, string key, string current, string[] options, Action after)
        {
            Grid g = Line(label); var p = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < options.Length; i += 2)
            {
                string value = options[i]; bool on = value == current;
                Button b = Ui.Btn(options[i + 1], delegate { if (Config.Get(key, "") == value) return; Config.Set(key, value); after(); Build(); });
                b.Margin = new Thickness(6, 0, 0, 0);
                Ui.Paint(b, Button.BackgroundProperty, on ? "Accent" : "Track"); Ui.Paint(b, Button.ForegroundProperty, on ? "OnAccent" : "Fg");
                System.Windows.Automation.AutomationProperties.SetName(b, label + ": " + options[i + 1] + (on ? Lang.T(" (escolhido)", " (selected)") : ""));
                p.Children.Add(b);
            }
            Put(g, 1, p);
        }

        void ClickChoice(string label, string item, string direct, string open)
        {
            Choice(label, "painel." + item, Controls.ClickOpens(item) ? "1" : "0", new[] { "0", direct, "1", open }, app.RebuildBar);
        }

        // Campo de numero com − e +; tambem aceita digitar
        void Number(string label, string key, int value, int min, int max)
        {
            Grid g = Line(label);
            var box = new TextBox { Style = Res("Txt"), Text = value.ToString(), Width = 52, MaxLength = 3, TextAlignment = TextAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            Action<int> put = delegate(int v) { value = Math.Max(min, Math.Min(max, v)); Config.Set(key, value); box.Text = value.ToString(); };
            Action typed = delegate { int v; put(int.TryParse(box.Text.Trim().TrimEnd('%'), out v) ? v : value); };
            box.PreviewTextInput += delegate(object s, TextCompositionEventArgs e) { e.Handled = !e.Text.All(char.IsDigit); };
            box.TextChanged += delegate { int v; if (int.TryParse(box.Text, out v) && v >= min && v <= max && v != value) { value = v; Config.Set(key, v); } };
            box.LostKeyboardFocus += delegate { typed(); };
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) typed(); else if (e.Key == Key.Up) put(value + 1); else if (e.Key == Key.Down) put(value - 1); else return;
                e.Handled = true; box.SelectAll();
            };
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(Ui.IconBtn("\uE738", Lang.T("Diminuir", "Decrease"), delegate { put(value - 1); }));
            p.Children.Add(box);
            p.Children.Add(Ui.IconBtn("\uE710", Lang.T("Aumentar", "Increase"), delegate { put(value + 1); }));
            Put(g, 1, p);
        }

        Grid Line(string label)
        {
            var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Ui.Text(label, 13, "Fg")); body.Children.Add(g); return g;
        }
        static void Put(Grid g, int col, UIElement e) { Grid.SetColumn(e, col); g.Children.Add(e); }

        void Hotkey(string id, string label)
        {
            Grid g = Line(label);
            string key = "atalho." + id;
            var box = new TextBox { Style = Res("Txt"), Width = 190, IsReadOnly = true, IsReadOnlyCaretVisible = false, Cursor = Cursors.Hand };
            Action show = delegate
            {
                string v = Config.Get(key, "");
                box.Text = v.Length == 0 ? Lang.T("nenhum", "none") : v + (app.FailedHotkeys.Contains(id) ? Lang.T(" (em uso)", " (already taken)") : "");
                Ui.Paint(box, TextBox.ForegroundProperty, v.Length == 0 ? "Dim" : app.FailedHotkeys.Contains(id) ? "Bad" : "Fg");
            };
            show();
            box.GotKeyboardFocus += delegate { app.SuspendHotkeys(true); box.Text = Lang.T("pressione as teclas…", "press the keys…"); };
            box.LostKeyboardFocus += delegate { app.SuspendHotkeys(false); show(); };
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                Key k = e.Key == Key.System ? e.SystemKey : e.Key;
                ModifierKeys mod = Keyboard.Modifiers;
                if (k == Key.Tab && (mod == ModifierKeys.None || mod == ModifierKeys.Shift)) return;
                e.Handled = true;
                if (k == Key.Back || k == Key.Delete) Config.Set(key, "");
                else if (k == Key.Escape) { }
                else
                {
                    if (k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin) return;
                    bool fn = k >= Key.F1 && k <= Key.F24;
                    if (!fn && (mod & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0)
                    {
                        box.Text = Lang.T("use Ctrl, Alt ou F1 a F12", "use Ctrl, Alt or F1 to F12"); return; // letra sozinha atrapalharia a digitacao
                    }
                    string v = Hotkeys.Format(mod, k);
                    // a mesma combinacao nao pode valer para duas acoes
                    foreach (string other in App.HotkeyNames.Keys) if (other != id && Config.Get("atalho." + other, "") == v) Config.Set("atalho." + other, "");
                    Config.Set(key, v);
                }
                app.SuspendHotkeys(false);
                Build();
            };
            Put(g, 1, box);
        }
    }

    public static class Hotkeys
    {
        public static string Format(ModifierKeys m, Key k)
        {
            string s = "";
            if ((m & ModifierKeys.Control) != 0) s += "Ctrl+";
            if ((m & ModifierKeys.Alt) != 0) s += "Alt+";
            if ((m & ModifierKeys.Shift) != 0) s += "Shift+";
            if ((m & ModifierKeys.Windows) != 0) s += "Win+";
            string n = k.ToString();
            if (k >= Key.D0 && k <= Key.D9) n = n.Substring(1);
            return s + n;
        }

        public static bool Parse(string s, out uint mods, out uint vk)
        {
            mods = 0; vk = 0;
            if (string.IsNullOrEmpty(s)) return false;
            string[] p = s.Split('+');
            foreach (string x in p.Take(p.Length - 1)) mods |= x == "Ctrl" ? 2u : x == "Alt" ? 1u : x == "Shift" ? 4u : 8u;
            string n = p[p.Length - 1]; if (n.Length == 1 && char.IsDigit(n[0])) n = "D" + n;
            Key k; if (!Enum.TryParse(n, out k)) return false;
            vk = (uint)KeyInterop.VirtualKeyFromKey(k);
            return vk != 0;
        }
    }
}
